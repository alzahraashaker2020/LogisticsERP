using System.Security.Claims;
using LogisticsERP.Application.BranchAccess;
using LogisticsERP.Application.Pricing;
namespace LogisticsERP.Api.Endpoints;
public sealed record PricingImportTokenRequest(string Token);
public static class PricingImportEndpoints {
 const string Excel="application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
 static long Company(HttpContext c)=>long.Parse(c.User.FindFirstValue("company_id")!);
 static long Actor(HttpContext c)=>long.Parse(c.User.FindFirstValue("sub")!);
 public static void MapPricingImport(this WebApplication app){
  foreach(var (kind,route,code) in new[]{(PriceKind.Merchant,"merchants/{owner:long}","MERCHANTS"),(PriceKind.Agent,"agents/{owner:long}","AGENTS"),(PriceKind.Courier,"couriers","COURIERS")}){
   var group=app.MapGroup("/api/v1/pricing/"+route+"/excel").RequireAuthorization("PRICE_"+code+"_READ","PRICE_"+code+"_MANAGE","CORE_GEOGRAPHY_READ").WithTags("Pricing Excel");
   if(kind!=PriceKind.Courier)group.RequireAuthorization("PARTY_"+code+"_READ");
   group.AddEndpointFilter(async(context,next)=>{context.HttpContext.Response.Headers.CacheControl="no-store";if(context.HttpContext.RequestServices.GetRequiredService<BranchAccessContext>().Scope?.AllBranches!=true)return Results.Forbid();try{return await next(context);}catch(ArgumentException e){return Results.Problem(statusCode:400,title:e.Message);}catch(InvalidDataException){return Results.Problem(statusCode:400,title:"ملف Excel غير صالح.");}});
   long Owner(HttpContext c)=>kind==PriceKind.Courier?Company(c):long.Parse(c.Request.RouteValues["owner"]!.ToString()!);
   group.MapGet("/template",async(bool? empty,HttpContext c,PricingImportService service,CancellationToken ct)=>Results.File(await service.DownloadTemplateAsync(kind,Company(c),Owner(c),empty??false,ct),Excel,code.ToLowerInvariant()+"-prices.xlsx"));
   group.MapPost("/verify",async(HttpContext c,PricingImportService service,CancellationToken ct)=>{
    if(!c.Request.HasFormContentType)return Results.Problem(statusCode:400,title:"اختر ملف Excel.");var form=await c.Request.ReadFormAsync(ct);if(form.Files.Count!=1)return Results.Problem(statusCode:400,title:"ارفع ملفًا واحدًا.");var file=form.Files[0];if(file.Length==0||file.Length>8_000_000||!file.FileName.EndsWith(".xlsx",StringComparison.OrdinalIgnoreCase))return Results.Problem(statusCode:400,title:"اختر .xlsx بحد أقصى 8 ميجابايت.");using var memory=new MemoryStream();await file.CopyToAsync(memory,ct);return Results.Ok(await service.VerifyWorkbookAsync(kind,Company(c),Actor(c),Owner(c),memory.ToArray(),ct));
   });
   group.MapPost("/import",async(PricingImportTokenRequest request,HttpContext c,PricingImportService service,CancellationToken ct)=>Results.Ok(await service.ImportWorkbookAsync(kind,Company(c),Actor(c),Owner(c),request.Token,ct)));
   group.MapPost("/errors",(PricingImportTokenRequest request,HttpContext c,PricingImportService service)=>Results.File(service.DownloadErrors(kind,Company(c),Actor(c),Owner(c),request.Token),Excel,code.ToLowerInvariant()+"-not-saved.xlsx"));
  }
 }
}
