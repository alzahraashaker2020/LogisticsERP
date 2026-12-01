using LogisticsERP.Application.Security;
namespace LogisticsERP.Application.Tenancy;
public sealed record PlatformLoginRequest(string Username,string Password);
public sealed record PlatformIdentity(long Id,string Username,Guid Stamp);
public interface IPlatformRepository {
 Task<PlatformIdentity?> LoginAsync(string username,string password,CancellationToken ct);
 Task<bool> ValidateAsync(long id,Guid stamp,CancellationToken ct);
 Task LogoutAsync(long id,CancellationToken ct);
 Task BootstrapAsync(string username,string hash,CancellationToken ct);
}
public sealed class PlatformService(IPlatformRepository repository){
 public Task<PlatformIdentity?> LoginAsync(PlatformLoginRequest r,CancellationToken ct)=>string.IsNullOrWhiteSpace(r.Username)||r.Username.Length>80||string.IsNullOrEmpty(r.Password)||r.Password.Length>128?Task.FromResult<PlatformIdentity?>(null):repository.LoginAsync(r.Username.Trim(),r.Password,ct);
 public Task<bool> ValidateAsync(long id,Guid stamp,CancellationToken ct)=>repository.ValidateAsync(id,stamp,ct);
 public Task LogoutAsync(long id,CancellationToken ct)=>repository.LogoutAsync(id,ct);
 public Task BootstrapAsync(string username,string password,CancellationToken ct){if(string.IsNullOrWhiteSpace(username)||username.Length>80||!PasswordService.IsStrong(password))throw new ArgumentException("Configure a valid platform administrator name and strong password");return repository.BootstrapAsync(username.Trim(),PasswordService.Hash(password),ct);}
}
