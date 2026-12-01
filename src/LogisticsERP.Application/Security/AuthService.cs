using System.Security.Cryptography;
using System.Text;
namespace LogisticsERP.Application.Security;
public sealed class AuthService(IAuthenticationRepository repository,JwtService jwt) {
 static readonly string DummyHash=PasswordService.Hash("DummyPassword1!");
 static byte[] Digest(string raw)=>SHA256.HashData(Encoding.UTF8.GetBytes(raw));
 static string NewRefresh()=>Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));
 public Task<IdentityInfo?> Find(long company,string username,CancellationToken ct)=>repository.GetIdentityAsync(company,username,ct);
 public Task<string[]> Permissions(long userId,CancellationToken ct)=>repository.GetUserPermissionsAsync(userId,ct);
 public async Task<AuthResult> Login(LoginRequest req,string? correlation,CancellationToken ct) {
  if(req.CompanyId<=0||string.IsNullOrWhiteSpace(req.Username)||string.IsNullOrEmpty(req.Password))return new(400,Error:"Invalid request");
  var user=await repository.GetIdentityAsync(req.CompanyId,req.Username,ct);
  if(user is null){PasswordService.Verify(req.Password,DummyHash);return new(401,Error:"Invalid credentials");}
  if(!user.IsActive||user.StatusCode!="ACTIVE"||user.PasswordHash is null)return new(401,Error:"Invalid credentials");
  if(user.LockedUntil>DateTime.UtcNow)return new(429,Error:"Account temporarily locked");
  if(!PasswordService.Verify(req.Password,user.PasswordHash)){await repository.RecordLoginAsync(user.UserId,user.CompanyId,false,correlation,ct);return new(401,Error:"Invalid credentials");}
  var permissions=await repository.GetUserPermissionsAsync(user.UserId,ct);await repository.RecordLoginAsync(user.UserId,user.CompanyId,true,correlation,ct);
  var refresh=NewRefresh();var family=Guid.NewGuid();if(!await repository.AddRefreshTokenAsync(user.UserId,user.CompanyId,user.SecurityStamp??Guid.Empty,family,Digest(refresh),ct))return new(401,Error:"Account or company changed; sign in again");
  return new(200,new(jwt.Create(user,permissions,family),refresh,jwt.AccessMinutes*60));
 }
 public async Task<AuthResult> Refresh(string raw,CancellationToken ct){
  if(string.IsNullOrWhiteSpace(raw)||raw.Length>512)return new(401,Error:"Invalid refresh token");
  var next=NewRefresh();var result=await repository.RotateRefreshTokenAsync(Digest(raw),Digest(next),ct);
  if(result.Status!=200||result.Identity is null)return new(result.Status,Error:result.Message);
  var permissions=await repository.GetUserPermissionsAsync(result.Identity.UserId,ct);
  return new(200,new(jwt.Create(result.Identity,permissions,result.Family),next,jwt.AccessMinutes*60));
 }
 public Task<bool> Logout(long userId,Guid family,string raw,CancellationToken ct)=>string.IsNullOrWhiteSpace(raw)||raw.Length>512?Task.FromResult(false):repository.RevokeSessionAsync(userId,family,Digest(raw),ct);
 public Task<bool> ValidateStamp(long userId,long company,string stamp,Guid family,CancellationToken ct)=>repository.IsSessionActiveAsync(userId,company,Guid.TryParse(stamp,out var value)?value:Guid.Empty,family,ct);
 public Task<bool> HasPermission(long userId,long company,string permission,CancellationToken ct)=>repository.HasPermissionAsync(userId,company,permission,ct);
 public async Task<SecurityResult> ChangePasswordAsync(long userId,long companyId,string username,ChangePasswordRequest req,CancellationToken ct){
  var current=await repository.GetIdentityAsync(companyId,username,ct);
  if(current is null||current.UserId!=userId||!PasswordService.Verify(req.CurrentPassword,current.PasswordHash))return new(400,Message:"Current password invalid");
  if(!PasswordService.IsStrong(req.NewPassword))return new(400,Message:"Password does not meet policy");
  return await repository.ChangePasswordAsync(userId,current.SecurityStamp,PasswordService.Hash(req.NewPassword),ct)?new(204):new(409,Message:"Account changed; sign in again before changing your password");
 }
}

