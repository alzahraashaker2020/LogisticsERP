using LogisticsERP.Application.Security;
using Microsoft.AspNetCore.Authorization;
using System.Security.Claims;
namespace LogisticsERP.Api.Security;
public sealed record PermissionRequirement(string Code):IAuthorizationRequirement;
public sealed class PermissionHandler(AuthService auth,IHttpContextAccessor accessor):AuthorizationHandler<PermissionRequirement>
{
 protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context,PermissionRequirement requirement)
 {
  var id=context.User.FindFirstValue(System.IdentityModel.Tokens.Jwt.JwtRegisteredClaimNames.Sub)??context.User.FindFirstValue(ClaimTypes.NameIdentifier);
  var company=context.User.FindFirstValue("company_id");
  if(!long.TryParse(id,out var userId)||!long.TryParse(company,out var companyId))return;
  var http=accessor.HttpContext;var actions=ScreenActions.Resolve(requirement.Code,http?.Request.Path.Value??"",http?.Request.Method??"",http?.Request.Query["empty"].ToString()=="true");
  if(ScreenActions.ReportKind(http?.Request.Path.Value??"") is string report&&requirement.Code is "OPS_REPORTS_READ" or "FIN_REPORTS_READ" or "FIN_RECONCILIATION_READ")actions=[ScreenActions.Report(report,"READ")];
  foreach(var code in actions??[requirement.Code])if(await auth.HasPermission(userId,companyId,code,http?.RequestAborted??default)){context.Succeed(requirement);break;}
 }
}


