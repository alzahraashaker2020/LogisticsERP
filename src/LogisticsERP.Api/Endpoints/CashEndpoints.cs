using System.Security.Claims;
using LogisticsERP.Application.Collections;
namespace LogisticsERP.Api.Endpoints;
public static class CashEndpoints {
 public static readonly string[] Permissions=["OPS_COLLECTIONS_READ","OPS_COLLECTIONS_CREATE","OPS_CASH_HANDOVERS_READ","OPS_CASH_HANDOVERS_CREATE","OPS_CASH_HANDOVERS_SUBMIT","OPS_CASH_HANDOVERS_CONFIRM"];
 static long Company(ClaimsPrincipal p)=>long.Parse(p.FindFirstValue("company_id")!);
 static long Actor(ClaimsPrincipal p)=>long.Parse(p.FindFirstValue("sub")!);
 static IResult Reply(CashResult r,HttpContext c,string location){if(r.Value is null)return Results.Problem(statusCode:r.Status,title:r.Error);if(r.Tag is not null)c.Response.Headers.ETag=r.Tag;if(r.Replayed)c.Response.Headers["Idempotency-Replayed"]="true";return r.Status==201?Results.Created(location,r.Value):Results.Ok(r.Value);}
 public static void MapCash(this WebApplication app){var s=app.MapGroup("/api/v1/shipments").WithTags("Collections").RequireAuthorization();
 s.MapGet("/{id:long}/collections",async(long id,ClaimsPrincipal u,ICashService service,HttpContext c,CancellationToken ct)=>Reply(await service.GetShipmentCollectionsAsync(Company(u),id,ct),c,$"/api/v1/shipments/{id}/collections")).RequireAuthorization("OPS_COLLECTIONS_READ");
 s.MapPost("/{id:long}/collections",async(long id,CollectionRequest req,ClaimsPrincipal u,ICashService service,HttpContext c,CancellationToken ct)=>Reply(await service.CollectCashAsync(Company(u),Actor(u),id,req,c.Request.Headers.IfMatch.ToString(),ct),c,$"/api/v1/shipments/{id}/collections")).RequireAuthorization("OPS_COLLECTIONS_CREATE");
 var g=app.MapGroup("/api/v1/cash-handovers").WithTags("Cash handovers").RequireAuthorization();
 g.MapGet("/",async(ClaimsPrincipal u,ICashService service,HttpContext c,CancellationToken ct,long? branchId=null,string? holderType=null,long? holderId=null,string? status=null,int page=1,int pageSize=25)=>Reply(await service.GetAllCashHandoversAsync(Company(u),branchId,holderType,holderId,status,page,pageSize,ct),c,"/api/v1/cash-handovers")).RequireAuthorization("OPS_CASH_HANDOVERS_READ");
 g.MapGet("/{id:long}",async(long id,ClaimsPrincipal u,ICashService service,HttpContext c,CancellationToken ct)=>Reply(await service.GetCashHandoverAsync(Company(u),id,ct),c,$"/api/v1/cash-handovers/{id}")).RequireAuthorization("OPS_CASH_HANDOVERS_READ");
 g.MapPost("/",async(CashHandoverRequest req,ClaimsPrincipal u,ICashService service,HttpContext c,CancellationToken ct)=>{var r=await service.CreateCashHandoverAsync(Company(u),Actor(u),req,ct);return Reply(r,c,r.Value is HandoverDetails d?$"/api/v1/cash-handovers/{d.Handover.Id}":"/api/v1/cash-handovers");}).RequireAuthorization("OPS_CASH_HANDOVERS_CREATE");
 g.MapPatch("/{id:long}/submit",async(long id,ClaimsPrincipal u,ICashService service,HttpContext c,CancellationToken ct)=>Reply(await service.UpdateCashHandoverStatusAsync(Company(u),Actor(u),id,"SUBMIT",null,c.Request.Headers.IfMatch.ToString(),ct),c,$"/api/v1/cash-handovers/{id}")).RequireAuthorization("OPS_CASH_HANDOVERS_SUBMIT");
 g.MapPatch("/{id:long}/confirm",async(long id,HandoverConfirmRequest req,ClaimsPrincipal u,ICashService service,HttpContext c,CancellationToken ct)=>Reply(await service.UpdateCashHandoverStatusAsync(Company(u),Actor(u),id,"CONFIRM",req.Amount,c.Request.Headers.IfMatch.ToString(),ct),c,$"/api/v1/cash-handovers/{id}")).RequireAuthorization("OPS_CASH_HANDOVERS_CONFIRM");
 }
}

