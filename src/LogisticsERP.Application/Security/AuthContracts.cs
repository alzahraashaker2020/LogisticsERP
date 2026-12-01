namespace LogisticsERP.Application.Security;
public sealed record LoginRequest(long CompanyId,string Username,string Password);
public sealed record RefreshRequest(string RefreshToken);
public sealed record LogoutRequest(string RefreshToken);
public sealed record CreateUserRequest(long CompanyId,string Username,string? Email,string Password);
public sealed record SetUserActiveRequest(bool IsActive);
public sealed record CreateRoleRequest(long CompanyId,string RoleCode,string Name);
public sealed record SetRolePermissionsRequest(string[] Permissions);
public sealed record AssignRoleRequest(long RoleId);
public sealed record ChangePasswordRequest(string CurrentPassword,string NewPassword);
public sealed record AuthTokens(string AccessToken,string RefreshToken,int ExpiresInSeconds);
public sealed record IdentityInfo(long UserId,long CompanyId,string Username,bool IsActive,string StatusCode,string? PasswordHash,int FailedCount,DateTime? LockedUntil,Guid? SecurityStamp);
public sealed record AuthResult(int Status,AuthTokens? Tokens=null,string? Error=null);

