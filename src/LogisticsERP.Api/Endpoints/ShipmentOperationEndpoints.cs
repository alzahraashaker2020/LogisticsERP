using System.Security.Claims;
using LogisticsERP.Application.ShipmentOperations;
namespace LogisticsERP.Api.Endpoints;
public static class ShipmentOperationEndpoints {
 public static readonly string[] Permissions=["OPS_SHIPMENTS_CANCEL","OPS_SHIPMENTS_CONTACT_EDIT"];
 static long Company(ClaimsPrincipal u)=>long.Parse(u.FindFirstValue("company_id")!);
 static long Actor(ClaimsPrincipal u)=>long.Parse(u.FindFirstValue("sub")!);
 static IResult Reply(ShipmentOperationResult r,HttpContext c){if(r.Value is null)return Results.Problem(statusCode:r.Status,title:r.Error);if(r.Tag is not null)c.Response.Headers.ETag=r.Tag;return Results.Ok(r.Value);}
 public static void MapShipmentOperations(this WebApplication app){var g=app.MapGroup("/api/v1/shipments").WithTags("Shipment operations").RequireAuthorization();
 g.MapPatch("/{id:long}/cancel",async(long id,ShipmentCancelRequest req,ClaimsPrincipal u,IShipmentOperationsService service,HttpContext c,CancellationToken ct)=>Reply(await service.MutateShipmentOperationsAsync(Company(u),Actor(u),id,req,null,c.Request.Headers.IfMatch.ToString(),ct),c)).RequireAuthorization("OPS_SHIPMENTS_CANCEL");
 g.MapPatch("/{id:long}/contact",async(long id,ShipmentContactRequest req,ClaimsPrincipal u,IShipmentOperationsService service,HttpContext c,CancellationToken ct)=>Reply(await service.MutateShipmentOperationsAsync(Company(u),Actor(u),id,null,req,c.Request.Headers.IfMatch.ToString(),ct),c)).RequireAuthorization("OPS_SHIPMENTS_CONTACT_EDIT");
 g.MapGet("/delivery-schedule",async(int? page,int? pageSize,DateTimeOffset? dueBefore,ClaimsPrincipal u,IShipmentOperationsService service,HttpContext c,CancellationToken ct)=>Reply(await service.ScheduleShipmentOperationsAsync(Company(u),page??1,pageSize??25,dueBefore,ct),c)).RequireAuthorization("OPS_DELIVERY_READ");
 }
}

