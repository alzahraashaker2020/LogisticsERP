namespace LogisticsERP.Application.Security;
public sealed record RefreshIdentityResult(int Status,IdentityInfo? Identity=null,Guid Family=default,string? Message=null);
public interface IAuthenticationRepository {
 Task<IdentityInfo?> GetIdentityAsync(long companyId,string username,CancellationToken ct);
 Task<string[]> GetUserPermissionsAsync(long userId,CancellationToken ct);
 Task RecordLoginAsync(long userId,long companyId,bool success,string? correlationId,CancellationToken ct);
 Task<bool> AddRefreshTokenAsync(long userId,long companyId,Guid expectedStamp,Guid family,byte[] hash,CancellationToken ct);
 Task<RefreshIdentityResult> RotateRefreshTokenAsync(byte[] currentHash,byte[] nextHash,CancellationToken ct);
 Task<bool> RevokeSessionAsync(long userId,Guid family,byte[] hash,CancellationToken ct);
 Task<bool> IsSessionActiveAsync(long userId,long companyId,Guid stamp,Guid family,CancellationToken ct);
 Task<bool> HasPermissionAsync(long userId,long companyId,string permission,CancellationToken ct);
 Task<bool> ChangePasswordAsync(long userId,Guid? stamp,string passwordHash,CancellationToken ct);
}

