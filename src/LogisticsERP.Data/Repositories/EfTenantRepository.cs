using System.Data;
using LogisticsERP.Application.Tenancy;using LogisticsERP.Application.Security;using LogisticsERP.Data.Entities;using Microsoft.EntityFrameworkCore;
namespace LogisticsERP.Data.Repositories;
public sealed class EfTenantRepository(IDbContextFactory<LogisticsErpDbContext> factory):ITenantRepository {
 static string Version(CoreCompany c)=>Convert.ToBase64String(c.SaaSVersion);
 static TenantView View(CoreCompany c)=>new(c.CompanyID,c.CompanyCode,c.Name,c.IsActive,Version(c));
 async Task<LogisticsErpDbContext> Open(CancellationToken ct){var db=await factory.CreateDbContextAsync(ct);try{await Database.BranchSqlContext.Open((Microsoft.Data.SqlClient.SqlConnection)db.Database.GetDbConnection(),ct);return db;}catch{await db.DisposeAsync();throw;}}
 public async Task<TenantPage> GetAllTenantsAsync(int page,int pageSize,string? search,CancellationToken ct){await using var db=await Open(ct);var q=db.Companies.AsNoTracking().Where(c=>search==null||search==""||c.Name.Contains(search)||c.CompanyCode.Contains(search));var total=await q.CountAsync(ct);var rows=await q.OrderByDescending(c=>c.CompanyID).Skip((page-1)*pageSize).Take(pageSize).ToArrayAsync(ct);return new(rows.Select(View).ToArray(),total,page,pageSize);}
 public async Task<SecurityResult> CreateTenantAsync(long actor,TenantCreateRequest r,string hash,CancellationToken ct){
  await using var db=await Open(ct);await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
  if(await db.Companies.AnyAsync(c=>c.CompanyCode==r.Code,ct))return new(409,Message:"Company code already exists");
  var co=new CoreCompany{CompanyCode=r.Code,Name=r.Name,IsActive=true};db.Add(co);await db.SaveChangesAsync(ct);
  var user=new SecAppUser{CompanyID=co.CompanyID,Username=r.AdminUsername,Email=r.AdminEmail,IsActive=true,StatusCode="ACTIVE"};var role=new SecRole{CompanyID=co.CompanyID,RoleCode="SYSTEM_ADMIN",Name="Company Administrator",IsActive=true};db.AddRange(user,role);await db.SaveChangesAsync(ct);
  db.AuthCredentials.Add(new(){UserID=user.UserID,PasswordHash=hash});db.UserRoles.Add(new(){UserID=user.UserID,RoleID=role.RoleID});
  foreach(var id in await db.Permissions.Where(p=>p.IsActive&&!p.PermissionCode.StartsWith("PLATFORM_")).Select(p=>p.PermissionID).ToArrayAsync(ct))db.RolePermissions.Add(new(){RoleID=role.RoleID,PermissionID=id,IsActive=true});
  db.Add(new CoreCompanyBranding{CompanyID=co.CompanyID,DisplayName=co.Name});
  db.Add(new SecPlatformAudit{PlatformAdminID=actor,CompanyID=co.CompanyID,EventCode="TENANT_CREATED",OccurredAt=DateTime.UtcNow});await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return new(201,View(co));
 }
 public async Task<SecurityResult> SetTenantStateAsync(long actor,long tenant,TenantStateRequest r,CancellationToken ct){
  await using var db=await Open(ct);await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
  var co=await db.Companies.SingleOrDefaultAsync(x=>x.CompanyID==tenant,ct);if(co is null)return new(404);if(Version(co)!=r.Version.Trim('"'))return new(412,Message:"Company changed; reload before saving");
  if(co.IsActive==r.IsActive)return new(200,View(co));co.IsActive=r.IsActive;
  // Both suspend and resume invalidate old credentials' stamps. Resume never resurrects a session.
  var users=db.Users.Where(u=>u.CompanyID==tenant).Select(u=>u.UserID);var now=DateTime.UtcNow;var stamp=Guid.NewGuid();
  await db.AuthCredentials.Where(a=>users.Contains(a.UserID)).ExecuteUpdateAsync(s=>s.SetProperty(a=>a.SecurityStamp,stamp),ct);
  await db.RefreshTokens.Where(t=>users.Contains(t.UserID)&&t.RevokedAt==null).ExecuteUpdateAsync(s=>s.SetProperty(t=>t.RevokedAt,now),ct);
  db.Add(new SecPlatformAudit{PlatformAdminID=actor,CompanyID=tenant,EventCode=r.IsActive?"TENANT_RESUMED":"TENANT_SUSPENDED",OccurredAt=now});await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return new(200,View(co));
 }
 static BrandingView Brand(CoreCompanyBranding r)=>new(r.DisplayName,r.Address,r.Phone,r.Email,r.Website,r.TaxNumber,r.LogoDataUrl,Convert.ToBase64String(r.RowVersion));
 public async Task<BrandingView> GetBrandingAsync(long company,CancellationToken ct){await using var db=await Open(ct);var row=await db.Set<CoreCompanyBranding>().AsNoTracking().SingleOrDefaultAsync(x=>x.CompanyID==company,ct);if(row is not null)return Brand(row);var name=await db.Companies.Where(x=>x.CompanyID==company&&x.IsActive).Select(x=>x.Name).SingleOrDefaultAsync(ct)??throw new UnauthorizedAccessException();return new(name,null,null,null,null,null,null,"NEW");}
 public async Task<SecurityResult> SaveBrandingAsync(long company,long actor,BrandingRequest r,string version,CancellationToken ct){
  await using var db=await Open(ct);await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
  if(!await db.Companies.AnyAsync(x=>x.CompanyID==company&&x.IsActive,ct))return new(403);
  var row=await db.Set<CoreCompanyBranding>().SingleOrDefaultAsync(x=>x.CompanyID==company,ct);
  if((row is null?"NEW":Convert.ToBase64String(row.RowVersion))!=version.Trim('"'))return new(412,Message:"Company branding changed; reload before saving");
  if(row is null){row=new(){CompanyID=company};db.Add(row);}row.DisplayName=r.DisplayName;row.Address=r.Address;row.Phone=r.Phone;row.Email=r.Email;row.Website=r.Website;row.TaxNumber=r.TaxNumber;row.LogoDataUrl=r.LogoDataUrl;
  db.SecurityEvents.Add(new(){CompanyID=company,UserID=actor,EventCode="COMPANY_BRANDING_CHANGED"});await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return new(200,Brand(row));
 }
}
