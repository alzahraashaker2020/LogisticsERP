using System.Security.Claims;
using LogisticsERP.Application.Security;
namespace LogisticsERP.Api.Endpoints;
public static class UserAdministrationEndpoints {
 static long Company(ClaimsPrincipal u)=>long.Parse(u.FindFirstValue("company_id")!);
 static long Actor(ClaimsPrincipal u)=>long.Parse(u.FindFirstValue("sub")!);
 static IResult Reply(SecurityResult result,HttpContext c){
  c.Response.Headers.CacheControl="no-store";
  if(result.Status>=400)return Results.Problem(statusCode:result.Status,title:result.Message);
  var version=result.ViewModel switch{UserAdministrationInfo user=>user.Version,RoleAdministrationInfo role=>role.Version,_=>null};
  if(version is not null)c.Response.Headers.ETag="\""+version+"\"";
  return Results.Json(result.ViewModel,statusCode:result.Status);
 }
 public static void MapUserAdministration(this WebApplication app){
  var group=app.MapGroup("/api/v1/security").WithTags("User administration").RequireAuthorization();
  group.MapGet("/users/{id:long}",async(long id,ClaimsPrincipal u,UserAdministrationService s,HttpContext c,CancellationToken ct)=>Reply(await s.GetUserAdministrationAsync(Company(u),id,ct),c)).RequireAuthorization("AUTH_USERS_READ","AUTH_ROLES_READ");
  group.MapGet("/roles/{id:long}",async(long id,ClaimsPrincipal u,UserAdministrationService s,HttpContext c,CancellationToken ct)=>Reply(await s.GetRoleAdministrationAsync(Company(u),id,ct),c)).RequireAuthorization("AUTH_ROLES_READ");
  group.MapPut("/users/{id:long}/settings",async(long id,UserSettingsRequest r,ClaimsPrincipal u,UserAdministrationService s,HttpContext c,CancellationToken ct)=>Reply(await s.SaveUserSettingsAsync(Company(u),Actor(u),id,r,c.Request.Headers.IfMatch.FirstOrDefault(),ct),c)).RequireAuthorization("AUTH_USERS_MANAGE");
  group.MapPut("/users/{id:long}/roles",async(long id,UserRolesRequest r,ClaimsPrincipal u,UserAdministrationService s,HttpContext c,CancellationToken ct)=>Reply(await s.ReplaceUserRolesAsync(Company(u),Actor(u),id,r,c.Request.Headers.IfMatch.FirstOrDefault(),ct),c)).RequireAuthorization("AUTH_USER_ROLES_MANAGE");
  group.MapPut("/roles/{id:long}/settings",async(long id,RoleSettingsRequest r,ClaimsPrincipal u,UserAdministrationService s,HttpContext c,CancellationToken ct)=>Reply(await s.SaveRoleSettingsAsync(Company(u),Actor(u),id,r,c.Request.Headers.IfMatch.FirstOrDefault(),ct),c)).RequireAuthorization("AUTH_ROLES_MANAGE");
  group.MapPost("/users/{id:long}/reset-password",async(long id,ResetUserPasswordRequest r,ClaimsPrincipal u,UserAdministrationService s,HttpContext c,CancellationToken ct)=>Reply(await s.ResetUserPasswordAsync(Company(u),Actor(u),id,r,c.Request.Headers.IfMatch.FirstOrDefault(),ct),c)).RequireAuthorization("AUTH_USERS_MANAGE");
 }
}
