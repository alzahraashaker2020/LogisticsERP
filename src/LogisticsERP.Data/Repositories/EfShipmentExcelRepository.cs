using System.Data;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using LogisticsERP.Application.BranchAccess;
using LogisticsERP.Application.MasterData;
using LogisticsERP.Application.Shipments;
using LogisticsERP.Data.Database;
using LogisticsERP.Data.Entities;
namespace LogisticsERP.Data.Repositories;
public sealed class EfShipmentExcelRepository(IDbContextFactory<LogisticsErpDbContext> factory,BranchAccessContext scope,ShipmentExcelAccess access,ILogger<EfShipmentExcelRepository> logger):IShipmentExcelRepository {
 async Task<LogisticsErpDbContext> Open(CancellationToken ct){var db=await factory.CreateDbContextAsync(ct);try{await BranchSqlContext.Open((SqlConnection)db.Database.GetDbConnection(),ct,scope);return db;}catch{await db.DisposeAsync();throw;}}
 IQueryable<OpsShipment> Shipments(LogisticsErpDbContext db,long company)=>db.Set<OpsShipment>().AsNoTracking().Where(s=>s.CompanyID==company&&(!scope.BranchId.HasValue||s.BranchID==scope.BranchId));
 public async Task<ShipmentExcelReferences> GetAllShipmentExcelReferencesAsync(string kind,long company,CancellationToken ct){
  await using var db=await Open(ct);var refs=new Dictionary<string,ShipmentExcelChoice[]>();
  var branches=await db.Set<CoreBranch>().AsNoTracking().Where(b=>b.CompanyID==company&&(!scope.BranchId.HasValue||b.BranchID==scope.BranchId)).ToArrayAsync(ct);
  refs["branch"]=branches.Select(b=>new ShipmentExcelChoice(b.BranchCode,b.BranchCode+" — "+b.Name,b.BranchID,null,b.IsActive)).ToArray();var ids=branches.Where(b=>b.IsActive).Select(b=>b.BranchID).ToArray();
  if(kind=="creation"){
   var merchants=await db.Set<PartyMerchant>().AsNoTracking().Where(m=>m.CompanyID==company&&(!scope.BranchId.HasValue||db.Set<PartyMerchantBranch>().Any(b=>b.MerchantID==m.MerchantID&&b.BranchID==scope.BranchId&&b.IsActive))).ToArrayAsync(ct);
   refs["merchant"]=merchants.Select(m=>new ShipmentExcelChoice(m.MerchantCode,m.MerchantCode+" — "+m.Name,m.MerchantID,null,m.IsActive)).ToArray();
   var geo=await(from a in db.Set<CoreArea>() join g in db.Set<CoreGovernorate>() on a.GovernorateID equals g.GovernorateID select new{a.AreaID,a.GovernorateID,Code=g.Code+"/"+a.Code,Name=(g.NameAr??g.NameEn)+" / "+(a.NameAr??a.NameEn),Active=a.IsActive&&g.IsActive}).ToArrayAsync(ct);
   refs["area"]=geo.Select(g=>new ShipmentExcelChoice(g.Code,g.Code+" — "+g.Name,g.AreaID,g.GovernorateID,g.Active)).ToArray();
  }else if(kind is "receiving" or "sorting"){
   var wh=await db.Set<CoreWarehouse>().AsNoTracking().Where(w=>ids.Contains(w.BranchID)).ToArrayAsync(ct);
   refs["warehouse"]=wh.Select(w=>{var b=branches.Single(b=>b.BranchID==w.BranchID);var code=b.BranchCode+"/"+w.WarehouseCode;return new ShipmentExcelChoice(code,code+" — "+b.Name+" / "+w.Name,w.WarehouseID,w.BranchID,w.IsActive&&b.IsActive);}).ToArray();
  }else {
   var couriers=access.Couriers?await db.Set<PartyCourier>().AsNoTracking().Where(p=>p.CompanyID==company&&ids.Contains(p.BranchID)).ToArrayAsync(ct):[];
   var agents=access.Agents?await db.Set<PartyAgent>().AsNoTracking().Where(p=>p.CompanyID==company&&(!scope.BranchId.HasValue||db.Set<PartyAgentBranch>().Any(b=>b.AgentID==p.AgentID&&b.BranchID==scope.BranchId&&b.IsActive))).ToArrayAsync(ct):[];
   refs["assignee"]=couriers.Select(p=>new ShipmentExcelChoice("C:"+p.CourierCode,"C:"+p.CourierCode+" — مندوب: "+p.Name,p.CourierID,p.BranchID,p.IsActive,"COURIER")).Concat(agents.Select(p=>new ShipmentExcelChoice("A:"+p.AgentCode,"A:"+p.AgentCode+" — وكيل: "+p.Name,p.AgentID,null,p.IsActive,"AGENT"))).ToArray();
  }
  return new(refs);
 }
 public async Task<MasterRecord[]> GetEligibleShipmentExcelRowsAsync(string kind,long company,ShipmentExcelFilter filter,CancellationToken ct){
  if(filter.GovernorateId is <=0||filter.AreaId is <=0||filter.MerchantId is <=0||filter.BranchId is <=0)throw new ArgumentException("فلاتر القالب غير صالحة.");
  await using var db=await Open(ct);var status=kind=="receiving"?"CREATED":kind=="sorting"?"RECEIVED_FROM_MERCHANT":"SORTED";
  var query=Shipments(db,company).Where(s=>s.CurrentStatusCode==status&&(!filter.GovernorateId.HasValue||s.GovernorateID==filter.GovernorateId)&&(!filter.AreaId.HasValue||s.AreaID==filter.AreaId)&&(!filter.MerchantId.HasValue||s.MerchantID==filter.MerchantId)&&(!filter.BranchId.HasValue||s.BranchID==filter.BranchId));
  var rows=await query.OrderBy(s=>s.ShipmentID).Take(101).ToArrayAsync(ct);if(rows.Length>100)throw new ArgumentException("يوجد أكثر من 100 شحنة؛ قلل النطاق بفلاتر القالب أو استخدم قالبًا فارغًا لدفعة حتى 100 شحنة.");
  var refs=await GetAllShipmentExcelReferencesAsync(kind,company,ct);
  var defaults=kind=="assignment"?[]:await db.Set<CoreWarehouse>().AsNoTracking().Where(w=>w.IsActive&&w.IsDefault&&db.Set<CoreBranch>().Any(b=>b.BranchID==w.BranchID&&b.CompanyID==company&&(!scope.BranchId.HasValue||b.BranchID==scope.BranchId))).Select(w=>new{w.BranchID,w.WarehouseID}).ToArrayAsync(ct);
  return rows.Select(s=>{var values=new Dictionary<string,string>{{"tracking",s.TrackingNo}};if(kind=="assignment")values["assignee"]="";else{var wh=s.ReceivingWarehouseID??defaults.FirstOrDefault(w=>w.BranchID==s.BranchID)?.WarehouseID;values["warehouse"]=refs.Options["warehouse"].FirstOrDefault(w=>w.Id==wh)?.Value??"";values["notes"]="";}return new MasterRecord(s.ShipmentID,values,Convert.ToHexString(s.RowVersion));}).ToArray();
 }
 static bool Same(OpsShipment s,ShipmentRequest r)=>s.MerchantID==r.MerchantId&&s.BranchID==r.BranchId&&s.GovernorateID==r.GovernorateId&&s.AreaID==r.AreaId&&s.CustomerName.Trim()==r.CustomerName&&s.CustomerMobile.Trim()==r.CustomerMobile&&s.CustomerAddress.Trim()==r.CustomerAddress&&s.OrderAmount==r.OrderAmount&&s.ItemCount==r.ItemCount&&(s.ShipmentDescription??"").Trim()==(r.ShipmentDescription??"");
 sealed record QuotedPrice(long Id,string Version,decimal Fee);
 static async Task<QuotedPrice> Quote(LogisticsErpDbContext db,string kind,long company,long owner,int gov,int area,CancellationToken ct){
  var now=DateTime.UtcNow;QuotedPrice[] prices;
  if(kind=="MERCHANT")prices=(await db.Set<PriceMerchantPrice>().AsNoTracking().Where(p=>p.MerchantID==owner&&p.GovernorateID==gov&&p.AreaID==area&&p.IsActive&&p.EffectiveFrom<=now&&(p.EffectiveTo==null||p.EffectiveTo>now)).Take(2).ToArrayAsync(ct)).Select(p=>new QuotedPrice(p.MerchantPriceID,Convert.ToHexString(p.RowVersion),p.ShippingFee)).ToArray();
  else if(kind=="COURIER")prices=(await db.Set<PriceCourierPrice>().AsNoTracking().Where(p=>p.CompanyID==company&&p.GovernorateID==gov&&p.AreaID==area&&p.IsActive&&p.EffectiveFrom<=now&&(p.EffectiveTo==null||p.EffectiveTo>now)).Take(2).ToArrayAsync(ct)).Select(p=>new QuotedPrice(p.CourierPriceID,Convert.ToHexString(p.RowVersion),p.CourierFee)).ToArray();
  else prices=(await db.Set<PriceAgentPrice>().AsNoTracking().Where(p=>p.AgentID==owner&&p.GovernorateID==gov&&p.AreaID==area&&p.IsActive&&p.EffectiveFrom<=now&&(p.EffectiveTo==null||p.EffectiveTo>now)).Take(2).ToArrayAsync(ct)).Select(p=>new QuotedPrice(p.AgentPriceID,Convert.ToHexString(p.RowVersion),p.AgentFee)).ToArray();
  if(prices.Length!=1)throw new ArgumentException("يلزم سعر نشط واحد فقط لهذه الجهة والمنطقة وقت التنفيذ.");return prices[0];
 }
 async Task<ShipmentExcelRow> Inspect(LogisticsErpDbContext db,string kind,long company,ShipmentExcelRow row,CancellationToken ct){
  void Require(bool condition,string message){if(!condition)throw new ArgumentException(message);}
  Require(await db.Set<CoreCompany>().AnyAsync(c=>c.CompanyID==company&&c.IsActive,ct),"الشركة غير نشطة.");
  OpsShipment? shipment;
  if(kind=="creation"){
   var r=row.Creation!;shipment=await Shipments(db,company).SingleOrDefaultAsync(s=>s.MerchantID==r.MerchantId&&s.MerchantOrderNo==r.MerchantOrderNo,ct);
   if(shipment is not null){Require(!row.Input.Id.HasValue||row.Input.Id==shipment.ShipmentID,"معرف الشحنة لا يطابق طلب التاجر.");Require(Same(shipment,r),"رقم طلب التاجر موجود ببيانات مختلفة؛ لن تُعدل شحنة تشغيل من ملف الإنشاء.");return row with{Status="UNCHANGED",Message="الشحنة موجودة بنفس البيانات؛ لن تتكرر.",ShipmentId=shipment.ShipmentID,TrackingNo=shipment.TrackingNo,Version=Convert.ToHexString(shipment.RowVersion)};}
   Require(!row.Input.Id.HasValue,"معرف الشحنة غير موجود لهذا الطلب؛ لا تغير معرفات القالب.");Require(!scope.BranchId.HasValue||r.BranchId==scope.BranchId,"فرع الشحنة خارج نطاق الحساب.");
   Require(await db.Set<CoreBranch>().AnyAsync(b=>b.CompanyID==company&&b.BranchID==r.BranchId&&b.IsActive,ct),"فرع الاستلام غير نشط أو خارج الشركة.");
   Require(await db.Set<PartyMerchant>().AnyAsync(m=>m.CompanyID==company&&m.MerchantID==r.MerchantId&&m.IsActive,ct)&&await db.Set<PartyMerchantBranch>().AnyAsync(b=>b.MerchantID==r.MerchantId&&b.BranchID==r.BranchId&&b.IsActive,ct),"التاجر غير نشط أو غير مرتبط بفرع الاستلام.");
   Require(await(from a in db.Set<CoreArea>() join g in db.Set<CoreGovernorate>() on a.GovernorateID equals g.GovernorateID where a.AreaID==r.AreaId&&g.GovernorateID==r.GovernorateId&&a.IsActive&&g.IsActive select a.AreaID).AnyAsync(ct),"المنطقة والمحافظة غير متطابقتين أو غير نشطتين.");var price=await Quote(db,"MERCHANT",company,r.MerchantId,r.GovernorateId,r.AreaId,ct);return row with{Status="CREATE",PriceId=price.Id,PriceVersion=price.Version,Fee=price.Fee};
  }
  shipment=await Shipments(db,company).SingleOrDefaultAsync(s=>s.TrackingNo==row.Input.Values["tracking"],ct);Require(shipment is not null,"الشحنة غير موجودة أو خارج نطاق الشركة والفرع.");var s=shipment!;
  Require(!row.Input.Id.HasValue||row.Input.Id==s.ShipmentID,"رقم الشحنة لا يطابق معرف السجل؛ نزّل القالب الحالي.");row=row with{ShipmentId=s.ShipmentID,TrackingNo=s.TrackingNo,Version=Convert.ToHexString(s.RowVersion)};
  if(kind=="receiving"&&s.ReceivedAt.HasValue&&s.ReceivingWarehouseID==row.WarehouseId)return row with{Status="UNCHANGED",Message="الشحنة مستلمة بالفعل بنفس المخزن."};
  if(kind=="sorting"&&await(from bs in db.Set<OpsSortingBatchShipment>() join b in db.Set<OpsSortingBatch>() on bs.SortingBatchID equals b.SortingBatchID where bs.ShipmentID==s.ShipmentID&&b.CompanyID==company&&b.WarehouseID==row.WarehouseId select bs.ShipmentID).AnyAsync(ct))return row with{Status="UNCHANGED",Message="الشحنة مفروزة بالفعل بنفس المخزن."};
  if(kind=="assignment"){
   Require(row.AssigneeType=="COURIER"?access.Couriers:access.Agents,"ليس لديك صلاحية قراءة نوع الطرف المختار للإسناد.");
   var live=await db.Set<OpsAssignment>().AsNoTracking().Where(a=>a.ShipmentID==s.ShipmentID&&a.StatusCode!="CANCELLED").ToArrayAsync(ct);
   if(live.Length==1&&live[0].AssigneeType==row.AssigneeType&&(row.AssigneeType=="COURIER"?live[0].CourierID:live[0].AgentID)==row.AssigneeId)return row with{Status="UNCHANGED",Message="الشحنة مسندة بالفعل لنفس الطرف."};Require(live.Length==0,"الشحنة لها إسناد قائم مختلف؛ لن يُستبدل من ملف Excel.");
  }
  Require(string.IsNullOrEmpty(row.Input.Version)||row.Input.Version.Equals(row.Version,StringComparison.OrdinalIgnoreCase),"الشحنة تغيرت منذ تنزيل القالب؛ أعد تنزيلها ومراجعتها.");
  if(kind is "receiving" or "sorting"){
   Require(await(from w in db.Set<CoreWarehouse>() join b in db.Set<CoreBranch>() on w.BranchID equals b.BranchID where w.WarehouseID==row.WarehouseId&&b.CompanyID==company&&b.BranchID==s.BranchID&&b.IsActive&&w.IsActive select w.WarehouseID).AnyAsync(ct),"المخزن غير نشط أو لا يخص فرع الشحنة.");
   Require(kind=="receiving"?s.CurrentStatusCode=="CREATED"&&s.CurrentLocationType=="MERCHANT"&&!s.ReceivedAt.HasValue:s.CurrentStatusCode=="RECEIVED_FROM_MERCHANT"&&s.CurrentLocationType=="WAREHOUSE"&&s.ReceivingWarehouseID==row.WarehouseId,"حالة الشحنة أو مخزن الاستلام لا يسمح بهذه العملية.");
  }else {
   Require(s.CurrentStatusCode=="SORTED"&&s.CurrentLocationType=="WAREHOUSE","يجب فرز الشحنة داخل المخزن قبل الإسناد.");
   var owner=row.AssigneeId!.Value;var gov=s.GovernorateID;var area=s.AreaID;
   Require(row.AssigneeType=="COURIER"?await db.Set<PartyCourier>().AnyAsync(p=>p.CompanyID==company&&p.CourierID==owner&&p.IsActive&&p.BranchID==s.BranchID,ct)&&await db.Set<PartyCourierCoverage>().AnyAsync(p=>p.CourierID==owner&&p.GovernorateID==gov&&(p.AreaID==null||p.AreaID==area)&&p.IsActive,ct):await db.Set<PartyAgent>().AnyAsync(p=>p.CompanyID==company&&p.AgentID==owner&&p.IsActive,ct)&&await db.Set<PartyAgentBranch>().AnyAsync(p=>p.AgentID==owner&&p.BranchID==s.BranchID&&p.IsActive,ct)&&await db.Set<PartyAgentCoverage>().AnyAsync(p=>p.AgentID==owner&&p.GovernorateID==gov&&(p.AreaID==null||p.AreaID==area)&&p.IsActive,ct),"الطرف غير نشط أو لا يغطي المنطقة أو غير مرتبط بفرع الشحنة.");var price=await Quote(db,row.AssigneeType!,company,owner,gov,area,ct);row=row with{PriceId=price.Id,PriceVersion=price.Version,Fee=price.Fee};
  }
  return row;
 }
 public async Task<ShipmentExcelRow> VerifyShipmentExcelRowAsync(string kind,long company,ShipmentExcelRow row,CancellationToken ct){await using var db=await Open(ct);return await Inspect(db,kind,company,row,ct);}
 sealed class CreationReceipt {public long ShipmentID{get;set;}public long MerchantPriceID{get;set;}public decimal ShippingFee{get;set;}}
 sealed class AssignmentReceipt {public long AssignmentID{get;set;}public byte[] RowVersion{get;set;}=null!;public long PriceID{get;set;}public decimal Fee{get;set;}}
 public async Task<ShipmentExcelResult> SaveShipmentExcelRowAsync(ShipmentExcelPlan plan,ShipmentExcelRow row,CancellationToken ct){
  ShipmentExcelResult Error(string message)=>new(row.Input.Row,"ERROR",message,row.ShipmentId,row.TrackingNo);
  try {
   await using var db=await Open(ct);await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);await Security.AdministratorGuard.LockCompanyAsync(db,plan.Company,ct);
   var operation="SHIPMENT_EXCEL_"+plan.Kind;var actor=plan.Actor.ToString(System.Globalization.CultureInfo.InvariantCulture);var key=plan.RequestId.ToString("N")+"."+row.Input.Row;var hash=SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(row));
   var replay=await db.Set<AdminIdempotencyRecord>().AsNoTracking().SingleOrDefaultAsync(r=>r.CompanyID==plan.Company&&r.OperationCode==operation&&r.ActorScope==actor&&r.IdempotencyKey==key,ct);
   if(replay is not null){if(!replay.RequestHash.SequenceEqual(hash))return Error("نفس الطلب ببيانات مختلفة؛ أعد التحقق.");var previous=JsonSerializer.Deserialize<ShipmentExcelResult>(replay.ResponseJson!)!;return previous with{Status="UNCHANGED",Message="العملية منفذة بالفعل؛ لم تتكرر."};}
   var current=await Inspect(db,plan.Kind,plan.Company,row,ct);ShipmentExcelResult result;
   if(current.Status=="UNCHANGED")result=new(row.Input.Row,"UNCHANGED",current.Message,current.ShipmentId,current.TrackingNo);
   else {
    if(row.Status=="UNCHANGED")return Error("العملية تغيرت بعد التحقق؛ أعد المراجعة.");if(plan.Kind!="creation"&&current.Version!=row.Version)return Error("الشحنة تغيرت بعد التحقق؛ لم تُنفذ العملية.");if(current.PriceId!=row.PriceId||current.PriceVersion!=row.PriceVersion||current.Fee!=row.Fee)return Error("سعر العملية تغير بعد التحقق؛ أعد التحقق قبل التنفيذ.");
    var args=new List<SqlParameter>();void P(string name,object? value)=>args.Add(new SqlParameter(name,value??DBNull.Value));P("@CompanyID",plan.Company);P("@ActorID",plan.Actor);string command;
    if(plan.Kind=="creation"){
     var r=row.Creation!;P("@MerchantID",r.MerchantId);P("@BranchID",r.BranchId);P("@GovernorateID",r.GovernorateId);P("@AreaID",r.AreaId);P("@CustomerName",r.CustomerName);P("@CustomerMobile",r.CustomerMobile);P("@CustomerAddress",r.CustomerAddress);P("@OrderAmount",r.OrderAmount);P("@ItemCount",r.ItemCount);P("@MerchantOrderNo",r.MerchantOrderNo);P("@Description",r.ShipmentDescription);
     command="EXEC ops.usp_ApiShipment_Create @CompanyID,@ActorID,@MerchantID,@BranchID,@GovernorateID,@AreaID,@CustomerName,@CustomerMobile,@CustomerAddress,@OrderAmount,@ItemCount,@MerchantOrderNo,@Description";
    }else if(plan.Kind=="sorting"){
     P("@WarehouseID",row.WarehouseId);P("@BatchNo","XL-"+plan.RequestId.ToString("N")+"-"+row.Input.Row);P("@Items",JsonSerializer.Serialize(new[]{new{Id=row.ShipmentId,Version=row.Version}}));command="EXEC ops.usp_ApiSorting_Create @CompanyID,@ActorID,@WarehouseID,@BatchNo,@Items";
    }else {
     P("@ShipmentID",row.ShipmentId);P("@ExpectedVersion",Convert.FromHexString(row.Version!));
     if(plan.Kind=="receiving"){P("@WarehouseID",row.WarehouseId);P("@Notes",row.Notes);command="EXEC ops.usp_ApiShipment_Receive @CompanyID,@ActorID,@ShipmentID,@WarehouseID,@ExpectedVersion,@Notes";}
     else {P("@AssigneeType",row.AssigneeType);P("@AssigneeID",row.AssigneeId);command="EXEC ops.usp_ApiAssignment_Create @CompanyID,@ActorID,@ShipmentID,@ExpectedVersion,@AssigneeType,@AssigneeID";}
    }
    if(plan.Kind=="creation"){var receipt=(await db.Database.SqlQueryRaw<CreationReceipt>(command,args.Cast<object>().ToArray()).ToArrayAsync(ct)).Single();if(receipt.MerchantPriceID!=row.PriceId||receipt.ShippingFee!=row.Fee)return Error("تغير السعر عند التنفيذ؛ أعد التحقق. لم تحفظ الشحنة.");}
    else if(plan.Kind=="assignment"){var receipt=(await db.Database.SqlQueryRaw<AssignmentReceipt>(command,args.Cast<object>().ToArray()).ToArrayAsync(ct)).Single();if(receipt.PriceID!=row.PriceId||receipt.Fee!=row.Fee)return Error("تغير سعر الإسناد عند التنفيذ؛ أعد التحقق. لم يحفظ الإسناد.");}
    else await db.Database.ExecuteSqlRawAsync(command,args.Cast<object>(),ct);
    var saved=await Inspect(db,plan.Kind,plan.Company,row with{Input=row.Input with{Version=null}},ct);if(saved.Status!="UNCHANGED")return Error("لم تؤكد قاعدة البيانات تنفيذ العملية؛ أعد التحقق.");result=new(row.Input.Row,"SAVED","تم تنفيذ العملية.",saved.ShipmentId,saved.TrackingNo);
   }
   db.Add(new AdminIdempotencyRecord{CompanyID=plan.Company,OperationCode=operation,ActorScope=actor,IdempotencyKey=key,RequestHash=hash,ProcessingStatus="COMPLETED",ResponseStatusCode=200,ResponseJson=JsonSerializer.Serialize(result),CompletedAt=DateTime.UtcNow});await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return result;
  }catch(ArgumentException e){return Error(e.Message);}catch(SqlException e)when(e.Number is >=59200 and <=59703||e.Number is 2601 or 2627){return Error("الشحنة أو المخزن أو الطرف تغير أو لا يستوفي قواعد التشغيل؛ أعد المراجعة.");}catch(Exception e)when(e is SqlException or DbUpdateException or InvalidOperationException){logger.LogError(e,"Shipment Excel failed for company {Company} row {Row}",plan.Company,row.Input.Row);return new(row.Input.Row,"UNKNOWN","تعذر تأكيد التنفيذ؛ أعد تأكيد نفس المعاينة قبل بدء طلب جديد.",row.ShipmentId,row.TrackingNo);}
 }
}
