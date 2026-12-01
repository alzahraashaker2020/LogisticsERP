using System.Security.Claims;
using LogisticsERP.Application.Finance;
namespace LogisticsERP.Api.Endpoints;
public static class FinanceEndpoints {
 public static readonly string[] Permissions=["FIN_ACCOUNTS_READ","FIN_SETTLEMENTS_READ","FIN_SETTLEMENTS_CREATE","FIN_SETTLEMENTS_APPROVE","FIN_SETTLEMENTS_CANCEL","FIN_PAYMENTS_READ","FIN_PAYMENTS_CREATE","FIN_PAYMENTS_CONFIRM","FIN_PAYMENTS_CANCEL","FIN_PAYMENTS_REVERSE"];
 static long Company(ClaimsPrincipal p)=>long.Parse(p.FindFirstValue("company_id")!);
 static long Actor(ClaimsPrincipal p)=>long.Parse(p.FindFirstValue("sub")!);
 static IResult Reply(FinanceResult r,HttpContext c,string kind){if(r.Value is null)return Results.Problem(statusCode:r.Status,title:r.Error);if(r.Tag is not null)c.Response.Headers.ETag=r.Tag;if(r.Replayed)c.Response.Headers["Idempotency-Replayed"]="true";return r.Status==201?Results.Created($"/api/v1/finance/{kind}",r.Value):Results.Ok(r.Value);}
 public static void MapFinance(this WebApplication app){var g=app.MapGroup("/api/v1/finance").WithTags("Finance").RequireAuthorization();
 foreach(var kind in new[]{"accounts","settlements","payments"}){var resource=kind;var permission="FIN_"+kind.ToUpperInvariant()+"_READ";
 g.MapGet("/"+resource,async(ClaimsPrincipal u,IFinanceService service,HttpContext c,CancellationToken ct,int page=1,int pageSize=25)=>Reply(await service.GetFinanceAsync(Company(u),resource,null,page,pageSize,ct),c,resource)).RequireAuthorization(permission);
 g.MapGet("/"+resource+"/{id:long}",async(long id,ClaimsPrincipal u,IFinanceService service,HttpContext c,CancellationToken ct)=>Reply(await service.GetFinanceAsync(Company(u),resource,id,1,25,ct),c,resource)).RequireAuthorization(permission);}
 g.MapPost("/settlements",async(SettlementRequest req,ClaimsPrincipal u,IFinanceService service,HttpContext c,CancellationToken ct)=>Reply(await service.CreateFinanceAsync(Company(u),Actor(u),req,null,ct),c,"settlements")).RequireAuthorization("FIN_SETTLEMENTS_CREATE");
 g.MapPost("/payments",async(PaymentRequest req,ClaimsPrincipal u,IFinanceService service,HttpContext c,CancellationToken ct)=>Reply(await service.CreateFinanceAsync(Company(u),Actor(u),null,req,ct),c,"payments")).RequireAuthorization("FIN_PAYMENTS_CREATE");
 foreach(var(kind,action)in new[]{("settlements","approve"),("settlements","cancel"),("payments","confirm"),("payments","cancel"),("payments","reverse")}){var resource=kind;var operation=action;g.MapPatch("/"+resource+"/{id:long}/"+operation,async(long id,FinanceAction req,ClaimsPrincipal u,IFinanceService service,HttpContext c,CancellationToken ct)=>Reply(await service.TransitionFinanceAsync(Company(u),Actor(u),resource,id,operation,req.Reason,c.Request.Headers.IfMatch.ToString(),ct),c,resource)).RequireAuthorization("FIN_"+resource.ToUpperInvariant()+"_"+operation.ToUpperInvariant());}
 }
}

