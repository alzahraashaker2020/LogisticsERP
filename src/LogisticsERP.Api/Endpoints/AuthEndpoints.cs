using System.Security.Claims;
using LogisticsERP.Application.Security;
namespace LogisticsERP.Api.Endpoints;
public static class AuthEndpoints {
 static long UserId(ClaimsPrincipal p)=>long.Parse(p.FindFirstValue("sub")??"0");
 static long CompanyId(ClaimsPrincipal p)=>long.Parse(p.FindFirstValue("company_id")??"0");
 static IResult Reply(AuthResult r)=>r.Status==200?Results.Ok(r.Tokens):Results.Problem(statusCode:r.Status,title:r.Error);
 static IResult Reply(SecurityResult r,string? resource=null){if(r.Status==204)return Results.NoContent();if(r.Status>=400)return Results.Problem(statusCode:r.Status,title:r.Message);if(r.Status==201&&resource is not null){var value=System.Text.Json.JsonSerializer.SerializeToElement(r.ViewModel);var id=value.GetProperty(resource=="users"?"userId":"roleId").GetInt64();return Results.Created($"/api/v1/security/{resource}/{id}",r.ViewModel);}return Results.Json(r.ViewModel,statusCode:r.Status);}
 public static void MapAuth(this WebApplication app){
  var auth=app.MapGroup("/api/v1/auth").WithTags("Authentication");
  auth.AddEndpointFilter(async(context,next)=>{context.HttpContext.Response.Headers.CacheControl="no-store";return await next(context);});
  auth.MapPost("/login",async(LoginRequest req,AuthService svc,HttpContext ctx,CancellationToken ct)=>Reply(await svc.Login(req,ctx.TraceIdentifier,ct))).AllowAnonymous();
  auth.MapPost("/refresh",async(RefreshRequest req,AuthService svc,CancellationToken ct)=>Reply(await svc.Refresh(req.RefreshToken,ct))).AllowAnonymous();
  auth.MapPost("/logout",async(LogoutRequest req,ClaimsPrincipal user,AuthService svc,CancellationToken ct)=>await svc.Logout(UserId(user),Guid.Parse(user.FindFirstValue("session_id")!),req.RefreshToken,ct)?Results.NoContent():Results.NotFound()).RequireAuthorization();
  auth.MapGet("/me",async(ClaimsPrincipal user,AuthService svc,LogisticsERP.Application.BranchAccess.BranchAccessContext branch,HttpContext ctx,CancellationToken ct)=>Results.Ok(new{userId=UserId(user),companyId=CompanyId(user),username=user.FindFirstValue("username"),permissions=await svc.Permissions(UserId(user),ct),branchAccess=branch.Scope,partyAccess=(ctx.Items.TryGetValue(typeof(LogisticsERP.Application.PartyAccess.PartyAccessScope),out var access)?access:null)})).RequireAuthorization();
  auth.MapPost("/change-password",async(ChangePasswordRequest req,ClaimsPrincipal user,AuthService svc,CancellationToken ct)=>Reply(await svc.ChangePasswordAsync(UserId(user),CompanyId(user),user.FindFirstValue("username")??"",req,ct))).RequireAuthorization();
  var admin=app.MapGroup("/api/v1/security").WithTags("Security").RequireAuthorization();
  admin.MapGet("/users",async(ClaimsPrincipal actor,SecurityService svc,CancellationToken ct)=>Results.Ok(await svc.GetAllUsersAsync(CompanyId(actor),ct))).RequireAuthorization("AUTH_USERS_READ");
  admin.MapPost("/users",async(CreateUserRequest req,ClaimsPrincipal actor,SecurityService svc,CancellationToken ct)=>Reply(await svc.CreateUserAsync(CompanyId(actor),req,ct),"users")).RequireAuthorization("AUTH_USERS_MANAGE");
  admin.MapPatch("/users/{id:long}/active",async(long id,SetUserActiveRequest req,ClaimsPrincipal actor,SecurityService svc,CancellationToken ct)=>Reply(await svc.SetUserActiveAsync(CompanyId(actor),UserId(actor),id,req,ct))).RequireAuthorization("AUTH_USERS_MANAGE");
  admin.MapGet("/roles",async(ClaimsPrincipal actor,SecurityService svc,CancellationToken ct)=>Results.Ok(await svc.GetAllRolesAsync(CompanyId(actor),ct))).RequireAuthorization("AUTH_ROLES_READ");
  admin.MapGet("/permissions",async(SecurityService svc,CancellationToken ct)=>Results.Ok(await svc.GetAllPermissionsAsync(ct))).RequireAuthorization("AUTH_ROLES_READ");
  admin.MapPost("/roles",async(CreateRoleRequest req,ClaimsPrincipal actor,SecurityService svc,CancellationToken ct)=>Reply(await svc.CreateRoleAsync(CompanyId(actor),req,ct),"roles")).RequireAuthorization("AUTH_ROLES_MANAGE");
  admin.MapPut("/roles/{id:long}/permissions",async(long id,SetRolePermissionsRequest req,ClaimsPrincipal actor,SecurityService svc,CancellationToken ct)=>Reply(await svc.SetRolePermissionsAsync(CompanyId(actor),id,req,ct))).RequireAuthorization("AUTH_ROLES_MANAGE");
  admin.MapPost("/users/{id:long}/roles",async(long id,AssignRoleRequest req,ClaimsPrincipal actor,SecurityService svc,CancellationToken ct)=>Reply(await svc.AssignUserRoleAsync(CompanyId(actor),id,req,ct))).RequireAuthorization("AUTH_USER_ROLES_MANAGE");
  admin.MapGet("/audit",async(ClaimsPrincipal actor,SecurityService svc,CancellationToken ct)=>Results.Ok(await svc.GetSecurityAuditAsync(CompanyId(actor),ct))).RequireAuthorization("AUTH_AUDIT_READ");
 }
}



