using System.Security.Claims;
using LogisticsERP.Application.BranchAccess;
using LogisticsERP.Application.Security;
using LogisticsERP.Application.Shipments;
namespace LogisticsERP.Api.Endpoints;
public sealed record ActionExcelTokenRequest(string Token);
public static class ActionExcelEndpoints {
 const string Excel="application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
 static long Company(HttpContext c)=>long.Parse(c.User.FindFirstValue("company_id")!);
 static long Actor(HttpContext c)=>long.Parse(c.User.FindFirstValue("sub")!);
 public static void MapActionExcel(this WebApplication app){
  app.MapGet("/api/v1/workbook-actions",async(HttpContext c,AuthService auth,BranchAccessContext scope)=>{var visible=new List<object>();foreach(var d in ActionExcelDefinitions.All){if(d.AllBranches&&scope.Scope?.AllBranches!=true)continue;var allowed=true;foreach(var permission in d.Permissions.Where(p=>p.EndsWith("_READ")))if(!await auth.HasPermission(Actor(c),Company(c),permission,c.RequestAborted)){allowed=false;break;}var canImport=allowed&&await auth.HasPermission(Actor(c),Company(c),ScreenActions.WorkbookPrefix(d.Family,d.Action)+"_IMPORT",c.RequestAborted);foreach(var permission in d.Permissions)if(canImport&&!await auth.HasPermission(Actor(c),Company(c),permission,c.RequestAborted))canImport=false;var canExport=allowed&&await auth.HasPermission(Actor(c),Company(c),ScreenActions.WorkbookPrefix(d.Family,d.Action)+"_EXPORT",c.RequestAborted);if(canImport||canExport)visible.Add(new{d.Code,d.Family,d.Action,d.Label,canImport,canExport});}return Results.Ok(visible);}).RequireAuthorization();
  foreach(var definition in ActionExcelDefinitions.All){var d=definition;var g=app.MapGroup("/api/v1/workbook-actions/"+d.Code).RequireAuthorization().WithTags("Workflow Excel");
   g.AddEndpointFilter(async(context,next)=>{var c=context.HttpContext;c.Response.Headers.CacheControl="no-store";var s=c.RequestServices.GetRequiredService<BranchAccessContext>().Scope;if(s==null||d.AllBranches&&!s.AllBranches||!s.AllBranches&&!(s.Assigned&&s.IsActive&&s.BranchActive))return Results.Forbid();try{return await next(context);}catch(ArgumentException e){return Results.Problem(statusCode:400,title:e.Message);}catch(InvalidDataException){return Results.Problem(statusCode:400,title:"محتوى Excel غير صالح.");}});
   g.MapGet("/template",async(bool? empty,long? branchId,long? merchantId,int? governorateId,int? areaId,HttpContext c,ActionExcelService service,CancellationToken ct)=>Results.File(await service.TemplateAsync(d.Code,Company(c),empty??false,new(governorateId,areaId,merchantId,branchId),ct),Excel,d.Code+".xlsx")).RequireAuthorization(d.Permissions.Where(p=>p.EndsWith("_READ")).ToArray());
   g.MapPost("/verify",async(HttpContext c,ActionExcelService service,CancellationToken ct)=>{if(!c.Request.HasFormContentType)return Results.Problem(statusCode:400,title:"اختر ملف Excel.");var form=await c.Request.ReadFormAsync(ct);if(form.Files.Count!=1)return Results.Problem(statusCode:400,title:"ارفع ملفًا واحدًا.");var file=form.Files[0];if(file.Length==0||file.Length>8_000_000||!file.FileName.EndsWith(".xlsx",StringComparison.OrdinalIgnoreCase))return Results.Problem(statusCode:400,title:"ملف .xlsx حتى 8 ميجابايت.");using var stream=new MemoryStream();await file.CopyToAsync(stream,ct);return Results.Ok(await service.VerifyAsync(d.Code,Company(c),Actor(c),stream.ToArray(),ct));}).RequireAuthorization(d.Permissions);
   g.MapPost("/import",async(ActionExcelTokenRequest request,HttpContext c,ActionExcelService service,CancellationToken ct)=>Results.Ok(await service.SaveAsync(d.Code,Company(c),Actor(c),request.Token,ct))).RequireAuthorization(d.Permissions);
   g.MapPost("/errors",(ActionExcelTokenRequest request,HttpContext c,ActionExcelService service)=>Results.File(service.Errors(d.Code,Company(c),Actor(c),request.Token),Excel,d.Code+"-not-executed.xlsx")).RequireAuthorization(d.Permissions);
  }
 }
}
