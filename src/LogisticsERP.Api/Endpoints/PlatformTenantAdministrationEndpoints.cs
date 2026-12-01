using System.Security.Claims;using LogisticsERP.Application.Tenancy;using LogisticsERP.Application.Security;
namespace LogisticsERP.Api.Endpoints;
public static class PlatformTenantAdministrationEndpoints{
 static long Actor(ClaimsPrincipal u)=>long.Parse(u.FindFirstValue("platform_sub")!);
 static IResult Reply(SecurityResult r)=>r.Status>=400?Results.Problem(statusCode:r.Status,title:r.Message):Results.Json(r.ViewModel,statusCode:r.Status);
 public static void MapPlatformTenantAdministration(this WebApplication app){
  var g=app.MapGroup("/api/v1/platform/tenants/{company:long}").WithTags("Platform tenant administration").RequireAuthorization("PLATFORM_ADMIN");
  g.AddEndpointFilter(async(c,next)=>{c.HttpContext.Response.Headers.CacheControl="no-store";return await next(c);});
  g.MapGet("",async(long company,PlatformTenantAdministrationService s,CancellationToken ct)=>Reply(await s.GetTenantOverviewAsync(company,ct)));
  g.MapPut("/profile",async(long company,TenantProfileRequest r,ClaimsPrincipal u,PlatformTenantAdministrationService s,CancellationToken ct)=>Reply(await s.SaveTenantProfileAsync(company,Actor(u),r,ct)));
  g.MapGet("/users",(long company,PlatformTenantAdministrationService s,CancellationToken ct)=>s.Users(company,ct));
  g.MapPost("/users",async(long company,CreateUserRequest r,ClaimsPrincipal u,PlatformTenantAdministrationService s,CancellationToken ct)=>Reply(await s.CreateUser(company,Actor(u),r,ct)));
  g.MapGet("/users/{id:long}",async(long company,long id,PlatformTenantAdministrationService s,CancellationToken ct)=>Reply(await s.User(company,id,ct)));
  g.MapPut("/users/{id:long}/settings",async(long company,long id,UserSettingsRequest r,ClaimsPrincipal u,HttpRequest h,PlatformTenantAdministrationService s,CancellationToken ct)=>Reply(await s.SaveUser(company,Actor(u),id,r,h.Headers.IfMatch,ct)));
  g.MapPut("/users/{id:long}/roles",async(long company,long id,UserRolesRequest r,ClaimsPrincipal u,HttpRequest h,PlatformTenantAdministrationService s,CancellationToken ct)=>Reply(await s.SaveRoles(company,Actor(u),id,r,h.Headers.IfMatch,ct)));
  g.MapPost("/users/{id:long}/reset-password",async(long company,long id,ResetUserPasswordRequest r,ClaimsPrincipal u,HttpRequest h,PlatformTenantAdministrationService s,CancellationToken ct)=>Reply(await s.ResetPassword(company,Actor(u),id,r,h.Headers.IfMatch,ct)));
  g.MapGet("/roles",(long company,PlatformTenantAdministrationService s,CancellationToken ct)=>s.Roles(company,ct));
  g.MapPost("/roles",async(long company,CreateRoleRequest r,ClaimsPrincipal u,PlatformTenantAdministrationService s,CancellationToken ct)=>Reply(await s.CreateRole(company,Actor(u),r,ct)));
  g.MapGet("/roles/{id:long}",async(long company,long id,PlatformTenantAdministrationService s,CancellationToken ct)=>Reply(await s.Role(company,id,ct)));
  g.MapPut("/roles/{id:long}/settings",async(long company,long id,RoleSettingsRequest r,ClaimsPrincipal u,HttpRequest h,PlatformTenantAdministrationService s,CancellationToken ct)=>Reply(await s.SaveRole(company,Actor(u),id,r,h.Headers.IfMatch,ct)));
  g.MapGet("/permissions",(PlatformTenantAdministrationService s,CancellationToken ct)=>s.Permissions(ct));
  g.MapGet("/audit",(long company,PlatformTenantAdministrationService s,CancellationToken ct)=>s.GetTenantAuditAsync(company,ct));
  app.MapGet("/api/v1/security/action-catalog",()=>ScreenActions.Added).RequireAuthorization("AUTH_ROLES_READ");
 }
}
