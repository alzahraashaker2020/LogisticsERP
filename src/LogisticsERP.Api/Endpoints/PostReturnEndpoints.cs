using System.Security.Claims;
using LogisticsERP.Application.PostDeliveryReturns;
namespace LogisticsERP.Api.Endpoints;
public static class PostReturnEndpoints {
 public static readonly string[] Permissions=["OPS_POST_RETURNS_READ","OPS_POST_RETURNS_REQUEST","OPS_POST_RETURNS_REVIEW","OPS_POST_RETURNS_ASSIGN","OPS_POST_RETURNS_PICKUP","OPS_POST_RETURNS_RECEIVE","OPS_POST_RETURNS_COMPLETE","FIN_CUSTOMER_REFUNDS_CREATE","OPS_POST_RETURNS_CANCEL","OPS_POST_RETURNS_CANCEL_PICKUP"];
 static long Company(ClaimsPrincipal u)=>long.Parse(u.FindFirstValue("company_id")!);
 static long Actor(ClaimsPrincipal u)=>long.Parse(u.FindFirstValue("sub")!);
 static IResult Reply(PostReturnResult r,HttpContext c,long shipment){if(r.Value is null)return Results.Problem(statusCode:r.Status,title:r.Error);if(r.Tag is not null)c.Response.Headers.ETag=r.Tag;if(r.Replayed)c.Response.Headers["Idempotency-Replayed"]="true";return r.Status==201?Results.Created($"/api/v1/shipments/{shipment}/post-delivery-returns",r.Value):Results.Ok(r.Value);}
 public static void MapPostReturns(this WebApplication app){var g=app.MapGroup("/api/v1/shipments/{id:long}/post-delivery-returns").WithTags("Post delivery returns").RequireAuthorization();
 g.MapGet("",async(long id,ClaimsPrincipal u,IPostReturnService service,HttpContext c,CancellationToken ct)=>Reply(await service.GetPostReturnAsync(Company(u),id,null,ct),c,id)).RequireAuthorization("OPS_POST_RETURNS_READ");
 g.MapGet("/{returnId:long}",async(long id,long returnId,ClaimsPrincipal u,IPostReturnService service,HttpContext c,CancellationToken ct)=>Reply(await service.GetPostReturnAsync(Company(u),id,returnId,ct),c,id)).RequireAuthorization("OPS_POST_RETURNS_READ");
 g.MapPost("",async(long id,PostReturnRequest req,ClaimsPrincipal u,IPostReturnService service,HttpContext c,CancellationToken ct)=>Reply(await service.MutatePostReturnAsync(Company(u),Actor(u),id,null,"REQUEST",req,null,null,c.Request.Headers.IfMatch.ToString(),ct),c,id)).RequireAuthorization("OPS_POST_RETURNS_REQUEST");
 foreach(var(action,permission)in new[]{("APPROVE","OPS_POST_RETURNS_REVIEW"),("REJECT","OPS_POST_RETURNS_REVIEW"),("ASSIGN","OPS_POST_RETURNS_ASSIGN"),("PICKUP","OPS_POST_RETURNS_PICKUP"),("RECEIVE","OPS_POST_RETURNS_RECEIVE"),("COMPLETE","OPS_POST_RETURNS_COMPLETE"),("CANCEL","OPS_POST_RETURNS_CANCEL"),("CANCEL_PICKUP","OPS_POST_RETURNS_CANCEL_PICKUP")}){var operation=action;g.MapPatch("/{returnId:long}/"+action.ToLowerInvariant(),async(long id,long returnId,PostReturnAction req,ClaimsPrincipal u,IPostReturnService service,HttpContext c,CancellationToken ct)=>Reply(await service.MutatePostReturnAsync(Company(u),Actor(u),id,returnId,operation,null,req,null,c.Request.Headers.IfMatch.ToString(),ct),c,id)).RequireAuthorization(permission);}
 g.MapPatch("/{returnId:long}/refund",async(long id,long returnId,CustomerRefundRequest req,ClaimsPrincipal u,IPostReturnService service,HttpContext c,CancellationToken ct)=>Reply(await service.MutatePostReturnAsync(Company(u),Actor(u),id,returnId,"REFUND",null,null,req,c.Request.Headers.IfMatch.ToString(),ct),c,id)).RequireAuthorization("FIN_CUSTOMER_REFUNDS_CREATE");
 }
}


