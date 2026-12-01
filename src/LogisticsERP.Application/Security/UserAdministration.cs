using System.Text.Json.Serialization;
namespace LogisticsERP.Application.Security;
public sealed record UserAdministrationInfo(long UserId,string Username,string? Email,bool IsActive,string Status,long[] RoleIds,string[] Permissions,string Version);
public sealed record RoleAdministrationInfo(long RoleId,string RoleCode,string Name,bool IsActive,string[] Permissions,string Version,bool CurrentSessionRevoked=false);
public sealed record UserSettingsRequest([property:JsonRequired]string? Email,[property:JsonRequired]bool IsActive);
public sealed record UserRolesRequest([property:JsonRequired]long[] RoleIds);
public sealed record RoleSettingsRequest([property:JsonRequired]string Name,[property:JsonRequired]bool IsActive,[property:JsonRequired]string[] Permissions);
public sealed record ResetUserPasswordRequest([property:JsonRequired]string NewPassword);
public interface IUserAdministrationRepository {
 Task<SecurityResult> GetUserAdministrationAsync(long company,long user,CancellationToken ct);
 Task<SecurityResult> GetRoleAdministrationAsync(long company,long role,CancellationToken ct);
 Task<SecurityResult> SaveUserSettingsAsync(long company,long actor,long user,UserSettingsRequest request,string version,CancellationToken ct);
 Task<SecurityResult> ReplaceUserRolesAsync(long company,long actor,long user,long[] roles,string version,CancellationToken ct);
 Task<SecurityResult> SaveRoleSettingsAsync(long company,long actor,long role,RoleSettingsRequest request,string version,CancellationToken ct);
 Task<SecurityResult> ResetUserPasswordAsync(long company,long actor,long user,string hash,string version,CancellationToken ct);
}
public sealed class UserAdministrationService(IUserAdministrationRepository repository,AuthService auth,AdministrationActorContext actorContext) {
 static Task<SecurityResult> Bad(string error,int status=400)=>Task.FromResult(new SecurityResult(status,Message:error));
 public Task<SecurityResult> GetUserAdministrationAsync(long company,long user,CancellationToken ct)=>user<=0?Bad("Invalid user"):repository.GetUserAdministrationAsync(company,user,ct);
 public Task<SecurityResult> GetRoleAdministrationAsync(long company,long role,CancellationToken ct)=>role<=0?Bad("Invalid role"):repository.GetRoleAdministrationAsync(company,role,ct);
 public async Task<SecurityResult> SaveUserSettingsAsync(long company,long actor,long user,UserSettingsRequest request,string? version,CancellationToken ct){
  if(string.IsNullOrWhiteSpace(version))return await Bad("Reload user before saving",428);
  if(actor==user&&!request.IsActive)return await Bad("Cannot deactivate your own account");
  var email=string.IsNullOrWhiteSpace(request.Email)?null:request.Email.Trim();
  if(email?.Length>254||email is not null&&!System.Net.Mail.MailAddress.TryCreate(email,out _))return await Bad("Invalid email");
  if(actorContext.PlatformAdminId is null){var old=await repository.GetUserAdministrationAsync(company,user,ct);if(old.ViewModel is UserAdministrationInfo current){if(current.Email!=email&&!await auth.HasPermission(actor,company,"AUTH_USERS_UPDATE",ct)||current.IsActive!=request.IsActive&&!await auth.HasPermission(actor,company,"AUTH_USERS_ACTIVATE",ct))return new(403,Message:"Missing user action permission");}}
  return await repository.SaveUserSettingsAsync(company,actor,user,request with{Email=email},version,ct);
 }
 public Task<SecurityResult> ReplaceUserRolesAsync(long company,long actor,long user,UserRolesRequest request,string? version,CancellationToken ct){
  if(string.IsNullOrWhiteSpace(version))return Bad("Reload user roles before saving",428);
  if(request.RoleIds is null||request.RoleIds.Length>100||request.RoleIds.Any(id=>id<=0))return Bad("Invalid roles");
  return repository.ReplaceUserRolesAsync(company,actor,user,request.RoleIds.Distinct().Order().ToArray(),version,ct);
 }
 public async Task<SecurityResult> SaveRoleSettingsAsync(long company,long actor,long role,RoleSettingsRequest request,string? version,CancellationToken ct){
  if(string.IsNullOrWhiteSpace(version))return await Bad("Reload role before saving",428);
  if(string.IsNullOrWhiteSpace(request.Name)||request.Name.Trim().Length>150||request.Permissions is null||request.Permissions.Length>2000||request.Permissions.Any(string.IsNullOrWhiteSpace))return await Bad("Invalid name or permissions");
  request=request with{Permissions=ScreenActions.Expand(request.Permissions)};
  if(actorContext.PlatformAdminId is null){var old=await repository.GetRoleAdministrationAsync(company,role,ct);if(old.ViewModel is RoleAdministrationInfo current){if(current.Name!=request.Name.Trim()&&!await auth.HasPermission(actor,company,"AUTH_ROLES_UPDATE",ct)||current.IsActive!=request.IsActive&&!await auth.HasPermission(actor,company,"AUTH_ROLES_ACTIVATE",ct)||!current.Permissions.Order().SequenceEqual(request.Permissions.Where(p=>!ScreenActions.IsLegacy(p)&&p is not ("OPS_REPORTS_READ" or "FIN_REPORTS_READ" or "FIN_RECONCILIATION_READ")).Order())&&!await auth.HasPermission(actor,company,"AUTH_ROLES_PERMISSIONS",ct))return new(403,Message:"Missing role action permission");}}
  return await repository.SaveRoleSettingsAsync(company,actor,role,request with{Name=request.Name.Trim(),Permissions=request.Permissions.Distinct().Order().ToArray()},version,ct);
 }
 public Task<SecurityResult> ResetUserPasswordAsync(long company,long actor,long user,ResetUserPasswordRequest request,string? version,CancellationToken ct){
  if(actor==user)return Bad("Use change password for your own account");
  if(string.IsNullOrWhiteSpace(version))return Bad("Reload user before password reset",428);
  if(!PasswordService.IsStrong(request.NewPassword))return Bad("Password must be 12-128 characters with uppercase, lowercase, digit and special character");
  return repository.ResetUserPasswordAsync(company,actor,user,PasswordService.Hash(request.NewPassword),version,ct);
 }
}
