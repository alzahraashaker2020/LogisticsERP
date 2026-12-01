using System.Data;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using LogisticsERP.Application.Security;
namespace LogisticsERP.Data.Security;
public sealed class UserAdministrationRepository(IDbContextFactory<LogisticsErpDbContext> factory,AdministrationActorContext actorContext):IUserAdministrationRepository {
 async Task<LogisticsErpDbContext> OpenAsync(CancellationToken ct){var db=await factory.CreateDbContextAsync(ct);try{await Database.BranchSqlContext.Open((Microsoft.Data.SqlClient.SqlConnection)db.Database.GetDbConnection(),ct);return db;}catch{await db.DisposeAsync();throw;}}
 static string Version(object value)=>Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(value))));
 static bool Match(string version,string actual)=>version=="\""+actual+"\"";
 static SecurityResult Missing=>new(404,Message:"Record not found in your company");
 static SecurityResult Stale=>new(412,Message:"Record changed; reload before saving");
 static SecurityResult Last=>new(409,Message:"Cannot remove the last active system administrator");
 static async Task<UserAdministrationInfo?> UserAsync(LogisticsErpDbContext db,long company,long id,CancellationToken ct){
  var u=await db.Users.AsNoTracking().SingleOrDefaultAsync(x=>x.UserID==id&&x.CompanyID==company,ct);if(u is null)return null;
  var credential=await db.AuthCredentials.AsNoTracking().Where(x=>x.UserID==id).Select(x=>new{x.SecurityStamp,x.FailedCount,x.LockedUntil}).SingleOrDefaultAsync(ct);
  var roles=await (from ur in db.UserRoles join r in db.Roles on ur.RoleID equals r.RoleID where ur.UserID==id&&r.CompanyID==company orderby ur.RoleID select ur.RoleID).ToArrayAsync(ct);
  var permissions=await (from ur in db.UserRoles join r in db.Roles on ur.RoleID equals r.RoleID join rp in db.RolePermissions on r.RoleID equals rp.RoleID join p in db.Permissions on rp.PermissionID equals p.PermissionID where ur.UserID==id&&r.CompanyID==company&&r.IsActive&&rp.IsActive&&p.IsActive select p.PermissionCode).Distinct().OrderBy(x=>x).ToArrayAsync(ct);
  return new(id,u.Username,u.Email,u.IsActive,u.StatusCode,roles,permissions,Version(new{company,id,u.Username,u.Email,u.IsActive,u.StatusCode,roles,permissions,credential}));
 }
 static async Task<RoleAdministrationInfo?> RoleAsync(LogisticsErpDbContext db,long company,long id,CancellationToken ct){
  var r=await db.Roles.AsNoTracking().SingleOrDefaultAsync(x=>x.RoleID==id&&x.CompanyID==company,ct);if(r is null)return null;
  var permissions=await (from rp in db.RolePermissions join p in db.Permissions on rp.PermissionID equals p.PermissionID where rp.RoleID==id&&rp.IsActive&&p.IsActive orderby p.PermissionCode select p.PermissionCode).ToArrayAsync(ct);
  permissions=permissions.Where(p=>!ScreenActions.IsLegacy(p)&&p is not ("OPS_REPORTS_READ" or "FIN_REPORTS_READ" or "FIN_RECONCILIATION_READ")).ToArray();
  return new(id,r.RoleCode,r.Name,r.IsActive,permissions,Version(new{company,id,r.RoleCode,r.Name,r.IsActive,permissions}));
 }
 async Task AuditAsync(LogisticsErpDbContext db,long company,long actor,long target,string code,string before,string after,CancellationToken ct){
  if(actorContext.PlatformAdminId is long platform)db.Add(new LogisticsERP.Data.Entities.SecPlatformAudit{PlatformAdminID=platform,CompanyID=company,EventCode=code,OccurredAt=DateTime.UtcNow,Details=JsonSerializer.Serialize(new{targetId=target,beforeVersion=before,afterVersion=after})});
  else db.SecurityEvents.Add(new(){CompanyID=company,UserID=actor,EventCode=code,Details=JsonSerializer.Serialize(new{targetId=target,beforeVersion=before,afterVersion=after})});await db.SaveChangesAsync(ct);
 }
 public async Task<SecurityResult> GetUserAdministrationAsync(long company,long user,CancellationToken ct){await using var db=await OpenAsync(ct);var value=await UserAsync(db,company,user,ct);return value is null?Missing:new(200,value);}
 public async Task<SecurityResult> GetRoleAdministrationAsync(long company,long role,CancellationToken ct){await using var db=await OpenAsync(ct);var value=await RoleAsync(db,company,role,ct);return value is null?Missing:new(200,value);}
 public async Task<SecurityResult> SaveUserSettingsAsync(long company,long actor,long user,UserSettingsRequest req,string tag,CancellationToken ct){
  await using var db=await OpenAsync(ct);await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);await AdministratorGuard.LockCompanyAsync(db,company,ct);
  var old=await UserAsync(db,company,user,ct);if(old is null)return Missing;if(!Match(tag,old.Version))return Stale;
  if(old.Email==req.Email&&old.IsActive==req.IsActive)return new(200,old);
  var had=await AdministratorGuard.HasAdministratorAsync(db,company,ct);
  await db.Users.Where(x=>x.UserID==user&&x.CompanyID==company).ExecuteUpdateAsync(s=>s.SetProperty(x=>x.Email,req.Email).SetProperty(x=>x.IsActive,req.IsActive).SetProperty(x=>x.StatusCode,req.IsActive?"ACTIVE":"INACTIVE"),ct);
  if(had&&!await AdministratorGuard.HasAdministratorAsync(db,company,ct))return Last;
  await AdministratorGuard.RevokeAsync(db,user,ct);var value=(await UserAsync(db,company,user,ct))!;
  await AuditAsync(db,company,actor,user,"ADMIN_USER_SETTINGS",old.Version,value.Version,ct);await tx.CommitAsync(ct);return new(200,value);
 }
 public async Task<SecurityResult> ReplaceUserRolesAsync(long company,long actor,long user,long[] roles,string tag,CancellationToken ct){
  await using var db=await OpenAsync(ct);await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);await AdministratorGuard.LockCompanyAsync(db,company,ct);
  var old=await UserAsync(db,company,user,ct);if(old is null)return Missing;if(!Match(tag,old.Version))return Stale;
  if(old.RoleIds.SequenceEqual(roles))return new(200,old);
  var available=await db.Roles.Where(x=>x.CompanyID==company&&roles.Contains(x.RoleID)).Select(x=>new{x.RoleID,x.IsActive}).ToListAsync(ct);
  if(available.Count!=roles.Length||available.Any(x=>!x.IsActive&&!old.RoleIds.Contains(x.RoleID)))return new(400,Message:"Unknown or inactive role");
  var had=await AdministratorGuard.HasAdministratorAsync(db,company,ct);
  await db.UserRoles.Where(x=>x.UserID==user&&!roles.Contains(x.RoleID)).ExecuteDeleteAsync(ct);
  foreach(var role in roles.Except(old.RoleIds))db.UserRoles.Add(new(){UserID=user,RoleID=role});await db.SaveChangesAsync(ct);
  if(had&&!await AdministratorGuard.HasAdministratorAsync(db,company,ct))return Last;
  await AdministratorGuard.RevokeAsync(db,user,ct);var value=(await UserAsync(db,company,user,ct))!;
  await AuditAsync(db,company,actor,user,"ADMIN_USER_ROLES_REPLACED",old.Version,value.Version,ct);await tx.CommitAsync(ct);return new(200,value);
 }
 public async Task<SecurityResult> SaveRoleSettingsAsync(long company,long actor,long role,RoleSettingsRequest req,string tag,CancellationToken ct){
  await using var db=await OpenAsync(ct);await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);await AdministratorGuard.LockCompanyAsync(db,company,ct);
  var old=await RoleAsync(db,company,role,ct);if(old is null)return Missing;if(!Match(tag,old.Version))return Stale;
  if(old.Name==req.Name&&old.IsActive==req.IsActive&&old.Permissions.SequenceEqual(req.Permissions))return new(200,old);
  var ids=await db.Permissions.Where(x=>x.IsActive&&req.Permissions.Contains(x.PermissionCode)).Select(x=>x.PermissionID).ToArrayAsync(ct);if(ids.Length!=req.Permissions.Length)return new(400,Message:"Unknown permission");
  var had=await AdministratorGuard.HasAdministratorAsync(db,company,ct);
  await db.Roles.Where(x=>x.RoleID==role&&x.CompanyID==company).ExecuteUpdateAsync(s=>s.SetProperty(x=>x.Name,req.Name).SetProperty(x=>x.IsActive,req.IsActive),ct);
  await db.RolePermissions.Where(x=>x.RoleID==role).ExecuteUpdateAsync(s=>s.SetProperty(x=>x.IsActive,false),ct);
  var existing=await db.RolePermissions.Where(x=>x.RoleID==role).ToListAsync(ct);foreach(var id in ids){var entry=existing.SingleOrDefault(x=>x.PermissionID==id);if(entry is null)db.RolePermissions.Add(new(){RoleID=role,PermissionID=id,IsActive=true});else entry.IsActive=true;}await db.SaveChangesAsync(ct);
  if(had&&!await AdministratorGuard.HasAdministratorAsync(db,company,ct))return Last;
  var users=await db.UserRoles.Where(x=>x.RoleID==role).Select(x=>x.UserID).ToArrayAsync(ct);foreach(var id in users)await AdministratorGuard.RevokeAsync(db,id,ct);
  var value=(await RoleAsync(db,company,role,ct))!;await AuditAsync(db,company,actor,role,"ADMIN_ROLE_SETTINGS",old.Version,value.Version,ct);await tx.CommitAsync(ct);return new(200,value with{CurrentSessionRevoked=users.Contains(actor)});
 }
 public async Task<SecurityResult> ResetUserPasswordAsync(long company,long actor,long user,string hash,string tag,CancellationToken ct){
  await using var db=await OpenAsync(ct);await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);await AdministratorGuard.LockCompanyAsync(db,company,ct);
  var old=await UserAsync(db,company,user,ct);if(old is null)return Missing;if(!Match(tag,old.Version))return Stale;
  if(!await db.AuthCredentials.AnyAsync(x=>x.UserID==user,ct))db.AuthCredentials.Add(new(){UserID=user,PasswordHash=hash,PasswordChangedAt=DateTime.UtcNow});
  else await db.AuthCredentials.Where(x=>x.UserID==user).ExecuteUpdateAsync(s=>s.SetProperty(x=>x.PasswordHash,hash).SetProperty(x=>x.PasswordChangedAt,DateTime.UtcNow).SetProperty(x=>x.FailedCount,0).SetProperty(x=>x.LockedUntil,(DateTime?)null),ct);
  await db.SaveChangesAsync(ct);await AdministratorGuard.RevokeAsync(db,user,ct);var value=(await UserAsync(db,company,user,ct))!;
  await AuditAsync(db,company,actor,user,"ADMIN_PASSWORD_RESET",old.Version,value.Version,ct);await tx.CommitAsync(ct);return new(200,value);
 }
}
