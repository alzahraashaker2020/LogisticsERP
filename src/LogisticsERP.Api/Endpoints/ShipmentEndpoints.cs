using System.Security.Claims;
using LogisticsERP.Application.Shipments;
namespace LogisticsERP.Api.Endpoints;
public static class ShipmentEndpoints {
 public static readonly string[] Permissions=["OPS_SHIPMENTS_READ","OPS_SHIPMENTS_CREATE","OPS_SHIPMENTS_RECEIVE"];
 static long Company(ClaimsPrincipal p)=>long.Parse(p.FindFirstValue("company_id")!);
 static IResult Reply(ShipmentResult r,HttpContext c){if(r.Value is null)return Results.Problem(statusCode:r.Status,title:r.Error);if(r.Tag is not null)c.Response.Headers.ETag=r.Tag;return r.Status==201?Results.Created("/api/v1/shipments/"+((ShipmentCreated)r.Value).Shipment.Id,r.Value):Results.Ok(r.Value);}
 public static void MapShipments(this WebApplication app){var g=app.MapGroup("/api/v1/shipments").WithTags("Shipments").RequireAuthorization();
  g.MapGet("",async(int? page,int? pageSize,string? status,string? search,long? merchantId,ClaimsPrincipal u,IShipmentService service,HttpContext c,CancellationToken ct)=>Reply(await service.GetAllShipmentsAsync(Company(u),page??1,pageSize??20,status,search,merchantId,ct),c)).RequireAuthorization("OPS_SHIPMENTS_READ");
  g.MapGet("/{id:long}",async(long id,ClaimsPrincipal u,IShipmentService service,HttpContext c,CancellationToken ct)=>Reply(await service.GetShipmentAsync(Company(u),id,false,ct),c)).RequireAuthorization("OPS_SHIPMENTS_READ");
  g.MapGet("/{id:long}/history",async(long id,ClaimsPrincipal u,IShipmentService service,HttpContext c,CancellationToken ct)=>Reply(await service.GetShipmentAsync(Company(u),id,true,ct),c)).RequireAuthorization("OPS_SHIPMENTS_READ");
  g.MapGet("/{id:long}/custody",async(long id,ClaimsPrincipal u,IShipmentService service,HttpContext c,CancellationToken ct)=>Reply(await service.GetShipmentCustodyAsync(Company(u),id,ct),c)).RequireAuthorization("OPS_SHIPMENTS_READ");
  g.MapPatch("/{id:long}/receive",async(long id,ShipmentReceiveRequest req,ClaimsPrincipal u,IShipmentService service,HttpContext c,CancellationToken ct)=>Reply(await service.ReceiveShipmentAsync(Company(u),long.Parse(u.FindFirstValue("sub")!),id,req,c.Request.Headers.IfMatch.ToString(),ct),c)).RequireAuthorization("OPS_SHIPMENTS_RECEIVE");
  g.MapPost("",async(ShipmentRequest req,ClaimsPrincipal u,IShipmentService service,HttpContext c,CancellationToken ct)=>Reply(await service.CreateShipmentAsync(Company(u),long.Parse(u.FindFirstValue("sub")!),req,ct),c)).RequireAuthorization("OPS_SHIPMENTS_CREATE");
 }
}


