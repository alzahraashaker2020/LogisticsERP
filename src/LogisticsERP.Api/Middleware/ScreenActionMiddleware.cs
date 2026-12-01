using System.Security.Claims;using LogisticsERP.Application.Security;
namespace LogisticsERP.Api.Middleware;
public sealed class ScreenActionMiddleware(RequestDelegate next){
 public async Task InvokeAsync(HttpContext c,AuthService auth){
  if(c.User.Identity?.IsAuthenticated==true&&long.TryParse(c.User.FindFirstValue("company_id"),out var company)&&long.TryParse(c.User.FindFirstValue("sub"),out var actor)){
   var path=c.Request.Path.Value?.TrimEnd('/')??"";
   foreach(var permission in ScreenActions.Additional(path,c.Request.Method,c.Request.Query["empty"]=="true"))if(!await auth.HasPermission(actor,company,permission,c.RequestAborted)){await Results.Forbid().ExecuteAsync(c);return;}
  }await next(c);
 }
}
