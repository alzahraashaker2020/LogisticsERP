using System.Security.Claims;
using LogisticsERP.Application.Reporting;
namespace LogisticsERP.Api.Endpoints;
public static class ReportingEndpoints {
 public static readonly string[] Permissions=["FIN_REPORTS_READ","FIN_RECONCILIATION_READ"];
 static long Company(ClaimsPrincipal p)=>long.Parse(p.FindFirstValue("company_id")!);
 public static void MapReporting(this WebApplication app){var g=app.MapGroup("/api/v1/finance").WithTags("Financial reporting").RequireAuthorization();
 g.MapGet("/reconciliation",async(ClaimsPrincipal u,IReportingService service,CancellationToken ct,int page=1,int pageSize=25)=>{var r=await service.GetReportingAsync(Company(u),"reconciliation",null,null,null,page,pageSize,ct);return r.Value is null?Results.Problem(statusCode:r.Status,title:r.Error):Results.Ok(r.Value);}).RequireAuthorization("FIN_RECONCILIATION_READ");
 g.MapGet("/cash-summary",async(ClaimsPrincipal u,IReportingService service,CancellationToken ct,DateOnly? from=null,DateOnly? to=null)=>{var r=await service.GetReportingAsync(Company(u),"cash",null,from,to,1,25,ct);return r.Value is null?Results.Problem(statusCode:r.Status,title:r.Error):Results.Ok(r.Value);}).RequireAuthorization("FIN_REPORTS_READ");
 g.MapGet("/accounts/{id:long}/statement",async(long id,ClaimsPrincipal u,IReportingService service,CancellationToken ct,DateOnly? from=null,DateOnly? to=null,int page=1,int pageSize=25)=>{var r=await service.GetReportingAsync(Company(u),"statement",id,from,to,page,pageSize,ct);return r.Value is null?Results.Problem(statusCode:r.Status,title:r.Error):Results.Ok(r.Value);}).RequireAuthorization("FIN_REPORTS_READ");
 }
}

