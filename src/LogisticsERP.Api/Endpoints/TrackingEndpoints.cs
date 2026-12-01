using System.Security.Claims;using LogisticsERP.Application.Tracking;
namespace LogisticsERP.Api.Endpoints;
public static class TrackingEndpoints{
 public static readonly string[] Permissions=["OPS_COURIER_LOCATIONS_READ"];
 static long C(ClaimsPrincipal u)=>long.Parse(u.FindFirstValue("company_id")!);static long U(ClaimsPrincipal u)=>long.Parse(u.FindFirstValue("sub")!);
 static async Task<IResult> Guard(Func<Task<IResult>> run){try{return await run();}catch(ArgumentException e){return Results.Problem(statusCode:400,title:e.Message);}catch(KeyNotFoundException e){return Results.Problem(statusCode:404,title:e.Message);}catch(UnauthorizedAccessException){return Results.Forbid();}}
 public static void MapTracking(this WebApplication app){foreach(var prefix in new[]{"/api/v1/shipment-tools","/api/v1/my/tools"}){var g=app.MapGroup(prefix).RequireAuthorization("OPS_SHIPMENTS_READ");g.AddEndpointFilter(async(c,next)=>{c.HttpContext.Response.Headers.CacheControl="no-store";return await next(c);});g.AddEndpointFilter(async(c,next)=>{
 if(c.HttpContext.Request.Path.Value?.EndsWith("/documents",StringComparison.OrdinalIgnoreCase)==true){
  var mode=c.HttpContext.Request.Query["mode"].ToString();if(mode=="")mode="qr";
  if(mode is not ("qr" or "waybill"))return Results.Problem(statusCode:400,title:"Invalid print format");
  var authorization=c.HttpContext.RequestServices.GetRequiredService<Microsoft.AspNetCore.Authorization.IAuthorizationService>();
  if(!(await authorization.AuthorizeAsync(c.HttpContext.User,null,mode=="qr"?"OPS_PRINT_QR":"OPS_PRINT_WAYBILL")).Succeeded)return Results.Forbid();
 }return await next(c);
});g.MapPost("/documents",(string[] tracking,ClaimsPrincipal u,TrackingService s,CancellationToken ct)=>Guard(async()=>Results.Ok(await s.GetShipmentDocumentsAsync(C(u),U(u),tracking,ct))));g.MapGet("/tracking/{id:long}",(long id,ClaimsPrincipal u,TrackingService s,CancellationToken ct)=>Guard(async()=>{var r=await s.GetShipmentTrackingAsync(C(u),U(u),id,ct);return r is null?Results.NotFound():Results.Ok(r);}));}
 app.MapGet("/api/v1/shipment-tools/courier-locations",(ClaimsPrincipal u,TrackingService s,CancellationToken ct)=>Guard(async()=>Results.Ok(await s.GetCourierLocationsAsync(C(u),U(u),ct)))).RequireAuthorization("OPS_COURIER_LOCATIONS_READ").AddEndpointFilter(async(c,next)=>{c.HttpContext.Response.Headers.CacheControl="no-store";return await next(c);});
 app.MapPut("/api/v1/my/location",(LocationRequest p,ClaimsPrincipal u,TrackingService s,CancellationToken ct)=>Guard(async()=>{await s.SaveCourierLocationAsync(C(u),U(u),Guid.Parse(u.FindFirstValue("session_id")!),p,ct);return Results.NoContent();})).RequireAuthorization();
 app.MapDelete("/api/v1/my/location",(ClaimsPrincipal u,TrackingService s,CancellationToken ct)=>Guard(async()=>{await s.SaveCourierLocationAsync(C(u),U(u),Guid.Parse(u.FindFirstValue("session_id")!),null,ct);return Results.NoContent();})).RequireAuthorization();
 }
}


