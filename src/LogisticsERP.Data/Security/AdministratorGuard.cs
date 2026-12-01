using Microsoft.EntityFrameworkCore;
namespace LogisticsERP.Data.Security;
internal static class AdministratorGuard {
 public static readonly string[] Required=["BRANCH_ALL_ACCESS","AUTH_USERS_READ","AUTH_ROLES_READ","AUTH_USERS_CREATE","AUTH_USERS_UPDATE","AUTH_USERS_ACTIVATE","AUTH_USERS_RESET_PASSWORD","AUTH_ROLES_CREATE","AUTH_ROLES_UPDATE","AUTH_ROLES_ACTIVATE","AUTH_ROLES_PERMISSIONS","AUTH_USER_ROLES_MANAGE"];
 public static async Task LockCompanyAsync(LogisticsErpDbContext db,long company,CancellationToken ct){
  await db.Companies.FromSqlInterpolated($"SELECT * FROM core.Company WITH(UPDLOCK,HOLDLOCK) WHERE CompanyID={company}").AsNoTracking().SingleOrDefaultAsync(ct);
 }
 public static Task<bool> HasAdministratorAsync(LogisticsErpDbContext db,long company,CancellationToken ct)=>db.Users.AnyAsync(u=>u.CompanyID==company&&u.IsActive&&u.StatusCode=="ACTIVE"&&db.AuthCredentials.Any(a=>a.UserID==u.UserID)&&!db.SecApiUserPartyAccesss.Any(p=>p.UserID==u.UserID)&&
  (from ur in db.UserRoles join r in db.Roles on ur.RoleID equals r.RoleID join rp in db.RolePermissions on r.RoleID equals rp.RoleID join p in db.Permissions on rp.PermissionID equals p.PermissionID
   where ur.UserID==u.UserID&&r.CompanyID==company&&r.IsActive&&rp.IsActive&&p.IsActive&&Required.Contains(p.PermissionCode) select p.PermissionCode).Distinct().Count()==Required.Length,ct);
 public static async Task RevokeAsync(LogisticsErpDbContext db,long user,CancellationToken ct){var stamp=Guid.NewGuid();var now=DateTime.UtcNow;
  await db.AuthCredentials.Where(a=>a.UserID==user).ExecuteUpdateAsync(s=>s.SetProperty(a=>a.SecurityStamp,stamp),ct);
  await db.RefreshTokens.Where(t=>t.UserID==user&&t.RevokedAt==null).ExecuteUpdateAsync(s=>s.SetProperty(t=>t.RevokedAt,now),ct);
 }
}
