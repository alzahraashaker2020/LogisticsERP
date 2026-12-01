using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using LogisticsERP.Application.MasterData;
using LogisticsERP.Application.BranchAccess;
namespace LogisticsERP.Application.Shipments;
public sealed record ActionExcelDefinition(string Code,string Family,string Action,string Label,string[] Permissions,MasterField[] Fields,bool AllBranches=false);
public static class ActionExcelDefinitions {
 static MasterField F(string key,string label,bool required=true,int length=100,string type="text")=>new(key,label,length,required,type);
 static readonly MasterField Key=F("key","معرف العملية (لا تغيره)"),Tracking=F("tracking","رقم الشحنة",true,50),Record=F("record","معرف سجل الإجراء"),Notes=F("notes","تفاصيل الإجراء",false,1000),Amount=F("amount","المبلغ"),Reference=F("reference","مرجع العملية"),Method=F("method","طريقة الدفع",true,30,"choice"),Warehouse=F("warehouse","الفرع / المخزن",true,300,"choice"),Holder=F("holder","المندوب / الوكيل",true,300,"choice");
 static string ActionLabel(string action)=>action switch{"REQUEST"=>"طلب المرتجع","APPROVE"=>"اعتماد المرتجع","REJECT"=>"رفض الطلب","START"=>"بدء الرجوع للفرع","RECEIVE"=>"استلام المرتجع بالمخزن","COMPLETE"=>"تسليم المرتجع للتاجر","ASSIGN"=>"إسناد الالتقاط","PICKUP"=>"الاستلام من العميل","CANCEL"=>"إلغاء قبل الالتقاط","CANCEL_PICKUP"=>"إلغاء إسناد الالتقاط","REFUND"=>"رد قيمة البضاعة",_=>action};
 public static readonly ActionExcelDefinition[] All=Build();
 static ActionExcelDefinition[] Build(){var list=new List<ActionExcelDefinition>();
  void Add(string family,string action,string label,string[] permissions,MasterField[] fields,bool all=false)=>list.Add(new(family+"-"+action.ToLowerInvariant(),family,action,label,permissions,[Key,..fields],all));
  Add("delivery","CONFIRM","تأكيد استلام عهدة التوصيل",["OPS_SHIPMENTS_READ","OPS_ASSIGNMENTS_READ","OPS_ASSIGNMENTS_CONFIRM"],[Tracking,Record]);
  Add("delivery","DISPATCH","الخروج للتسليم",["OPS_SHIPMENTS_READ","OPS_ASSIGNMENTS_READ","OPS_DELIVERY_DISPATCH"],[Tracking]);
  Add("delivery","ATTEMPT","تسجيل محاولة توصيل",["OPS_SHIPMENTS_READ","OPS_DELIVERY_READ","OPS_DELIVERY_ATTEMPTS_CREATE"],[Tracking,F("result","نتيجة التوصيل",true,100,"choice"),F("receiver","اسم المستلم",false,200),Notes,F("scheduled","موعد إعادة التوصيل UTC",false,40)]);
  foreach(var family in new[]{"normal","post"})foreach(var action in family=="normal"?new[]{"REQUEST","APPROVE","REJECT","START","RECEIVE","COMPLETE"}:new[]{"REQUEST","APPROVE","REJECT","ASSIGN","PICKUP","RECEIVE","COMPLETE","CANCEL","CANCEL_PICKUP","REFUND"}){
   var permission=action is "APPROVE" or "REJECT"?"REVIEW":action;var prefix=family=="normal"?"OPS_RETURNS_":"OPS_POST_RETURNS_";
   var permissions=new List<string>{"OPS_SHIPMENTS_READ",prefix+"READ",action=="REFUND"?"FIN_CUSTOMER_REFUNDS_CREATE":prefix+permission};
   var fields=new List<MasterField>{Tracking};if(action!="REQUEST")fields.Add(Record);if(action=="REQUEST"){fields.Add(F("reason","سبب المرتجع",true,100,"choice"));fields.Add(Notes with{Required=true});}else if(action=="REFUND")fields.AddRange([Amount,Method,Reference]);else{fields.Add(Notes with{Required=action is "REJECT" or "CANCEL" or "CANCEL_PICKUP"});if(action=="RECEIVE"){fields.Add(Warehouse);permissions.AddRange(["CORE_BRANCHES_READ","CORE_WAREHOUSES_READ"]);}if(action=="ASSIGN"){fields.Add(Holder);permissions.AddRange(["PARTY_COURIERS_READ","PARTY_AGENTS_READ","CORE_BRANCHES_READ"]);}}
   Add(family,action,(family=="normal"?"مرتجع قبل التسليم: ":"مرتجع بعد التسليم: ")+ActionLabel(action),permissions.ToArray(),fields.ToArray());
  }
  Add("collections","GOODS","تحصيل قيمة البضاعة",["OPS_SHIPMENTS_READ","OPS_COLLECTIONS_READ","OPS_COLLECTIONS_CREATE"],[Tracking,F("attempt","معرف محاولة التسليم"),Amount,Reference with{Required=false}]);
  Add("collections","SHIPPING","تحصيل رسوم الشحن",["OPS_SHIPMENTS_READ","OPS_SHIPPING_FEES_READ","OPS_SHIPPING_FEES_COLLECT"],[Tracking,Amount,Reference with{Required=false}]);
  Add("handovers","CREATE","إنشاء مسودة تسليم عهدة",["OPS_SHIPMENTS_READ","OPS_COLLECTIONS_READ","OPS_SHIPPING_FEES_READ","OPS_CASH_HANDOVERS_READ","OPS_CASH_HANDOVERS_CREATE","CORE_BRANCHES_READ","PARTY_COURIERS_READ","PARTY_AGENTS_READ"],[F("branch","الفرع",true,300,"choice"),Holder,F("lines","بنود التحصيل (G أو F)",true,10000,"choice")]);
  Add("handovers","SUBMIT","تقديم العهدة",["OPS_CASH_HANDOVERS_READ","OPS_CASH_HANDOVERS_SUBMIT"],[Record]);
  Add("handovers","CONFIRM","تأكيد استلام العهدة",["OPS_CASH_HANDOVERS_READ","OPS_CASH_HANDOVERS_CONFIRM"],[Record,Amount]);
  Add("settlements","CREATE","إنشاء مسودة تسوية",["FIN_ACCOUNTS_READ","FIN_SETTLEMENTS_READ","FIN_SETTLEMENTS_CREATE","OPS_SHIPMENTS_READ"],[F("account","الحساب المالي",true,300,"choice"),F("from","من تاريخ YYYY-MM-DD"),F("to","إلى تاريخ YYYY-MM-DD"),F("shipments","أرقام الشحنات مفصولة بـ ;",false,10000)],true);
  foreach(var action in new[]{"APPROVE","CANCEL"})Add("settlements",action,action=="APPROVE"?"اعتماد التسوية":"إلغاء التسوية",["FIN_SETTLEMENTS_READ","FIN_SETTLEMENTS_"+action],[Record,F("notes","سبب / إثبات الإجراء",true,200)],true);
  Add("payments","CREATE","إنشاء مسودة دفع للتسوية",["FIN_ACCOUNTS_READ","FIN_SETTLEMENTS_READ","FIN_PAYMENTS_READ","FIN_PAYMENTS_CREATE"],[F("settlement","معرف التسوية"),Amount,Method,Reference],true);
  foreach(var action in new[]{"CONFIRM","CANCEL","REVERSE"})Add("payments",action,action=="CONFIRM"?"تأكيد الدفع":action=="CANCEL"?"إلغاء مسودة الدفع":"عكس الدفع",["FIN_PAYMENTS_READ","FIN_PAYMENTS_"+action],[Record,F("notes","سبب / إثبات الإجراء",true,200)],true);
  return list.ToArray();
 }
 public static ActionExcelDefinition Get(string code)=>All.SingleOrDefault(d=>d.Code==code)??throw new ArgumentException("إجراء Excel غير صالح.");
 public static MasterDefinition Workbook(ActionExcelDefinition d)=>new("action-excel-"+d.Code,d.Label,"","",d.Fields);
 public static string Fingerprint(MasterInput input)=>Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new{input.Id,input.Version,Values=input.Values.OrderBy(x=>x.Key).ToArray()})));
}
public sealed record ActionExcelOption(string Value,string Label,string Canonical,bool IsActive=true,string? Type=null);
public sealed record ActionExcelSnapshot(MasterRecord[] Records,Dictionary<string,ActionExcelOption[]> Options);
public sealed record ActionExcelRow(MasterInput Input,Dictionary<string,string> Payload,Guid Key,string Hash,long? TargetId,string? Version,string Status,string? Message,decimal? Amount=null,long? BranchId=null);
public sealed record ActionExcelPlan(long Company,long Actor,string Code,DateTimeOffset Expires,long? BranchId,bool AllBranches,ActionExcelRow[] Rows);
public sealed record ActionExcelPreview(string Token,ActionExcelRow[] Rows);
public sealed record ActionExcelResult(int Row,string Status,string? Message,long? Id=null,string? Reference=null,long? BranchId=null);
public sealed record ActionExcelOutcome(ActionExcelResult[] Rows,string? ErrorsToken);
public sealed record ActionExcelErrors(long Company,long Actor,string Code,DateTimeOffset Expires,long? BranchId,bool AllBranches,MasterInput[] Rows);
public interface IActionExcelRepository {
 Task<ActionExcelSnapshot> GetActionExcelTemplateAsync(ActionExcelDefinition d,long company,bool empty,ShipmentExcelFilter filter,CancellationToken ct);
 Task<ActionExcelRow> VerifyActionExcelRowAsync(ActionExcelDefinition d,long company,ActionExcelRow row,CancellationToken ct);
 Task<ActionExcelResult> SaveActionExcelRowAsync(ActionExcelPlan plan,ActionExcelRow row,CancellationToken ct);
}
public interface IActionExcelWorkbook {byte[] Template(ActionExcelDefinition d,long company,ActionExcelSnapshot snapshot);}
public sealed class ActionExcelService(IActionExcelRepository repository,IMasterWorkbook workbook,IActionExcelWorkbook template,IMasterTokenProtector protector,BranchAccessContext scope){
 public async Task<byte[]> TemplateAsync(string code,long company,bool empty,ShipmentExcelFilter filter,CancellationToken ct){var d=ActionExcelDefinitions.Get(code);return template.Template(d,company,await repository.GetActionExcelTemplateAsync(d,company,empty,filter,ct));}
 public async Task<ActionExcelPreview> VerifyAsync(string code,long company,long actor,byte[] bytes,CancellationToken ct){var d=ActionExcelDefinitions.Get(code);var inputs=workbook.Read(ActionExcelDefinitions.Workbook(d),company,bytes).Where(r=>r.Error!=null||r.Id!=null||r.Values.Any(v=>v.Key!="key"&&!string.IsNullOrWhiteSpace(v.Value))).ToArray();if(inputs.Length is <1 or >100)throw new ArgumentException("ارفع من 1 إلى 100 صف لكل إجراء.");var rows=new List<ActionExcelRow>();
  foreach(var input in inputs){var p=input.Values.ToDictionary(x=>x.Key,x=>x.Value.Trim());var row=new ActionExcelRow(input,p,Guid.Empty,ActionExcelDefinitions.Fingerprint(input),input.Id,input.Version,"ERROR",null);try{if(input.Error!=null)throw new ArgumentException(input.Error);foreach(var field in d.Fields){var value=p[field.Key];if(value.Length>field.MaxLength||field.Required&&value.Length==0)throw new ArgumentException("راجع حقل "+field.Label+" والطول المسموح.");}if(!Guid.TryParse(p["key"],out var key)||key==Guid.Empty)throw new ArgumentException("احتفظ بمعرف العملية من القالب؛ نزّل قالبًا جديدًا للعملية الجديدة.");row=row with{Key=key};
   if(p.TryGetValue("amount",out var money)){if(!decimal.TryParse(money,NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out var amount)||amount<=0||amount>9999999999999.99m||decimal.Round(amount,2)!=amount)throw new ArgumentException("المبلغ رقم موجب بمنزلتين عشريتين كحد أقصى وبدون فواصل آلاف.");p["amount"]=amount.ToString(CultureInfo.InvariantCulture);row=row with{Amount=amount};}
   if(p.ContainsKey("scheduled")&&p["scheduled"].Length>0){if(!System.Text.RegularExpressions.Regex.IsMatch(p["scheduled"],@"(?:Z|[+-]\d{2}:\d{2})$",System.Text.RegularExpressions.RegexOptions.IgnoreCase)||!DateTimeOffset.TryParse(p["scheduled"],CultureInfo.InvariantCulture,DateTimeStyles.None,out var time)||time<=DateTimeOffset.UtcNow)throw new ArgumentException("موعد إعادة التوصيل يجب أن يكون مستقبليًا وبفارق توقيت صريح أو Z.");p["scheduled"]=time.ToUniversalTime().ToString("O");}
   if(p.ContainsKey("from")){if(!DateOnly.TryParseExact(p["from"],"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out var from)||!DateOnly.TryParseExact(p["to"],"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out var to)||to<from||to.Year>=9999)throw new ArgumentException("فترة التسوية يجب أن تكون YYYY-MM-DD والنهاية بعد البداية أو مساوية لها.");}
   row=await repository.VerifyActionExcelRowAsync(d,company,row,ct);
  }catch(ArgumentException e){row=row with{Status="ERROR",Message=e.Message};}rows.Add(row);}
  var duplicates=rows.Where(r=>r.Key!=Guid.Empty).GroupBy(r=>r.Key).Where(g=>g.Count()>1).SelectMany(g=>g.Select(r=>r.Input.Row)).ToHashSet();foreach(var g in rows.Where(r=>r.TargetId.HasValue&&r.Status!="ERROR").GroupBy(r=>r.TargetId).Where(g=>g.Count()>1))foreach(var row in g)duplicates.Add(row.Input.Row);
  var plan=new ActionExcelPlan(company,actor,code,DateTimeOffset.UtcNow.AddMinutes(15),scope.BranchId,scope.Scope?.AllBranches==true,rows.Select(r=>duplicates.Contains(r.Input.Row)?r with{Status="ERROR",Message="معرف العملية أو السجل مكرر داخل الملف؛ احتفظ بصف واحد."}:r).ToArray());return new(protector.Protect(plan),plan.Rows);
 }
 public async Task<ActionExcelOutcome> SaveAsync(string code,long company,long actor,string token,CancellationToken ct){var plan=protector.Unprotect<ActionExcelPlan>(token);Check(plan.Company,plan.Actor,plan.Code,plan.Expires,plan.BranchId,plan.AllBranches,company,actor,code);var results=new List<ActionExcelResult>();var errors=new List<MasterInput>();foreach(var row in plan.Rows){var result=row.Status=="ERROR"?new(row.Input.Row,"ERROR",row.Message):await repository.SaveActionExcelRowAsync(plan,row,ct);results.Add(result);if(result.Status is "ERROR" or "UNKNOWN")errors.Add(row.Input with{Error=result.Message});}return new(results.ToArray(),errors.Count==0?null:protector.Protect(new ActionExcelErrors(company,actor,code,DateTimeOffset.UtcNow.AddHours(1),plan.BranchId,plan.AllBranches,errors.ToArray())));}
 public byte[] Errors(string code,long company,long actor,string token){var e=protector.Unprotect<ActionExcelErrors>(token);Check(e.Company,e.Actor,e.Code,e.Expires,e.BranchId,e.AllBranches,company,actor,code);return workbook.Errors(ActionExcelDefinitions.Workbook(ActionExcelDefinitions.Get(code)),company,e.Rows);}
 void Check(long c,long a,string code,DateTimeOffset expires,long? branch,bool all,long company,long actor,string expected){if(c!=company||a!=actor||code!=expected||expires<DateTimeOffset.UtcNow||branch!=scope.BranchId||all!=(scope.Scope?.AllBranches==true))throw new ArgumentException("المعاينة انتهت أو تخص إجراء/حساب/شركة/نطاق فروع آخر؛ أعد التحقق.");}
}

