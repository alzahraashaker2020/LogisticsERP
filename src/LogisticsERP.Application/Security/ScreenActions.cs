namespace LogisticsERP.Application.Security;

public sealed class AdministrationActorContext { public long? PlatformAdminId {get;set;} }
public sealed record ScreenAction(string Code,string Screen,string Action,string? Legacy=null);
public static class ScreenActions {
 public static readonly Dictionary<string,string[]> Managed=new(){
  ["AUTH_USERS"]=["CREATE","UPDATE","ACTIVATE","RESET_PASSWORD"],
  ["AUTH_ROLES"]=["CREATE","UPDATE","ACTIVATE","PERMISSIONS"],
  ["CORE_BRANCHES"]=["CREATE","UPDATE","ACTIVATE","IMPORT","EXPORT"],
  ["CORE_WAREHOUSES"]=["CREATE","UPDATE","ACTIVATE","IMPORT","EXPORT"],
  ["PARTY_MERCHANTS"]=["CREATE","UPDATE","ACTIVATE","BRANCHES","IMPORT","EXPORT"],
  ["PARTY_COURIERS"]=["CREATE","UPDATE","ACTIVATE","COVERAGE","IMPORT","EXPORT"],
  ["PARTY_AGENTS"]=["CREATE","UPDATE","ACTIVATE","BRANCHES","COVERAGE","IMPORT","EXPORT"],
  ["PRICE_MERCHANTS"]=["CREATE","CLOSE","IMPORT","EXPORT"],
  ["PRICE_COURIERS"]=["CREATE","CLOSE","IMPORT","EXPORT"],
  ["PRICE_AGENTS"]=["CREATE","CLOSE","IMPORT","EXPORT"]
 };
 public static readonly Dictionary<string,string> Workbooks=new(){["creation"]="OPS_SHIPMENTS",["receiving"]="OPS_RECEIVING",["sorting"]="OPS_SORTING",["assignment"]="OPS_ASSIGNMENTS",["delivery"]="OPS_DELIVERY",["normal"]="OPS_RETURNS",["post"]="OPS_POST_RETURNS",["collections"]="OPS_COLLECTIONS",["shipping"]="OPS_SHIPPING_FEES",["handovers"]="OPS_CASH_HANDOVERS",["settlements"]="FIN_SETTLEMENTS",["payments"]="FIN_PAYMENTS"};
 public static readonly string[] ReportKinds=["summary","shipments","custody","delivery-attempts","returns","waiting","collections","shipping-fees","cash-handovers","settlements","payments","refunds","shipping-charges","cash","statement","reconciliation"];
 public static string Report(string kind,string action)=>"REPORT_"+kind.Replace('-','_').ToUpperInvariant()+"_"+action;
 public static bool IsLegacy(string code)=>code.EndsWith("_MANAGE")&&Managed.ContainsKey(code[..^7]);
 public static string Master(string kind)=>kind switch{"branches"=>"CORE_BRANCHES","warehouses"=>"CORE_WAREHOUSES",_=>"PARTY_"+kind.ToUpperInvariant()};
 public static string ReportPrimary(string kind)=>kind is "cash" or "statement" or "settlements" or "payments" or "refunds"?"FIN_REPORTS_READ":kind=="reconciliation"?"FIN_RECONCILIATION_READ":"OPS_REPORTS_READ";
 public static string WorkbookPrefix(string family,string action)=>family=="collections"&&action=="SHIPPING"?"OPS_SHIPPING_FEES":Workbooks[family];
 public static string[] Expand(IEnumerable<string> codes)=>codes.SelectMany(c=>IsLegacy(c)?new[]{c}.Concat(Managed[c[..^7]].Select(a=>c[..^7]+"_"+a)):c is "OPS_REPORTS_READ" or "FIN_REPORTS_READ" or "FIN_RECONCILIATION_READ"?new[]{c}.Concat(ReportKinds.Where(k=>ReportPrimary(k)==c).SelectMany(k=>new[]{"READ","EXPORT","PRINT"}.Select(a=>Report(k,a)))):new[]{c}).Distinct().ToArray();
 public static ScreenAction[] Added=>Managed.SelectMany(g=>g.Value.Select(a=>new ScreenAction(g.Key+"_"+a,g.Key,a,g.Key+"_MANAGE")))
  .Concat(Workbooks.Values.Distinct().SelectMany(s=>new[]{"IMPORT","EXPORT"}.Select(a=>new ScreenAction(s+"_"+a,s,a))))
  .Concat(ReportKinds.SelectMany(k=>new[]{"READ","EXPORT","PRINT"}.Select(a=>new ScreenAction(Report(k,a),"REPORT_"+k.Replace('-','_').ToUpperInvariant(),a))))
  .Append(new("CORE_GEOGRAPHY_EXPORT","CORE_GEOGRAPHY","EXPORT")).DistinctBy(x=>x.Code).ToArray();
 // Resolve a legacy broad requirement to the exact action on this HTTP route.
 // The original MANAGE grant is never an alternative to a missing action grant.
 public static string[]? Resolve(string legacy,string path,string method,bool emptyTemplate=false){
  if(!IsLegacy(legacy))return null;var prefix=legacy[..^7];path=path.TrimEnd('/').ToLowerInvariant();
  if(path.Contains("/master-data/")||path.Contains("/excel/")){
   if(path.EndsWith("/template"))return[prefix+(emptyTemplate?"_IMPORT":"_EXPORT")];
   if(path.EndsWith("/save"))return Managed[prefix].Where(a=>a is "CREATE" or "UPDATE" or "ACTIVATE" or "BRANCHES" or "COVERAGE").Select(a=>prefix+"_"+a).ToArray();
   return[prefix+"_IMPORT"];
  }
  if(path.EndsWith("/reset-password"))return[prefix+"_RESET_PASSWORD"];
  if(path.EndsWith("/permissions"))return[prefix+"_PERMISSIONS"];
  if(path.EndsWith("/settings"))return prefix=="AUTH_USERS"?[prefix+"_UPDATE",prefix+"_ACTIVATE"]:[prefix+"_UPDATE",prefix+"_ACTIVATE",prefix+"_PERMISSIONS"];
  if(path.EndsWith("/active"))return[prefix+"_ACTIVATE"];
  if(path.EndsWith("/close"))return[prefix+"_CLOSE"];
  if(method=="PUT"&&path.EndsWith("/branches"))return[prefix+"_BRANCHES"];
  if(method=="PUT"&&path.EndsWith("/coverage"))return[prefix+"_COVERAGE"];
  return[prefix+(method=="POST"?"_CREATE":"_UPDATE")];
 }
 public static string? ReportKind(string path){
  path=path.TrimEnd('/').ToLowerInvariant();var parts=path.Trim('/').Split('/');
  if(parts.Length>=5&&parts[2]=="reports"&&parts[3] is "operations" or "details")return ReportKinds.Contains(parts[4])?parts[4]:null;
  if(path.Contains("/finance/report-exports/"))return ReportKinds.Contains(parts.Last())?parts.Last():null;
  if(path=="/api/v1/finance/cash-summary")return "cash";
  if(path=="/api/v1/finance/reconciliation")return "reconciliation";
  if(path.StartsWith("/api/v1/finance/accounts/")&&path.EndsWith("/statement"))return "statement";
  return null;
 }
 public static string[] Additional(string path,string method,bool emptyTemplate){
  path=path.TrimEnd('/').ToLowerInvariant();var report=ReportKind(path);if(report is not null)return path.EndsWith("/export")||path.Contains("/report-exports/")?[Report(report,"READ"),Report(report,"EXPORT")]:[Report(report,"READ")];
  if(path is "/api/v1/core/governorates/export" or "/api/v1/core/areas/export")return["CORE_GEOGRAPHY_EXPORT"];
  if(path.StartsWith("/api/v1/shipment-excel/")){var key=path.Split('/')[4];if(Workbooks.TryGetValue(key,out var prefix))return[prefix+(method=="GET"&&!emptyTemplate&&key!="creation"?"_EXPORT":"_IMPORT")];}
  if(path.StartsWith("/api/v1/workbook-actions/")){var code=path.Split('/')[4];var family=Workbooks.Keys.Where(k=>code.StartsWith(k+"-")).FirstOrDefault();if(family is not null)return[WorkbookPrefix(family,code.EndsWith("-shipping")?"SHIPPING":"")+(method=="GET"&&!emptyTemplate?"_EXPORT":"_IMPORT")];}
  return [];
 }
}
