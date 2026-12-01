using System.Security.Claims;
using LogisticsERP.Application.PartyAccess;
namespace LogisticsERP.Api.Middleware;
public sealed class PartyAccessMiddleware(RequestDelegate next){
 public async Task InvokeAsync(HttpContext c,IPartyAccessService service){
 if(c.User.Identity?.IsAuthenticated==true&&long.TryParse(c.User.FindFirstValue("sub"),out var user)&&long.TryParse(c.User.FindFirstValue("company_id"),out var company)){
 var scope=await service.ScopePartyAccessAsync(company,user,c.RequestAborted);if(scope is not null){c.Items[typeof(PartyAccessScope)]=scope;var path=c.Request.Path.Value?.TrimEnd('/')??"";bool auth=path is "/api/v1/auth/me" or "/api/v1/auth/logout" or "/api/v1/auth/change-password" or "/api/v1/auth/login" or "/api/v1/auth/refresh";bool portal=path.Equals("/api/v1/my",StringComparison.OrdinalIgnoreCase)||path.StartsWith("/api/v1/my/",StringComparison.OrdinalIgnoreCase);if(path.StartsWith("/api/v1/",StringComparison.OrdinalIgnoreCase)&&!auth&&(!portal||!scope.IsActive||!scope.PartyActive)){await Results.Problem(statusCode:403,title:"Party account access is limited to its active personal portal").ExecuteAsync(c);return;}}
 }await next(c);
 }
}

