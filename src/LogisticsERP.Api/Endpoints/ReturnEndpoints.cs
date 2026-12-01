using System.Security.Claims;
using LogisticsERP.Application.Returns;
namespace LogisticsERP.Api.Endpoints;
public static class ReturnEndpoints {
 public static readonly string[] Permissions=["OPS_RETURNS_READ","OPS_RETURNS_REQUEST","OPS_RETURNS_REVIEW","OPS_RETURNS_START","OPS_RETURNS_RECEIVE","OPS_RETURNS_COMPLETE"];
 static long Company(ClaimsPrincipal p)=>long.Parse(p.FindFirstValue("company_id")!);
 static long Actor(ClaimsPrincipal p)=>long.Parse(p.FindFirstValue("sub")!);
 static IResult Reply(ReturnResult r,HttpContext c,long shipment){if(r.Value is null)return Results.Problem(statusCode:r.Status,title:r.Error);if(r.Tag is not null)c.Response.Headers.ETag=r.Tag;return r.Status==201?Results.Created($"/api/v1/shipments/{shipment}/returns",r.Value):Results.Ok(r.Value);}
 public static void MapReturns(this WebApplication app){var g=app.MapGroup("/api/v1/shipments").WithTags("Returns").RequireAuthorization();
 g.MapGet("/{id:long}/returns",async(long id,ClaimsPrincipal u,IReturnService service,HttpContext c,CancellationToken ct)=>Reply(await service.HistoryReturnAsync(Company(u),id,ct),c,id)).RequireAuthorization("OPS_RETURNS_READ");
 g.MapPost("/{id:long}/returns",async(long id,ReturnRequest req,ClaimsPrincipal u,IReturnService service,HttpContext c,CancellationToken ct)=>Reply(await service.MutateReturnAsync(Company(u),Actor(u),id,null,"REQUEST",req,null,c.Request.Headers.IfMatch.ToString(),ct),c,id)).RequireAuthorization("OPS_RETURNS_REQUEST");
 foreach(var (action,permission) in new[]{("APPROVE","OPS_RETURNS_REVIEW"),("REJECT","OPS_RETURNS_REVIEW"),("START","OPS_RETURNS_START"),("RECEIVE","OPS_RETURNS_RECEIVE"),("COMPLETE","OPS_RETURNS_COMPLETE")}){var operation=action;g.MapPatch("/{id:long}/returns/{returnId:long}/"+operation.ToLowerInvariant(),async(long id,long returnId,ReturnActionRequest req,ClaimsPrincipal u,IReturnService service,HttpContext c,CancellationToken ct)=>Reply(await service.MutateReturnAsync(Company(u),Actor(u),id,returnId,operation,null,req,c.Request.Headers.IfMatch.ToString(),ct),c,id)).RequireAuthorization(permission);}
 }
}

