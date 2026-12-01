using LogisticsERP.Application.Security;
namespace LogisticsERP.Application.Tenancy;
public sealed record TenantProfileRequest(string Name,string Version);
public interface IPlatformTenantAdministrationRepository{
 Task<SecurityResult> GetTenantOverviewAsync(long company,CancellationToken ct);
 Task<SecurityResult> SaveTenantProfileAsync(long company,long platformActor,TenantProfileRequest request,CancellationToken ct);
 Task<object> GetTenantAuditAsync(long company,CancellationToken ct);
}
public sealed class PlatformTenantAdministrationService(IPlatformTenantAdministrationRepository repository,SecurityService security,UserAdministrationService administration,AdministrationActorContext context){
 public Task<SecurityResult> GetTenantOverviewAsync(long company,CancellationToken ct)=>repository.GetTenantOverviewAsync(company,ct);
 public Task<object> GetTenantAuditAsync(long company,CancellationToken ct)=>repository.GetTenantAuditAsync(company,ct);
 public Task<SecurityResult> SaveTenantProfileAsync(long company,long actor,TenantProfileRequest r,CancellationToken ct)=>string.IsNullOrWhiteSpace(r.Name)||r.Name.Length>200?Task.FromResult(new SecurityResult(400,Message:"Invalid company name")):string.IsNullOrWhiteSpace(r.Version)?Task.FromResult(new SecurityResult(428)):repository.SaveTenantProfileAsync(company,actor,r with{Name=r.Name.Trim()},ct);
 public Task<object> Users(long company,CancellationToken ct)=>security.GetAllUsersAsync(company,ct);
 public Task<object> Roles(long company,CancellationToken ct)=>security.GetAllRolesAsync(company,ct);
 public Task<object> Permissions(CancellationToken ct)=>security.GetAllPermissionsAsync(ct);
 public Task<SecurityResult> User(long company,long id,CancellationToken ct)=>administration.GetUserAdministrationAsync(company,id,ct);
 public Task<SecurityResult> Role(long company,long id,CancellationToken ct)=>administration.GetRoleAdministrationAsync(company,id,ct);
 async Task<SecurityResult> Run(long company,long actor,Func<Task<SecurityResult>> action){if((await repository.GetTenantOverviewAsync(company,default)).Status==404)return new(404);context.PlatformAdminId=actor;try{return await action();}finally{context.PlatformAdminId=null;}}
 public Task<SecurityResult> CreateUser(long company,long actor,CreateUserRequest r,CancellationToken ct)=>Run(company,actor,()=>security.CreateUserAsync(company,r,ct));
 public Task<SecurityResult> CreateRole(long company,long actor,CreateRoleRequest r,CancellationToken ct)=>Run(company,actor,()=>security.CreateRoleAsync(company,r,ct));
 public Task<SecurityResult> SaveUser(long company,long actor,long id,UserSettingsRequest r,string? version,CancellationToken ct)=>Run(company,actor,()=>administration.SaveUserSettingsAsync(company,0,id,r,version,ct));
 public Task<SecurityResult> SaveRoles(long company,long actor,long id,UserRolesRequest r,string? version,CancellationToken ct)=>Run(company,actor,()=>administration.ReplaceUserRolesAsync(company,0,id,r,version,ct));
 public Task<SecurityResult> SaveRole(long company,long actor,long id,RoleSettingsRequest r,string? version,CancellationToken ct)=>Run(company,actor,()=>administration.SaveRoleSettingsAsync(company,0,id,r,version,ct));
 public Task<SecurityResult> ResetPassword(long company,long actor,long id,ResetUserPasswordRequest r,string? version,CancellationToken ct)=>Run(company,actor,()=>administration.ResetUserPasswordAsync(company,0,id,r,version,ct));
}
