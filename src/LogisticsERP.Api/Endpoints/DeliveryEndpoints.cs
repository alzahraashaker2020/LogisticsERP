using System.Security.Claims;
using LogisticsERP.Application.Delivery;
namespace LogisticsERP.Api.Endpoints;
public static class DeliveryEndpoints {
 public static readonly string[] Permissions=["OPS_DELIVERY_READ","OPS_DELIVERY_DISPATCH","OPS_DELIVERY_ATTEMPTS_CREATE"];
 static long Company(ClaimsPrincipal p)=>long.Parse(p.FindFirstValue("company_id")!);
 static long Actor(ClaimsPrincipal p)=>long.Parse(p.FindFirstValue("sub")!);
 static IResult Reply(DeliveryResult r,HttpContext c,long shipment){if(r.Value is null)return Results.Problem(statusCode:r.Status,title:r.Error);if(r.Tag is not null)c.Response.Headers.ETag=r.Tag;return r.Status==201?Results.Created($"/api/v1/shipments/{shipment}/delivery-attempts",r.Value):Results.Ok(r.Value);}
 public static void MapDelivery(this WebApplication app){var g=app.MapGroup("/api/v1/shipments").WithTags("Delivery").RequireAuthorization();
 g.MapGet("/{id:long}/delivery-attempts",async(long id,ClaimsPrincipal u,IDeliveryService service,HttpContext c,CancellationToken ct)=>Reply(await service.HistoryDeliveryAsync(Company(u),id,ct),c,id)).RequireAuthorization("OPS_DELIVERY_READ");
 g.MapPatch("/{id:long}/out-for-delivery",async(long id,ClaimsPrincipal u,IDeliveryService service,HttpContext c,CancellationToken ct)=>Reply(await service.MutateDeliveryAsync(Company(u),Actor(u),id,null,c.Request.Headers.IfMatch.ToString(),ct),c,id)).RequireAuthorization("OPS_DELIVERY_DISPATCH");
 g.MapPost("/{id:long}/delivery-attempts",async(long id,DeliveryAttemptRequest req,ClaimsPrincipal u,IDeliveryService service,HttpContext c,CancellationToken ct)=>Reply(await service.MutateDeliveryAsync(Company(u),Actor(u),id,req,c.Request.Headers.IfMatch.ToString(),ct),c,id)).RequireAuthorization("OPS_DELIVERY_ATTEMPTS_CREATE");
 }
}

