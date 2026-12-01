using System.Security.Claims;using LogisticsERP.Application.Tenancy;using LogisticsERP.Application.Security;using LogisticsERP.Api.Security;
namespace LogisticsERP.Api.Endpoints;
public static class TenantEndpoints {
 public static readonly string[] Permissions=["COMPANY_BRANDING_READ","COMPANY_BRANDING_MANAGE","OPS_PRINT_QR","OPS_PRINT_WAYBILL"];
 static IResult Reply(SecurityResult r)=>r.Status>=400?Results.Problem(statusCode:r.Status,title:r.Message):Results.Json(r.ViewModel,statusCode:r.Status);
 public static void MapTenants(this WebApplication app){
  var platform=app.MapGroup("/api/v1/platform").WithTags("SaaS platform");
  platform.AddEndpointFilter(async(c,next)=>{c.HttpContext.Response.Headers.CacheControl="no-store";return await next(c);});
  platform.MapPost("/login",async(PlatformLoginRequest r,PlatformService s,PlatformTokens tokens,CancellationToken ct)=>{var user=await s.LoginAsync(r,ct);return user is null?Results.Problem(statusCode:401,title:"Invalid platform credentials"):Results.Ok(new{accessToken=tokens.Create(user),expiresIn=900});}).AllowAnonymous().RequireRateLimiting("platform-login");
  platform.MapPost("/logout",async(ClaimsPrincipal u,PlatformService s,CancellationToken ct)=>{await s.LogoutAsync(long.Parse(u.FindFirstValue("platform_sub")!),ct);return Results.NoContent();}).RequireAuthorization("PLATFORM_ADMIN");
  platform.MapGet("/tenants",async(HttpRequest r,TenantService s,CancellationToken ct)=>Results.Ok(await s.GetAllTenantsAsync(int.TryParse(r.Query["page"],out var page)?page:1,int.TryParse(r.Query["pageSize"],out var size)?size:50,r.Query["search"],ct))).RequireAuthorization("PLATFORM_ADMIN");
  platform.MapPost("/tenants",async(TenantCreateRequest r,ClaimsPrincipal u,TenantService s,CancellationToken ct)=>Reply(await s.CreateTenantAsync(long.Parse(u.FindFirstValue("platform_sub")!),r,ct))).RequireAuthorization("PLATFORM_ADMIN");
  platform.MapPut("/tenants/{id:long}/status",async(long id,TenantStateRequest r,ClaimsPrincipal u,TenantService s,CancellationToken ct)=>Reply(await s.SetTenantStateAsync(long.Parse(u.FindFirstValue("platform_sub")!),id,r,ct))).RequireAuthorization("PLATFORM_ADMIN");
  var brand=app.MapGroup("/api/v1/company/branding").WithTags("Company branding").RequireAuthorization();
  brand.AddEndpointFilter(async(c,next)=>{c.HttpContext.Response.Headers.CacheControl="no-store";return await next(c);});
  brand.MapGet("",async(ClaimsPrincipal u,TenantService s,HttpContext h,CancellationToken ct)=>{var r=await s.GetBrandingAsync(long.Parse(u.FindFirstValue("company_id")!),ct);h.Response.Headers.ETag="\""+r.Version+"\"";return Results.Ok(r);}).RequireAuthorization("COMPANY_BRANDING_READ");
  brand.MapPut("",async(BrandingRequest r,ClaimsPrincipal u,TenantService s,HttpContext h,CancellationToken ct)=>Reply(await s.SaveBrandingAsync(long.Parse(u.FindFirstValue("company_id")!),long.Parse(u.FindFirstValue("sub")!),r,h.Request.Headers.IfMatch,ct))).RequireAuthorization("COMPANY_BRANDING_MANAGE").WithMetadata(new Microsoft.AspNetCore.Mvc.RequestSizeLimitAttribute(1048576));
 }
}
