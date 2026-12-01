using System.Security.Claims;
using LogisticsERP.Application.Pricing;
namespace LogisticsERP.Api.Endpoints;
public static class PricingEndpoints {
 public static readonly string[] Permissions=["PRICE_MERCHANTS_READ","PRICE_MERCHANTS_MANAGE","PRICE_AGENTS_READ","PRICE_AGENTS_MANAGE","PRICE_COURIERS_READ","PRICE_COURIERS_MANAGE"];
 static long Company(ClaimsPrincipal p)=>long.Parse(p.FindFirstValue("company_id")!);
 static long Actor(ClaimsPrincipal p)=>long.Parse(p.FindFirstValue("sub")!);
 static IResult Reply(PriceResult r,HttpContext c,string path){if(r.Value is null)return Results.Problem(statusCode:r.Status,title:r.Error);if(r.Tag is not null)c.Response.Headers.ETag=r.Tag;return r.Status==201?Results.Created(path+"/"+((PriceInfo)r.Value).Id,r.Value):Results.Ok(r.Value);}
 public static void MapPricing(this WebApplication app){
  foreach(var (kind,route,code) in new[]{(PriceKind.Merchant,"merchants/{owner:long}","MERCHANTS"),(PriceKind.Agent,"agents/{owner:long}","AGENTS"),(PriceKind.Courier,"couriers","COURIERS")}){
   var g=app.MapGroup("/api/v1/pricing/"+route).WithTags("Pricing: "+code.ToLowerInvariant()).RequireAuthorization();
   g.MapGet("",async(HttpContext c,ClaimsPrincipal u,IPricingService service,int? page,int? pageSize,int? areaId,DateTimeOffset? at,CancellationToken ct)=>at is not null&&!System.Text.RegularExpressions.Regex.IsMatch(c.Request.Query["at"].ToString(),@"(?:Z|[+-]\d{2}:\d{2})$",System.Text.RegularExpressions.RegexOptions.IgnoreCase)?Results.Problem(statusCode:400,title:"Timestamp requires an offset or Z"):Reply(await service.GetPricingAsync(kind,Company(u),Owner(c,u,kind),null,page??1,pageSize??20,areaId,at,ct),c,c.Request.Path)).RequireAuthorization("PRICE_"+code+"_READ");
   g.MapGet("/{id:long}",async(long id,HttpContext c,ClaimsPrincipal u,IPricingService service,CancellationToken ct)=>Reply(await service.GetPricingAsync(kind,Company(u),Owner(c,u,kind),id,1,20,null,null,ct),c,c.Request.Path)).RequireAuthorization("PRICE_"+code+"_READ");
   g.MapPost("",async(PriceRequest req,HttpContext c,ClaimsPrincipal u,IPricingService service,CancellationToken ct)=>Reply(await service.CreatePricingAsync(kind,Company(u),Actor(u),Owner(c,u,kind),req,ct),c,c.Request.Path)).RequireAuthorization("PRICE_"+code+"_MANAGE");
   g.MapPatch("/{id:long}/close",async(long id,PriceCloseRequest req,HttpContext c,ClaimsPrincipal u,IPricingService service,CancellationToken ct)=>Reply(await service.ClosePricingAsync(kind,Company(u),Actor(u),Owner(c,u,kind),id,req,c.Request.Headers.IfMatch.ToString(),ct),c,c.Request.Path)).RequireAuthorization("PRICE_"+code+"_MANAGE");
  }
 }
 static long Owner(HttpContext c,ClaimsPrincipal p,PriceKind k)=>k==PriceKind.Courier?Company(p):long.Parse(c.Request.RouteValues["owner"]!.ToString()!);
}


