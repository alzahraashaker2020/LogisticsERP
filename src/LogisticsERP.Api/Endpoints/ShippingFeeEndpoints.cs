using System.Security.Claims;
using LogisticsERP.Application.ShippingFees;
namespace LogisticsERP.Api.Endpoints;
public static class ShippingFeeEndpoints {
 public static readonly string[] Permissions=["OPS_SHIPPING_FEES_READ","OPS_SHIPPING_FEES_COLLECT"];
 static long Company(ClaimsPrincipal p)=>long.Parse(p.FindFirstValue("company_id")!);
 static long Actor(ClaimsPrincipal p)=>long.Parse(p.FindFirstValue("sub")!);
 static IResult Reply(ShippingResult r,HttpContext c,long shipment){if(r.Value is null)return Results.Problem(statusCode:r.Status,title:r.Error);if(r.Tag is not null)c.Response.Headers.ETag=r.Tag;if(r.Replayed)c.Response.Headers["Idempotency-Replayed"]="true";return r.Status==201?Results.Created($"/api/v1/shipments/{shipment}/shipping-fees",r.Value):Results.Ok(r.Value);}
 public static void MapShippingFees(this WebApplication app){var g=app.MapGroup("/api/v1/shipments").WithTags("Shipping fees").RequireAuthorization();
 g.MapGet("/{id:long}/shipping-fees",async(long id,ClaimsPrincipal u,IShippingFeeService service,HttpContext c,CancellationToken ct)=>Reply(await service.GetShippingFeeAsync(Company(u),id,ct),c,id)).RequireAuthorization("OPS_SHIPPING_FEES_READ");
 g.MapPost("/{id:long}/shipping-fees",async(long id,ShippingFeeRequest req,ClaimsPrincipal u,IShippingFeeService service,HttpContext c,CancellationToken ct)=>Reply(await service.CollectShippingFeeAsync(Company(u),Actor(u),id,req,c.Request.Headers.IfMatch.ToString(),ct),c,id)).RequireAuthorization("OPS_SHIPPING_FEES_COLLECT");
 }
}

