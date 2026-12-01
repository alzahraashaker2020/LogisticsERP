using System.Globalization;
using LogisticsERP.Application.MasterData;
using LogisticsERP.Application.BranchAccess;
namespace LogisticsERP.Application.Shipments;
public sealed record ShipmentExcelChoice(string Value,string Label,long Id,long? ParentId,bool IsActive,string? Type=null);
public sealed record ShipmentExcelFilter(int? GovernorateId=null,int? AreaId=null,long? MerchantId=null,long? BranchId=null);
public sealed record ShipmentExcelReferences(Dictionary<string,ShipmentExcelChoice[]> Options);
public sealed class ShipmentExcelAccess {public bool Couriers{get;set;} public bool Agents{get;set;}}
public sealed record ShipmentExcelRow(MasterInput Input,ShipmentRequest? Creation,long? ShipmentId,string? Version,long? WarehouseId,string? AssigneeType,long? AssigneeId,string? Notes,string Status,string? Message=null,long? PriceId=null,string? PriceVersion=null,decimal? Fee=null,string? TrackingNo=null);
public sealed record ShipmentExcelPlan(long Company,long Actor,string Kind,Guid RequestId,DateTimeOffset Expires,ShipmentExcelRow[] Rows,long? BranchId,bool AllBranches);
public sealed record ShipmentExcelPreview(string Token,ShipmentExcelRow[] Rows);
public sealed record ShipmentExcelResult(int Row,string Status,string? Message,long? Id=null,string? TrackingNo=null);
public sealed record ShipmentExcelOutcome(ShipmentExcelResult[] Rows,string? ErrorsToken);
public sealed record ShipmentExcelErrors(long Company,long Actor,string Kind,DateTimeOffset Expires,MasterInput[] Rows,long? BranchId,bool AllBranches);
public interface IShipmentExcelRepository {
 Task<ShipmentExcelReferences> GetAllShipmentExcelReferencesAsync(string kind,long company,CancellationToken ct);
 Task<MasterRecord[]> GetEligibleShipmentExcelRowsAsync(string kind,long company,ShipmentExcelFilter filter,CancellationToken ct);
 Task<ShipmentExcelRow> VerifyShipmentExcelRowAsync(string kind,long company,ShipmentExcelRow row,CancellationToken ct);
 Task<ShipmentExcelResult> SaveShipmentExcelRowAsync(ShipmentExcelPlan plan,ShipmentExcelRow row,CancellationToken ct);
}
public sealed class ShipmentExcelService(IShipmentExcelRepository repository,IMasterWorkbook workbook,IMasterTokenProtector protector,BranchAccessContext scope) {
 public static readonly string[] Kinds=["creation","receiving","sorting","assignment"];
 public static MasterDefinition Definition(string kind){
  MasterField F(string key,string label,int length,bool required=true,string type="text")=>new(key,label,length,required,type);
  var fields=kind=="creation"?new[]{F("merchant","التاجر",300,true,"choice"),F("branch","فرع الاستلام",300,true,"branch"),F("area","المحافظة / المنطقة",300,true,"coverage"),F("orderNo","رقم طلب التاجر",100),F("name","اسم المستلم",200),F("mobile","هاتف المستلم",30),F("address","العنوان",500),F("amount","قيمة البضاعة",30),F("items","عدد القطع",10),F("description","وصف الشحنة",500,false)}:kind=="assignment"?new[]{F("tracking","رقم الشحنة",50),F("assignee","المندوب / الوكيل",300,true,"choice")}:kind=="sorting"?new[]{F("tracking","رقم الشحنة",50),F("warehouse","الفرع / المخزن",300,true,"choice")}:new[]{F("tracking","رقم الشحنة",50),F("warehouse","الفرع / المخزن",300,true,"choice"),F("notes","ملاحظات",1000,false)};
  if(!Kinds.Contains(kind))throw new ArgumentException("نوع العملية غير صالح.");return new("shipment-excel-"+kind,"عمليات الشحن","","",fields);
 }
 public async Task<byte[]> DownloadTemplateAsync(string kind,long company,bool empty,ShipmentExcelFilter filter,CancellationToken ct){
  var refs=await repository.GetAllShipmentExcelReferencesAsync(kind,company,ct);var rows=kind=="creation"||empty?[]:await repository.GetEligibleShipmentExcelRowsAsync(kind,company,filter,ct);
  MasterOption[] Options(string key)=>refs.Options.GetValueOrDefault(key,[]).Select(c=>new MasterOption(c.Value,c.Label,c.IsActive)).ToArray();
  return workbook.Template(Definition(kind),company,new(rows,Options("branch"),Options("area"),refs.Options.ToDictionary(p=>p.Key,p=>Options(p.Key))));
 }
 public async Task<ShipmentExcelPreview> VerifyWorkbookAsync(string kind,long company,long actor,byte[] bytes,CancellationToken ct){
  var definition=Definition(kind);var input=workbook.Read(definition,company,bytes);if(input.Length is <1 or >100)throw new ArgumentException("ارفع من 1 إلى 100 شحنة في الدفعة.");var refs=await repository.GetAllShipmentExcelReferencesAsync(kind,company,ct);var rows=new List<ShipmentExcelRow>();
  foreach(var item in input){var row=new ShipmentExcelRow(item,null,item.Id,item.Version,null,null,null,null,"ERROR");try{
    if(item.Error is not null)throw new ArgumentException(item.Error);foreach(var field in definition.Fields){var value=item.Values[field.Key].Trim();if(value.Length>field.MaxLength||field.Required&&value.Length==0)throw new ArgumentException("راجع حقل "+field.Label+"؛ مطلوب وبالطول المسموح.");item.Values[field.Key]=value;}
    ShipmentExcelChoice Choice(string key){var text=item.Values[key];return refs.Options.GetValueOrDefault(key,[]).FirstOrDefault(c=>c.IsActive&&(c.Value==text||c.Label==text))??throw new ArgumentException("اختر قيمة نشطة وصحيحة لحقل "+definition.Fields.Single(f=>f.Key==key).Label+" من القالب.");}
    if(kind=="creation"){
     var merchant=Choice("merchant");var branch=Choice("branch");var area=Choice("area");if(!decimal.TryParse(item.Values["amount"],NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out var amount)||amount<0||amount>9999999999999.99m||decimal.Round(amount,2)!=amount)throw new ArgumentException("قيمة البضاعة رقم موجب أو صفر، بمنزلتين عشريتين كحد أقصى.");if(!int.TryParse(item.Values["items"],NumberStyles.None,CultureInfo.InvariantCulture,out var count)||count<=0)throw new ArgumentException("عدد القطع عدد صحيح موجب.");
     row=row with{Creation=new(merchant.Id,branch.Id,(int)area.ParentId!,(int)area.Id,item.Values["name"],item.Values["mobile"],item.Values["address"],amount,count,item.Values["orderNo"],string.IsNullOrEmpty(item.Values["description"])?null:item.Values["description"]),Status="CREATE"};
    }else if(kind=="assignment"){var party=Choice("assignee");row=row with{AssigneeId=party.Id,AssigneeType=party.Type,Status="ASSIGN"};}
    else {var wh=Choice("warehouse");row=row with{WarehouseId=wh.Id,Notes=item.Values.GetValueOrDefault("notes",""),Status=kind=="sorting"?"SORT":"RECEIVE"};}
    row=await repository.VerifyShipmentExcelRowAsync(kind,company,row,ct);
   }catch(ArgumentException e){row=row with{Status="ERROR",Message=e.Message};}
   rows.Add(row);
  }
  var duplicates=rows.Where(r=>r.Status!="ERROR").GroupBy(r=>kind=="creation"?$"{r.Creation!.MerchantId}/{r.Creation.MerchantOrderNo!.ToUpperInvariant()}":r.ShipmentId!.Value.ToString()).Where(g=>g.Count()>1).SelectMany(g=>g.Select(r=>r.Input.Row)).ToHashSet();
  rows=rows.Select(r=>duplicates.Contains(r.Input.Row)?r with{Status="ERROR",Message="الشحنة أو رقم طلب التاجر مكرر داخل الملف؛ احتفظ بصف واحد."}:r).ToList();
  var plan=new ShipmentExcelPlan(company,actor,kind,Guid.NewGuid(),DateTimeOffset.UtcNow.AddMinutes(15),rows.ToArray(),scope.BranchId,scope.Scope?.AllBranches==true);return new(protector.Protect(plan),plan.Rows);
 }
 public async Task<ShipmentExcelOutcome> ImportWorkbookAsync(string kind,long company,long actor,string token,CancellationToken ct){var plan=protector.Unprotect<ShipmentExcelPlan>(token);Check(plan.Company,plan.Actor,plan.Kind,plan.Expires,company,actor,kind);CheckScope(plan.BranchId,plan.AllBranches);var results=new List<ShipmentExcelResult>();var errors=new List<MasterInput>();foreach(var row in plan.Rows){var r=row.Status=="ERROR"?new(row.Input.Row,"ERROR",row.Message):await repository.SaveShipmentExcelRowAsync(plan,row,ct);results.Add(r);if(r.Status is "ERROR" or "UNKNOWN")errors.Add(row.Input with{Error=r.Message});}return new(results.ToArray(),errors.Count==0?null:protector.Protect(new ShipmentExcelErrors(company,actor,kind,DateTimeOffset.UtcNow.AddHours(1),errors.ToArray(),plan.BranchId,plan.AllBranches)));}
 public byte[] DownloadErrors(string kind,long company,long actor,string token){var e=protector.Unprotect<ShipmentExcelErrors>(token);Check(e.Company,e.Actor,e.Kind,e.Expires,company,actor,kind);CheckScope(e.BranchId,e.AllBranches);return workbook.Errors(Definition(kind),company,e.Rows);}
 void CheckScope(long? branch,bool all){if(branch!=scope.BranchId||all!=(scope.Scope?.AllBranches==true))throw new ArgumentException("نطاق فروع الحساب تغير بعد التحقق؛ أعد التحقق في النطاق الحالي.");}
 static void Check(long c,long a,string k,DateTimeOffset expires,long company,long actor,string kind){if(c!=company||a!=actor||k!=kind||expires<DateTimeOffset.UtcNow)throw new ArgumentException("التحقق انتهى أو يخص حسابًا أو شركة أو عملية أخرى؛ أعد التحقق.");}
}

