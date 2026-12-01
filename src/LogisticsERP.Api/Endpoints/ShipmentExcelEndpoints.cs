using System.Security.Claims;
using LogisticsERP.Application.Shipments;
using LogisticsERP.Application.Security;
using LogisticsERP.Application.BranchAccess;
namespace LogisticsERP.Api.Endpoints;
public sealed record ShipmentExcelTokenRequest(string Token);
public static class ShipmentExcelEndpoints {
 const string Excel="application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
 static long Company(HttpContext c)=>long.Parse(c.User.FindFirstValue("company_id")!);
 static long Actor(HttpContext c)=>long.Parse(c.User.FindFirstValue("sub")!);
 public static void MapShipmentExcel(this WebApplication app){foreach(var kind in ShipmentExcelService.Kinds){
  var permissions=kind switch{"creation"=>new[]{"OPS_SHIPMENTS_CREATE","PARTY_MERCHANTS_READ","CORE_BRANCHES_READ","CORE_GEOGRAPHY_READ"},"receiving"=>new[]{"OPS_SHIPMENTS_RECEIVE","CORE_BRANCHES_READ","CORE_WAREHOUSES_READ"},"sorting"=>new[]{"OPS_SORTING_CREATE","CORE_BRANCHES_READ","CORE_WAREHOUSES_READ"},_=>new[]{"OPS_ASSIGNMENTS_CREATE","CORE_BRANCHES_READ"}};
  var group=app.MapGroup("/api/v1/shipment-excel/"+kind).RequireAuthorization("OPS_SHIPMENTS_READ").WithTags("Shipment Excel");
  group.AddEndpointFilter(async(context,next)=>{var c=context.HttpContext;c.Response.Headers.CacheControl="no-store";var scope=c.RequestServices.GetRequiredService<BranchAccessContext>().Scope;if(scope is null||!scope.AllBranches&&!(scope.Assigned&&scope.IsActive&&scope.BranchActive))return Results.Forbid();
   if(kind=="assignment"){var auth=c.RequestServices.GetRequiredService<AuthService>();var access=c.RequestServices.GetRequiredService<ShipmentExcelAccess>();access.Couriers=await auth.HasPermission(Actor(c),Company(c),"PARTY_COURIERS_READ",c.RequestAborted);access.Agents=await auth.HasPermission(Actor(c),Company(c),"PARTY_AGENTS_READ",c.RequestAborted);if(!access.Couriers&&!access.Agents)return Results.Forbid();}
   try{return await next(context);}catch(ArgumentException e){return Results.Problem(statusCode:400,title:e.Message);}catch(InvalidDataException){return Results.Problem(statusCode:400,title:"ملف Excel غير صالح.");}
  });
  group.MapGet("/template",async(bool? empty,int? governorateId,int? areaId,long? merchantId,long? branchId,HttpContext c,ShipmentExcelService service,CancellationToken ct)=>Results.File(await service.DownloadTemplateAsync(kind,Company(c),empty??false,new(governorateId,areaId,merchantId,branchId),ct),Excel,kind+"-shipments.xlsx")).RequireAuthorization(permissions.Where(p=>p.EndsWith("_READ")).ToArray());
  group.MapPost("/verify",async(HttpContext c,ShipmentExcelService service,CancellationToken ct)=>{if(!c.Request.HasFormContentType)return Results.Problem(statusCode:400,title:"اختر ملف Excel.");var form=await c.Request.ReadFormAsync(ct);if(form.Files.Count!=1)return Results.Problem(statusCode:400,title:"ارفع ملفًا واحدًا.");var file=form.Files[0];if(file.Length==0||file.Length>8_000_000||!file.FileName.EndsWith(".xlsx",StringComparison.OrdinalIgnoreCase))return Results.Problem(statusCode:400,title:"اختر .xlsx بحد أقصى 8 ميجابايت.");using var stream=new MemoryStream();await file.CopyToAsync(stream,ct);return Results.Ok(await service.VerifyWorkbookAsync(kind,Company(c),Actor(c),stream.ToArray(),ct));}).RequireAuthorization(permissions);
  group.MapPost("/import",async(ShipmentExcelTokenRequest request,HttpContext c,ShipmentExcelService service,CancellationToken ct)=>Results.Ok(await service.ImportWorkbookAsync(kind,Company(c),Actor(c),request.Token,ct))).RequireAuthorization(permissions);
  group.MapPost("/errors",(ShipmentExcelTokenRequest request,HttpContext c,ShipmentExcelService service)=>Results.File(service.DownloadErrors(kind,Company(c),Actor(c),request.Token),Excel,kind+"-not-executed.xlsx")).RequireAuthorization(permissions);
 }}
}
