using System.Data;using LogisticsERP.Application.Tenancy;using LogisticsERP.Application.Security;using LogisticsERP.Data.Entities;using Microsoft.EntityFrameworkCore;
namespace LogisticsERP.Data.Repositories;
public sealed class EfPlatformRepository(IDbContextFactory<LogisticsErpDbContext> factory):IPlatformRepository {
 static readonly string Dummy=PasswordService.Hash("NotAnAccountPassword1!");
 public async Task<PlatformIdentity?> LoginAsync(string username,string password,CancellationToken ct){
  await using var db=await factory.CreateDbContextAsync(ct);await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
  var admin=await db.Set<SecPlatformAdmin>().SingleOrDefaultAsync(a=>a.Username==username,ct);var now=DateTime.UtcNow;
  if(admin is null){PasswordService.Verify(password,Dummy);return null;}
  if(!admin.IsActive||admin.LockedUntil>now)return null;
  if(!PasswordService.Verify(password,admin.PasswordHash)){admin.FailedCount++;if(admin.FailedCount>=5){admin.FailedCount=0;admin.LockedUntil=now.AddMinutes(15);}await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return null;}
  admin.FailedCount=0;admin.LockedUntil=null;db.Add(new SecPlatformAudit{PlatformAdminID=admin.PlatformAdminID,EventCode="PLATFORM_LOGIN",OccurredAt=now});await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return new(admin.PlatformAdminID,admin.Username,admin.SecurityStamp);
 }
 public async Task<bool> ValidateAsync(long id,Guid stamp,CancellationToken ct){await using var db=await factory.CreateDbContextAsync(ct);return await db.Set<SecPlatformAdmin>().AnyAsync(a=>a.PlatformAdminID==id&&a.SecurityStamp==stamp&&a.IsActive&&(a.LockedUntil==null||a.LockedUntil<=DateTime.UtcNow),ct);}
 public async Task LogoutAsync(long id,CancellationToken ct){await using var db=await factory.CreateDbContextAsync(ct);await using var tx=await db.Database.BeginTransactionAsync(ct);await db.Set<SecPlatformAdmin>().Where(a=>a.PlatformAdminID==id).ExecuteUpdateAsync(s=>s.SetProperty(a=>a.SecurityStamp,Guid.NewGuid()),ct);db.Add(new SecPlatformAudit{PlatformAdminID=id,EventCode="PLATFORM_LOGOUT",OccurredAt=DateTime.UtcNow});await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);}
 public async Task BootstrapAsync(string username,string hash,CancellationToken ct){await using var db=await factory.CreateDbContextAsync(ct);await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);if(await db.Set<SecPlatformAdmin>().AnyAsync(ct))throw new InvalidOperationException("A platform administrator already exists; bootstrap does not reset accounts");db.Add(new SecPlatformAdmin{Username=username,PasswordHash=hash,SecurityStamp=Guid.NewGuid(),IsActive=true});await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);}
}
