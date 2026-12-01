using System.Data;
using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using LogisticsERP.Application.BranchAccess;
using LogisticsERP.Application.MasterData;
using LogisticsERP.Data.Database;
using LogisticsERP.Data.Entities;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
namespace LogisticsERP.Data.Repositories;

public sealed class EfMasterDataRepository(IDbContextFactory<LogisticsErpDbContext> factory, BranchAccessContext scope,ILogger<EfMasterDataRepository> logger) : IMasterRepository
{
    static readonly Dictionary<string,(Type Type,string Key,string Code)> Types = new()
    { ["branches"]=(typeof(CoreBranch),"BranchID","BranchCode"), ["warehouses"]=(typeof(CoreWarehouse),"WarehouseID","WarehouseCode"), ["merchants"]=(typeof(PartyMerchant),"MerchantID","MerchantCode"), ["couriers"]=(typeof(PartyCourier),"CourierID","CourierCode"), ["agents"]=(typeof(PartyAgent),"AgentID","AgentCode") };
    static string Property(string key) => key switch { "nationalId" => "NationalID", _ => char.ToUpperInvariant(key[0])+key[1..] };
    static object? Get(object value,string property) => value.GetType().GetProperty(property)!.GetValue(value);
    static void Set(object value,string property,object? field) => value.GetType().GetProperty(property)!.SetValue(value,field);
    static string CanonicalList(IEnumerable<string> values) => string.Join(';', values.Order(StringComparer.OrdinalIgnoreCase));
    async Task<LogisticsErpDbContext> Open(CancellationToken ct)
    { var db=await factory.CreateDbContextAsync(ct); try { await BranchSqlContext.Open((SqlConnection)db.Database.GetDbConnection(),ct,scope); return db; } catch { await db.DisposeAsync(); throw; } }
    static async Task<List<object>> Entities(LogisticsErpDbContext db,string kind,long company,CancellationToken ct,long? id=null,string? code=null,string? branchCode=null) => kind switch
    {
        "branches" => (await db.Branches.Where(x=>x.CompanyID==company&&(id==null||x.BranchID==id)&&(code==null||x.BranchCode==code)).OrderBy(x=>x.BranchID).ToListAsync(ct)).Cast<object>().ToList(),
        "warehouses" => (await db.Warehouses.Where(x=>(id==null||x.WarehouseID==id)&&(code==null||x.WarehouseCode==code)&&db.Branches.Any(b=>b.BranchID==x.BranchID&&b.CompanyID==company&&(branchCode==null||b.BranchCode==branchCode))).OrderBy(x=>x.WarehouseID).ToListAsync(ct)).Cast<object>().ToList(),
        "merchants" => (await db.PartyMerchants.Where(x=>x.CompanyID==company&&(id==null||x.MerchantID==id)&&(code==null||x.MerchantCode==code)).OrderBy(x=>x.MerchantID).ToListAsync(ct)).Cast<object>().ToList(),
        "couriers" => (await db.PartyCouriers.Where(x=>x.CompanyID==company&&(id==null||x.CourierID==id)&&(code==null||x.CourierCode==code)).OrderBy(x=>x.CourierID).ToListAsync(ct)).Cast<object>().ToList(),
        "agents" => (await db.PartyAgents.Where(x=>x.CompanyID==company&&(id==null||x.AgentID==id)&&(code==null||x.AgentCode==code)).OrderBy(x=>x.AgentID).ToListAsync(ct)).Cast<object>().ToList(),
        _ => throw new ArgumentException("Unknown master data kind.")
    };
    static async Task<MasterSnapshot> Snapshot(LogisticsErpDbContext db,string kind,long company,CancellationToken ct,long? targetId=null,string? targetCode=null,string? targetBranchCode=null)
    {
        var d=MasterDefinitions.Get(kind); var mapping=Types[kind];
        var branches=d.Fields.Any(f=>f.Type is "branch" or "branches") ? await db.Branches.AsNoTracking().Where(x=>x.CompanyID==company).ToListAsync(ct) : [];
        var branchMap=branches.ToDictionary(x=>x.BranchID);
        var governments = d.Fields.Any(x=>x.Type=="coverage") ? await db.Governorates.AsNoTracking().ToListAsync(ct) : [];
        var areas = d.Fields.Any(x=>x.Type=="coverage") ? await db.Areas.AsNoTracking().ToListAsync(ct) : [];
        var govMap=governments.ToDictionary(x=>x.GovernorateID); var areaMap=areas.ToDictionary(x=>x.AreaID);
        var entities=await Entities(db,kind,company,ct,targetId,targetCode,targetBranchCode);
        var ids=entities.Select(x=>(long)Get(x,mapping.Key)!).ToArray();
        var targeted=targetId.HasValue||targetCode is not null;
        // Restrict link queries to the current tenant through their parent, never a caller-supplied tenant ID.
        var merchantLinks = kind=="merchants" ? await db.PartyMerchantBranchs.AsNoTracking().Where(x=>db.PartyMerchants.Any(p=>p.MerchantID==x.MerchantID&&p.CompanyID==company)&&x.IsActive&&(!targeted||ids.Contains(x.MerchantID))).ToListAsync(ct) : [];
        var agentLinks = kind=="agents" ? await db.PartyAgentBranchs.AsNoTracking().Where(x=>db.PartyAgents.Any(p=>p.AgentID==x.AgentID&&p.CompanyID==company)&&x.IsActive&&(!targeted||ids.Contains(x.AgentID))).ToListAsync(ct) : [];
        var courierCoverage = kind=="couriers" ? await db.PartyCourierCoverages.AsNoTracking().Where(x=>db.PartyCouriers.Any(p=>p.CourierID==x.CourierID&&p.CompanyID==company)&&x.IsActive&&(!targeted||ids.Contains(x.CourierID))).ToListAsync(ct) : [];
        var agentCoverage = kind=="agents" ? await db.PartyAgentCoverages.AsNoTracking().Where(x=>db.PartyAgents.Any(p=>p.AgentID==x.AgentID&&p.CompanyID==company)&&x.IsActive&&(!targeted||ids.Contains(x.AgentID))).ToListAsync(ct) : [];
        string Coverage(int g,int? a) => govMap[g].Code+"/"+(a.HasValue ? areaMap[a.Value].Code : "*");
        var records = new List<MasterRecord>();
        foreach(var entity in entities)
        {
            var id=(long)Get(entity,mapping.Key)!; var values=new Dictionary<string,string>();
            foreach(var f in d.Fields)
            {
                values[f.Key]=f.Key switch
                {
                    "code" => (string)Get(entity,mapping.Code)!,
                    "branchCode" => branchMap[(long)Get(entity,"BranchID")!].BranchCode,
                    "branchCodes" => CanonicalList(kind=="merchants" ? merchantLinks.Where(x=>x.MerchantID==id).Select(x=>branchMap[x.BranchID].BranchCode) : agentLinks.Where(x=>x.AgentID==id).Select(x=>branchMap[x.BranchID].BranchCode)),
                    "defaultBranchCode" => merchantLinks.FirstOrDefault(x=>x.MerchantID==id&&x.IsDefault) is { } link ? branchMap[link.BranchID].BranchCode : "",
                    "coverageCodes" => CanonicalList(kind=="couriers" ? courierCoverage.Where(x=>x.CourierID==id).Select(x=>Coverage(x.GovernorateID,x.AreaID)) : agentCoverage.Where(x=>x.AgentID==id).Select(x=>Coverage(x.GovernorateID,x.AreaID))),
                    _ => Get(entity,Property(f.Key)) is bool flag ? flag ? "true" : "false" : (string?)Get(entity,Property(f.Key)) ?? ""
                };
            }
            var row=new MasterRecord(id,values);
            // Include the stored party status as well as scalar fields and active links in concurrency checks.
            var version=Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new {id,Values=values.OrderBy(x=>x.Key).ToArray(),Status=entity.GetType().GetProperty("StatusCode")?.GetValue(entity)})));
            records.Add(row with{Version=version});
        }
        return new(records.ToArray(),branches.Select(x=>new MasterOption(x.BranchCode,x.BranchCode+" — "+x.Name,x.IsActive)).ToArray(),
            governments.Select(g=>new MasterOption(g.Code+"/*",g.Code+"/* — "+(g.NameAr??g.NameEn)+" (كل المناطق)",g.IsActive)).Concat(areas.Select(a=>new MasterOption(Coverage(a.GovernorateID,a.AreaID),Coverage(a.GovernorateID,a.AreaID)+" — "+(a.NameAr??a.NameEn),a.IsActive&&govMap[a.GovernorateID].IsActive))).ToArray());
    }
    public async Task<MasterSnapshot> GetAllMasterDataAsync(string kind,long company,CancellationToken ct)
    { await using var db=await Open(ct); return await Snapshot(db,kind,company,ct); }
    static bool Same(Dictionary<string,string> a,Dictionary<string,string> b) => a.Count==b.Count&&a.All(x=>b.GetValueOrDefault(x.Key)==x.Value);
    public async Task<MasterRowResult?> GetPreviousMasterResultAsync(string kind,long company,long actor,Guid requestId,MasterInput input,CancellationToken ct)
    {
        await using var db=await Open(ct);var operation="MASTER_DATA_"+kind;var actorText=actor.ToString(CultureInfo.InvariantCulture);var key=requestId.ToString("N")+":"+input.Row;
        var record=await db.AdminIdempotencyRecords.AsNoTracking().SingleOrDefaultAsync(x=>x.CompanyID==company&&x.OperationCode==operation&&x.ActorScope==actorText&&x.IdempotencyKey==key,ct);
        if(record is null)return null;
        return SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(input)).SequenceEqual(record.RequestHash)&&record.ProcessingStatus=="COMPLETED" ? JsonSerializer.Deserialize<MasterRowResult>(record.ResponseJson!) : new(input.Row,"ERROR","معرف الطلب مستخدم لبيانات مختلفة.");
    }
    public async Task<MasterRowResult> SaveMasterDataAsync(MasterPlan plan,MasterPlannedRow row,CancellationToken ct)
    {
        var commitStarted=false;
        try
        {
            await using var db=await Open(ct); await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
            var company=await db.Companies.FromSqlInterpolated($"SELECT * FROM core.Company WITH(UPDLOCK,HOLDLOCK) WHERE CompanyID={plan.Company}").SingleOrDefaultAsync(ct);
            if(company is null) return new(row.Input.Row,"ERROR","الشركة غير موجودة.");
            var operation="MASTER_DATA_"+plan.Kind;var actor=plan.Actor.ToString(CultureInfo.InvariantCulture);var key=plan.RequestId.ToString("N")+":"+row.Input.Row;
            var hash=SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(row.Input));
            var replay=await db.AdminIdempotencyRecords.AsNoTracking().SingleOrDefaultAsync(x=>x.CompanyID==plan.Company&&x.OperationCode==operation&&x.ActorScope==actor&&x.IdempotencyKey==key,ct);
            if(replay is not null) return hash.SequenceEqual(replay.RequestHash) && replay.ProcessingStatus=="COMPLETED" ? JsonSerializer.Deserialize<MasterRowResult>(replay.ResponseJson!)! : new(row.Input.Row,"ERROR","معرف الطلب مستخدم لبيانات مختلفة.");
            var snapshot=await Snapshot(db,plan.Kind,plan.Company,ct,row.Id,row.Id.HasValue?null:row.Values["code"],row.Id.HasValue?null:row.Values.GetValueOrDefault("branchCode"));
            var current=row.Id.HasValue ? snapshot.Records.SingleOrDefault(x=>x.Id==row.Id) : snapshot.Records.SingleOrDefault(x=>MasterDefinitions.Key(MasterDefinitions.Get(plan.Kind),x.Values).Equals(MasterDefinitions.Key(MasterDefinitions.Get(plan.Kind),row.Values),StringComparison.OrdinalIgnoreCase));
            MasterRowResult Error(string text)=>new(row.Input.Row,"ERROR",text,row.Id);
            if(row.Id.HasValue && current is null) return Error("السجل لم يعد موجودًا ضمن نطاقك.");
            if(current is not null && !Same(current.Values,row.Values) && (row.Id is null || current.Version!=row.Version)) return Error("السجل تغير بعد التحقق؛ أعد قراءة البيانات والتحقق.");
            if(current is not null && (!row.Values["code"].Equals(current.Values["code"],StringComparison.OrdinalIgnoreCase) || plan.Kind is "warehouses" or "couriers" && !row.Values["branchCode"].Equals(current.Values["branchCode"],StringComparison.OrdinalIgnoreCase))) return Error("تغيير الكود أو نقل الفرع غير مسموح.");
            MasterRowResult result;
            if(current is not null && Same(current.Values,row.Values)) result=new(row.Input.Row,"UNCHANGED",Id:current.Id);
            else
            {
                var v=row.Values;var active=v["isActive"]=="true";
                if(!company.IsActive && (active || current is null)) return Error("الشركة غير نشطة.");
                foreach(var f in MasterDefinitions.Get(plan.Kind).Fields.Where(f=>f.Type is "branch" or "branches" or "coverage"))
                foreach(var value in v[f.Key].Split(';',StringSplitOptions.RemoveEmptyEntries))
                {
                    var option=(f.Type=="coverage"?snapshot.Coverage:snapshot.Branches).FirstOrDefault(x=>x.Value.Equals(value,StringComparison.OrdinalIgnoreCase));
                    if(option is null || !option.IsActive && (active || current is null || !current.Values.GetValueOrDefault(f.Key,"").Split(';').Contains(value,StringComparer.OrdinalIgnoreCase))) return Error("الفرع أو التغطية تغير أو لم يعد نشطًا؛ أعد التحقق.");
                }
                var mapping=Types[plan.Kind]; var entity=current is null ? Activator.CreateInstance(mapping.Type)! : (await Entities(db,plan.Kind,plan.Company,ct,current.Id)).Single();
                long? branch=null;
                if(v.TryGetValue("branchCode",out var branchCode)) branch=(await db.Branches.SingleAsync(x=>x.CompanyID==plan.Company&&x.BranchCode==branchCode,ct)).BranchID;
                if(plan.Kind=="warehouses")
                {
                    var warehouse=(CoreWarehouse)entity;
                    if(current is not null && warehouse.IsDefault && warehouse.IsActive && (!active || v["isDefault"]!="true")) return Error("اختر مخزنًا افتراضيًا بديلًا قبل تعطيل المخزن الحالي أو إزالة صفته.");
                    if(v["isDefault"]=="true")
                    {
                        var defaults=await db.Warehouses.Where(x=>x.BranchID==branch&&x.IsDefault&&x.IsActive&&x.WarehouseID!=(current==null?0:current.Id)).ToListAsync(ct);
                        foreach(var other in defaults) { other.IsDefault=false; db.AdminAuditLogs.Add(new(){CompanyID=plan.Company,UserID=plan.Actor,BranchID=branch,EntityType="core.Warehouse",EntityID=other.WarehouseID.ToString(),ActionCode="DEFAULT_REPLACED",NewValueJson="{\"isDefault\":false}"}); }
                        // Release the filtered unique default index before inserting the new default, within the same transaction.
                        await db.SaveChangesAsync(ct);
                    }
                }
                if(current is null) { if(plan.Kind!="warehouses") Set(entity,"CompanyID",plan.Company); db.Add(entity); }
                Set(entity,mapping.Code,v["code"]);
                foreach(var f in MasterDefinitions.Get(plan.Kind).Fields.Where(f=>f.Key is not ("code" or "branchCode" or "branchCodes" or "defaultBranchCode" or "coverageCodes"))) Set(entity,Property(f.Key),f.Type=="boolean" ? (object)(v[f.Key]=="true") : string.IsNullOrEmpty(v[f.Key]) ? null : v[f.Key]);
                if(branch.HasValue) Set(entity,"BranchID",branch.Value);
                if(entity.GetType().GetProperty("StatusCode") is not null) Set(entity,"StatusCode",active?"ACTIVE":"INACTIVE");
                await db.SaveChangesAsync(ct); var id=(long)Get(entity,mapping.Key)!;
                await SaveLinks(db,plan.Kind,id,plan.Company,v,ct);
                db.AdminAuditLogs.Add(new(){CompanyID=plan.Company,UserID=plan.Actor,BranchID=plan.Kind=="branches"?id:branch,EntityType=(plan.Kind is "branches" or "warehouses"?"core.":"party.")+mapping.Type.Name.Replace("Core","").Replace("Party",""),EntityID=id.ToString(),ActionCode=current is null?"CREATE":"UPDATE",OldValueJson=current is null?null:JsonSerializer.Serialize(current.Values),NewValueJson=JsonSerializer.Serialize(new{Values=v,Source="MASTER_DATA",Row=row.Input.Row})});
                result=new(row.Input.Row,current is null?"CREATED":"UPDATED",Id:id);
            }
            db.AdminIdempotencyRecords.Add(new(){CompanyID=plan.Company,OperationCode=operation,ActorScope=actor,IdempotencyKey=key,RequestHash=hash,ProcessingStatus="COMPLETED",ResponseStatusCode=200,ResponseJson=JsonSerializer.Serialize(result),CompletedAt=DateTime.UtcNow});
            await db.SaveChangesAsync(ct); commitStarted=true; await tx.CommitAsync(ct); return result;
        }
        catch(Exception ex) when(!ct.IsCancellationRequested && ex is not OutOfMemoryException)
        {
            logger.LogError(ex,"Master data save failed for {Kind}, row {Row}; commit started: {CommitStarted}",plan.Kind,row.Input.Row,commitStarted);
            if(commitStarted) return new(row.Input.Row,"UNKNOWN","تعذر تأكيد نتيجة الحفظ. أعد نفس الطلب؛ لن تتكرر البيانات.",row.Id);
            return new(row.Input.Row,"ERROR",ex is DbUpdateException {InnerException:SqlException sql} && sql.Number is 2601 or 2627 ? "الكود أو ربط البيانات مكرر." : "لم يتم حفظ الصف. راجع البيانات أو صلاحيات قاعدة البيانات وأعد التحقق.",row.Id);
        }
    }
    static async Task SaveLinks(LogisticsErpDbContext db,string kind,long id,long company,Dictionary<string,string> values,CancellationToken ct)
    {
        var branches=await db.Branches.Where(x=>x.CompanyID==company).ToListAsync(ct);
        if(kind is "merchants" or "agents")
        {
            var wanted=values["branchCodes"].Split(';',StringSplitOptions.RemoveEmptyEntries).Select(code=>branches.Single(x=>x.BranchCode.Equals(code,StringComparison.OrdinalIgnoreCase)).BranchID).ToHashSet();
            if(kind=="merchants")
            {
                var links=await db.PartyMerchantBranchs.Where(x=>x.MerchantID==id).ToListAsync(ct);
                var defaultCode=values["defaultBranchCode"];
                foreach(var link in links) { link.IsActive=wanted.Contains(link.BranchID); link.IsDefault=false; }
                await db.SaveChangesAsync(ct);
                foreach(var branch in wanted) { var link=links.FirstOrDefault(x=>x.BranchID==branch); if(link is null) {link=new(){MerchantID=id,BranchID=branch};db.PartyMerchantBranchs.Add(link);} link.IsActive=true; link.IsDefault=branches.Single(x=>x.BranchID==branch).BranchCode.Equals(defaultCode,StringComparison.OrdinalIgnoreCase); }
            }
            else
            {
                var links=await db.PartyAgentBranchs.Where(x=>x.AgentID==id).ToListAsync(ct);
                foreach(var link in links) link.IsActive=wanted.Contains(link.BranchID);
                foreach(var branch in wanted.Where(b=>links.All(x=>x.BranchID!=b))) db.PartyAgentBranchs.Add(new(){AgentID=id,BranchID=branch,IsActive=true});
            }
        }
        if(kind is "couriers" or "agents")
        {
            var govs=await db.Governorates.ToListAsync(ct);var areas=await db.Areas.ToListAsync(ct);
            var wanted=values["coverageCodes"].Split(';',StringSplitOptions.RemoveEmptyEntries).Select(code=>{var parts=code.Split('/');var g=govs.Single(x=>x.Code.Equals(parts[0],StringComparison.OrdinalIgnoreCase)).GovernorateID;return (Gov:g,Area:parts[1]=="*"?(int?)null:areas.Single(x=>x.GovernorateID==g&&x.Code.Equals(parts[1],StringComparison.OrdinalIgnoreCase)).AreaID);}).ToHashSet();
            if(kind=="couriers") {var links=await db.PartyCourierCoverages.Where(x=>x.CourierID==id).ToListAsync(ct);foreach(var link in links)link.IsActive=wanted.Contains((link.GovernorateID,link.AreaID));foreach(var item in wanted.Where(i=>links.All(x=>x.GovernorateID!=i.Gov||x.AreaID!=i.Area)))db.PartyCourierCoverages.Add(new(){CourierID=id,GovernorateID=item.Gov,AreaID=item.Area,IsActive=true});}
            else {var links=await db.PartyAgentCoverages.Where(x=>x.AgentID==id).ToListAsync(ct);foreach(var link in links)link.IsActive=wanted.Contains((link.GovernorateID,link.AreaID));foreach(var item in wanted.Where(i=>links.All(x=>x.GovernorateID!=i.Gov||x.AreaID!=i.Area)))db.PartyAgentCoverages.Add(new(){AgentID=id,GovernorateID=item.Gov,AreaID=item.Area,IsActive=true});}
        }
        await db.SaveChangesAsync(ct);
    }
}
