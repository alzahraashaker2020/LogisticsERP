using System.Security.Claims;
using LogisticsERP.Application.Reporting;
namespace LogisticsERP.Api.Endpoints;
public static class DetailedReportingEndpoints {
 public static void MapDetailedReports(this WebApplication app) {
  foreach(var report in new[]{"cash","statement","reconciliation"}){var kind=report;
   app.MapGet("/api/v1/finance/report-exports/"+kind,async(long? accountId,DateOnly? from,DateOnly? to,ClaimsPrincipal user,FinancialReportExportService service,HttpContext context,CancellationToken ct)=>{
    var result=await service.ExportAsync(long.Parse(user.FindFirstValue("company_id")!),kind,accountId,from,to,ct);
    if(result.File is null)return Results.Problem(statusCode:result.Status,title:result.Error);
    context.Response.Headers.CacheControl="no-store";context.Response.Headers["X-Content-Type-Options"]="nosniff";
    return Results.File(result.File,"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet","finance-"+kind+".xlsx");
   }).RequireAuthorization(kind=="reconciliation"?"FIN_RECONCILIATION_READ":"FIN_REPORTS_READ");
  }
  foreach(var (report,definition) in DetailedReportsService.Definitions){var kind=report;
   var group=app.MapGroup("/api/v1/reports/details/"+kind).WithTags("Detailed reports").RequireAuthorization(definition.Permission);
   if(kind is "settlements" or "payments" or "refunds")group.RequireAuthorization("FIN_REPORTS_READ");
   else group.RequireAuthorization("OPS_REPORTS_READ");
   group.MapGet("",async([AsParameters] DetailedReportQuery query,ClaimsPrincipal user,DetailedReportsService service,HttpContext context,CancellationToken ct)=>{
    context.Response.Headers.CacheControl="no-store";var company=long.Parse(user.FindFirstValue("company_id")!);
    var result=await service.GetDetailedReportAsync(company,kind,query,ct);
    return result.Value is null?Results.Problem(statusCode:result.Status,title:result.Error):Results.Ok(result.Value);
   });
   group.MapGet("/export",async([AsParameters] DetailedReportQuery query,ClaimsPrincipal user,DetailedReportsService service,HttpContext context,CancellationToken ct)=>{
    var company=long.Parse(user.FindFirstValue("company_id")!);var result=await service.GetDetailedReportAsync(company,kind,query,ct,true);
    if(result.Value is null)return Results.Problem(statusCode:result.Status,title:result.Error);
    context.Response.Headers.CacheControl="no-store";context.Response.Headers["X-Content-Type-Options"]="nosniff";
    return Results.File(service.CreateWorkbook(kind,result.Value,query,company,ct),"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet","report-"+kind+".xlsx");
   });
  }
 }
}
