using System.Data;
using System.Text.Json;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using LogisticsERP.Application.Pricing;
using LogisticsERP.Application.MasterData;
using LogisticsERP.Application.BranchAccess;
using LogisticsERP.Data.Database;
using LogisticsERP.Data.Entities;
namespace LogisticsERP.Data.Repositories;

public sealed class EfPricingImportRepository(IDbContextFactory<LogisticsErpDbContext> factory,BranchAccessContext scope,ILogger<EfPricingImportRepository> logger):IPricingImportRepository {
 sealed class DbPrice { public long Id{get;set;} public long Owner{get;set;} public int Gov{get;set;} public int Area{get;set;} public decimal Fee{get;set;} public DateTime From{get;set;} public DateTime? To{get;set;} public int Version{get;set;} public bool Active{get;set;} public byte[] Tag{get;set;}=null!; }
 static IQueryable<DbPrice> Query(LogisticsErpDbContext db,PriceKind kind,long owner)=>kind switch {
  PriceKind.Merchant=>db.Set<PriceMerchantPrice>().Where(p=>p.MerchantID==owner).Select(p=>new DbPrice{Id=p.MerchantPriceID,Owner=p.MerchantID,Gov=p.GovernorateID,Area=p.AreaID,Fee=p.ShippingFee,From=p.EffectiveFrom,To=p.EffectiveTo,Version=p.VersionNo,Active=p.IsActive,Tag=p.RowVersion}),
  PriceKind.Agent=>db.Set<PriceAgentPrice>().Where(p=>p.AgentID==owner).Select(p=>new DbPrice{Id=p.AgentPriceID,Owner=p.AgentID,Gov=p.GovernorateID,Area=p.AreaID,Fee=p.AgentFee,From=p.EffectiveFrom,To=p.EffectiveTo,Version=p.VersionNo,Active=p.IsActive,Tag=p.RowVersion}),
  _=>db.Set<PriceCourierPrice>().Where(p=>p.CompanyID==owner).Select(p=>new DbPrice{Id=p.CourierPriceID,Owner=p.CompanyID,Gov=p.GovernorateID,Area=p.AreaID,Fee=p.CourierFee,From=p.EffectiveFrom,To=p.EffectiveTo,Version=p.VersionNo,Active=p.IsActive,Tag=p.RowVersion})};
 static PriceInfo Info(DbPrice p)=>new(p.Id,p.Owner,p.Gov,p.Area,p.Fee,new(DateTime.SpecifyKind(p.From,DateTimeKind.Utc)),p.To is null?null:new DateTimeOffset(DateTime.SpecifyKind(p.To.Value,DateTimeKind.Utc)),p.Version,p.Active,Convert.ToHexString(p.Tag));
 static async Task<bool> Owned(LogisticsErpDbContext db,PriceKind kind,long company,long owner,CancellationToken ct){
  var active=await db.Set<CoreCompany>().Where(c=>c.CompanyID==company).Select(c=>(bool?)c.IsActive).SingleOrDefaultAsync(ct);if(active is null)throw new ArgumentException("الشركة غير موجودة.");
  var parent=kind switch {PriceKind.Merchant=>await db.Set<PartyMerchant>().Where(p=>p.CompanyID==company&&p.MerchantID==owner).Select(p=>(bool?)p.IsActive).SingleOrDefaultAsync(ct),PriceKind.Agent=>await db.Set<PartyAgent>().Where(p=>p.CompanyID==company&&p.AgentID==owner).Select(p=>(bool?)p.IsActive).SingleOrDefaultAsync(ct),_=>owner==company?active:null};
  if(parent is null)throw new ArgumentException("الجهة غير موجودة داخل الشركة.");return active==true&&parent==true;
 }
 async Task<LogisticsErpDbContext> Open(CancellationToken ct){var db=await factory.CreateDbContextAsync(ct);try{await BranchSqlContext.Open((SqlConnection)db.Database.GetDbConnection(),ct,scope);return db;}catch{await db.DisposeAsync();throw;}}
 public async Task<PricingImportSnapshot> GetAllPricingImportDataAsync(PriceKind kind,long company,long owner,CancellationToken ct){
  await using var db=await Open(ct);var enabled=await Owned(db,kind,company,owner,ct);
  var rows=await Query(db,kind,owner).OrderBy(p=>p.Id).Take(2001).ToArrayAsync(ct);if(rows.Length>2000)throw new ArgumentException("يوجد أكثر من 2000 فترة لهذه الجهة؛ قلل نطاق الأسعار قبل الاستيراد.");
  var geo=await (from a in db.Set<CoreArea>() join g in db.Set<CoreGovernorate>() on a.GovernorateID equals g.GovernorateID select new {a.AreaID,a.GovernorateID,AreaCode=a.Code,GovCode=g.Code,AreaName=a.NameAr??a.NameEn,GovName=g.NameAr??g.NameEn,Active=a.IsActive&&g.IsActive}).ToArrayAsync(ct);
  return new(enabled,rows.Select(Info).ToArray(),geo.Select(a=>new MasterOption($"{a.GovernorateID}/{a.AreaID}|{a.GovCode}/{a.AreaCode}",$"{a.GovCode}/{a.AreaCode} — {a.GovName} / {a.AreaName}",a.Active)).ToArray());
 }
 static (Type Type,string Id,string Fee,string Owner) Metadata(PriceKind kind)=>kind switch{PriceKind.Merchant=>(typeof(PriceMerchantPrice),"MerchantPriceID","ShippingFee","MerchantID"),PriceKind.Agent=>(typeof(PriceAgentPrice),"AgentPriceID","AgentFee","AgentID"),_=>(typeof(PriceCourierPrice),"CourierPriceID","CourierFee","CompanyID")};
 static void Set(object entity,string name,object? value)=>entity.GetType().GetProperty(name)!.SetValue(entity,value);
 static long Id(object entity,string name)=>(long)entity.GetType().GetProperty(name)!.GetValue(entity)!;
 static void Audit(LogisticsErpDbContext db,PricingImportPlan plan,string entity,long id,string action,PriceInfo? before,PriceInfo after)=>db.Add(new AdminAuditLog{CompanyID=plan.Company,UserID=plan.Actor,EntityType="price."+entity,EntityID=id.ToString(System.Globalization.CultureInfo.InvariantCulture),ActionCode=action,OldValueJson=before is null?null:JsonSerializer.Serialize(before),NewValueJson=JsonSerializer.Serialize(after)});
 public async Task<MasterRowResult> SavePricingImportRowAsync(PricingImportPlan plan,PricingImportRow row,CancellationToken ct){
  MasterRowResult Error(string message)=>new(row.Input.Row,"ERROR",message);
  try{
   var request=row.Request!;await using var db=await Open(ct);await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
   await Security.AdministratorGuard.LockCompanyAsync(db,plan.Company,ct);
   if(!await Owned(db,plan.Kind,plan.Company,plan.Owner,ct))return Error("الشركة أو الجهة غير نشطة.");
   if(!await (from a in db.Set<CoreArea>() join g in db.Set<CoreGovernorate>() on a.GovernorateID equals g.GovernorateID where a.AreaID==request.AreaId&&g.GovernorateID==request.GovernorateId&&a.IsActive&&g.IsActive select a.AreaID).AnyAsync(ct))return Error("المحافظة أو المنطقة غير نشطة أو تغيرت.");
   var prices=(await Query(db,plan.Kind,plan.Owner).Where(p=>p.Area==request.AreaId&&p.Gov==request.GovernorateId).ToArrayAsync(ct)).Select(Info).ToArray();
   var current=row.Id.HasValue?prices.SingleOrDefault(p=>p.Id==row.Id):prices.SingleOrDefault(p=>p.EffectiveFrom==request.EffectiveFrom&&p.IsActive);
   if(current is not null&&PricingImportService.Same(current,request))return new(row.Input.Row,"UNCHANGED","مطابق؛ لم يُحفظ مرة ثانية.",current.Id);
   if(row.Status=="UNCHANGED"&&current is not null&&current.IsActive&&request.EffectiveTo is null&&current.Fee==request.Fee&&current.EffectiveFrom==request.EffectiveFrom&&plan.Rows.Any(p=>p.Status!="ERROR"&&p.Request?.ReplacePriceId==current.Id&&p.Request.EffectiveFrom==current.EffectiveTo))return new(row.Input.Row,"UNCHANGED","السعر السابق محفوظ وأُغلق عند بداية بديله.",current.Id);
   if(row.Status=="UNCHANGED")return Error("السعر تغير بعد التحقق؛ أعد رفع القالب الحالي.");
   if(row.Id.HasValue&&(current is null||current.RowVersion!=row.Version||!current.IsActive||current.EffectiveFrom<=DateTimeOffset.UtcNow||current.AreaId!=request.AreaId||current.EffectiveFrom!=request.EffectiveFrom))return Error("السعر تغير أو بدأ سريانه بعد التحقق؛ أعد تنزيل القالب.");
   if(!row.Id.HasValue&&current is not null)return Error("أضيف سعر لنفس البداية بعد التحقق؛ أعد تنزيل القالب.");
   PriceInfo? previous=null;
   if(request.ReplacePriceId.HasValue){previous=prices.SingleOrDefault(p=>p.Id==request.ReplacePriceId);if(previous is null||previous.RowVersion!=request.ReplaceETag||!previous.IsActive||previous.EffectiveTo is not null||request.EffectiveFrom<=DateTimeOffset.UtcNow||request.EffectiveFrom<=previous.EffectiveFrom)return Error("السعر السابق تغير أو وقت الاستبدال مر؛ أعد التحقق.");}
   var conflict=PricingImportService.Conflict(prices,request,row.Id);if(conflict is not null)return Error(conflict);
   var meta=Metadata(plan.Kind);var entityName=meta.Type.Name[5..];
   if(previous is not null){var oldEntity=(await db.FindAsync(meta.Type,[previous.Id],ct))!;Set(oldEntity,"EffectiveTo",request.EffectiveFrom.UtcDateTime);await db.SaveChangesAsync(ct);var closed=Info(await Query(db,plan.Kind,plan.Owner).SingleAsync(p=>p.Id==previous.Id,ct));Audit(db,plan,entityName,previous.Id,"CLOSE_FOR_REPLACEMENT",previous,closed);}
   var entity=current is null?Activator.CreateInstance(meta.Type)!:(await db.FindAsync(meta.Type,[current.Id],ct))!;
   if(current is null){Set(entity,meta.Owner,plan.Owner);Set(entity,"GovernorateID",request.GovernorateId);Set(entity,"AreaID",request.AreaId);Set(entity,"EffectiveFrom",request.EffectiveFrom.UtcDateTime);Set(entity,"VersionNo",prices.Select(p=>p.VersionNo).DefaultIfEmpty(0).Max()+1);Set(entity,"IsActive",true);db.Add(entity);}
   Set(entity,meta.Fee,request.Fee);Set(entity,"EffectiveTo",request.EffectiveTo?.UtcDateTime);await db.SaveChangesAsync(ct);
   var id=Id(entity,meta.Id);var value=Info(await Query(db,plan.Kind,plan.Owner).SingleAsync(p=>p.Id==id,ct));Audit(db,plan,entityName,id,current is null?"CREATE_VERSION":"UPDATE_FUTURE_PRICE",current,value);await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
   return new(row.Input.Row,current is null?"CREATED":"UPDATED","تم حفظ السعر.",id);
  }catch(ArgumentException e){return Error(e.Message);}catch(DbUpdateConcurrencyException){return Error("السعر تغير؛ أعد التحقق.");}catch(Exception e)when(e is DbUpdateException or SqlException or InvalidOperationException){logger.LogError(e,"Pricing import row failed for company {Company}, row {Row}",plan.Company,row.Input.Row);return new(row.Input.Row,"UNKNOWN","تعذر تأكيد الحفظ؛ أعد تنزيل القالب والتحقق قبل المحاولة.");}
 }
}

