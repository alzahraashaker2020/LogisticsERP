namespace LogisticsERP.Application.Security;
public sealed record SecurityResult(int Status,object? ViewModel=null,string? Message=null);
public interface ISecurityRepository {
 Task<object> GetAllUsersAsync(long companyId,CancellationToken ct);
 Task<SecurityResult> CreateUserAsync(CreateUserRequest req,string passwordHash,CancellationToken ct);
 Task<SecurityResult> SetUserActiveAsync(long companyId,long userId,bool active,CancellationToken ct);
 Task<object> GetAllRolesAsync(long companyId,CancellationToken ct);
 Task<object> GetAllPermissionsAsync(CancellationToken ct);
 Task<SecurityResult> CreateRoleAsync(CreateRoleRequest req,CancellationToken ct);
 Task<SecurityResult> SetRolePermissionsAsync(long companyId,long roleId,string[] permissions,CancellationToken ct);
 Task<SecurityResult> AssignUserRoleAsync(long companyId,long userId,long roleId,CancellationToken ct);
 Task<object> GetSecurityAuditAsync(long companyId,CancellationToken ct);
 Task BootstrapAdministratorAsync(long userId,string passwordHash,CancellationToken ct);
}
public sealed class SecurityService(ISecurityRepository repository) {
 public Task<object> GetAllUsersAsync(long companyId,CancellationToken ct)=>repository.GetAllUsersAsync(companyId,ct);
 public Task<object> GetAllRolesAsync(long companyId,CancellationToken ct)=>repository.GetAllRolesAsync(companyId,ct);
 public Task<object> GetAllPermissionsAsync(CancellationToken ct)=>repository.GetAllPermissionsAsync(ct);
 public Task<object> GetSecurityAuditAsync(long companyId,CancellationToken ct)=>repository.GetSecurityAuditAsync(companyId,ct);
 public Task<SecurityResult> CreateUserAsync(long companyId,CreateUserRequest req,CancellationToken ct){
  if(req.CompanyId!=companyId)return Task.FromResult(new SecurityResult(403));
  if(string.IsNullOrWhiteSpace(req.Username)||req.Username.Trim().Length>100||req.Email?.Length>254||(!string.IsNullOrWhiteSpace(req.Email)&&!System.Net.Mail.MailAddress.TryCreate(req.Email,out _))||!PasswordService.IsStrong(req.Password))return Task.FromResult(new SecurityResult(400,Message:"Invalid username, email or password policy"));
  return repository.CreateUserAsync(req with{Username=req.Username.Trim(),Email=string.IsNullOrWhiteSpace(req.Email)?null:req.Email.Trim()},PasswordService.Hash(req.Password),ct);
 }
 public Task<SecurityResult> SetUserActiveAsync(long companyId,long actorId,long userId,SetUserActiveRequest req,CancellationToken ct)=>actorId==userId&&!req.IsActive?Task.FromResult(new SecurityResult(400,Message:"Cannot deactivate your own account")):repository.SetUserActiveAsync(companyId,userId,req.IsActive,ct);
 public Task<SecurityResult> CreateRoleAsync(long companyId,CreateRoleRequest req,CancellationToken ct)=>req.CompanyId!=companyId?Task.FromResult(new SecurityResult(403)):string.IsNullOrWhiteSpace(req.RoleCode)||req.RoleCode.Length>50||string.IsNullOrWhiteSpace(req.Name)||req.Name.Length>150?Task.FromResult(new SecurityResult(400)):repository.CreateRoleAsync(req with{RoleCode=req.RoleCode.Trim(),Name=req.Name.Trim()},ct);
 public Task<SecurityResult> SetRolePermissionsAsync(long companyId,long id,SetRolePermissionsRequest req,CancellationToken ct)=>req.Permissions is null||req.Permissions.Length>2000||req.Permissions.Any(string.IsNullOrWhiteSpace)?Task.FromResult(new SecurityResult(400)):repository.SetRolePermissionsAsync(companyId,id,ScreenActions.Expand(req.Permissions),ct);
 public Task<SecurityResult> AssignUserRoleAsync(long companyId,long id,AssignRoleRequest req,CancellationToken ct)=>repository.AssignUserRoleAsync(companyId,id,req.RoleId,ct);
 public Task BootstrapAdministratorAsync(long userId,string password,CancellationToken ct){if(userId<=0||!PasswordService.IsStrong(password))throw new InvalidOperationException("Invalid user or password policy");return repository.BootstrapAdministratorAsync(userId,PasswordService.Hash(password),ct);}
}


