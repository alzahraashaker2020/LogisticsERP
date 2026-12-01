using System.Buffers.Binary;
using System.Text.RegularExpressions;
using LogisticsERP.Application.Security;
namespace LogisticsERP.Application.Tenancy;

public sealed record TenantCreateRequest(string Code,string Name,string AdminUsername,string AdminPassword,string? AdminEmail);
public sealed record TenantStateRequest(bool IsActive,string Version);
public sealed record TenantView(long CompanyId,string Code,string Name,bool IsActive,string Version);
public sealed record TenantPage(TenantView[] Items,int TotalCount,int Page,int PageSize);
public sealed record BrandingRequest(string DisplayName,string? Address,string? Phone,string? Email,string? Website,string? TaxNumber,string? LogoDataUrl);
public sealed record BrandingView(string DisplayName,string? Address,string? Phone,string? Email,string? Website,string? TaxNumber,string? LogoDataUrl,string Version);
public interface ITenantRepository {
 Task<TenantPage> GetAllTenantsAsync(int page,int pageSize,string? search,CancellationToken ct);
 Task<SecurityResult> CreateTenantAsync(long actor,TenantCreateRequest request,string passwordHash,CancellationToken ct);
 Task<SecurityResult> SetTenantStateAsync(long actor,long tenant,TenantStateRequest request,CancellationToken ct);
 Task<BrandingView> GetBrandingAsync(long company,CancellationToken ct);
 Task<SecurityResult> SaveBrandingAsync(long company,long actor,BrandingRequest request,string version,CancellationToken ct);
}
public sealed class TenantService(ITenantRepository repository) {
 public Task<TenantPage> GetAllTenantsAsync(int page,int pageSize,string? search,CancellationToken ct)=>repository.GetAllTenantsAsync(Math.Clamp(page,1,1000000),Math.Clamp(pageSize,1,100),search?.Trim()[..Math.Min(search.Trim().Length,200)],ct);
 public Task<SecurityResult> CreateTenantAsync(long actor,TenantCreateRequest r,CancellationToken ct){
  if(!Regex.IsMatch(r.Code??"",@"^[A-Za-z0-9][A-Za-z0-9_-]{0,29}$")||string.IsNullOrWhiteSpace(r.Name)||r.Name.Length>200||!Regex.IsMatch(r.AdminUsername??"",@"^[A-Za-z0-9][A-Za-z0-9._-]{2,79}$")||!PasswordService.IsStrong(r.AdminPassword)||r.AdminEmail is not null&&(r.AdminEmail.Length>254||!System.Net.Mail.MailAddress.TryCreate(r.AdminEmail,out _)))return Task.FromResult(new SecurityResult(400,Message:"Invalid company code, name or administrator details"));
  return repository.CreateTenantAsync(actor,r with{Code=r.Code!.Trim().ToUpperInvariant(),Name=r.Name.Trim(),AdminUsername=r.AdminUsername!.Trim(),AdminPassword=""},PasswordService.Hash(r.AdminPassword),ct);
 }
 public Task<SecurityResult> SetTenantStateAsync(long actor,long company,TenantStateRequest r,CancellationToken ct)=>string.IsNullOrWhiteSpace(r.Version)?Task.FromResult(new SecurityResult(428,Message:"Reload company before changing status")):repository.SetTenantStateAsync(actor,company,r,ct);
 public Task<BrandingView> GetBrandingAsync(long company,CancellationToken ct)=>repository.GetBrandingAsync(company,ct);
 public Task<SecurityResult> SaveBrandingAsync(long company,long actor,BrandingRequest r,string? version,CancellationToken ct){
  if(string.IsNullOrWhiteSpace(version))return Task.FromResult(new SecurityResult(428,Message:"Reload branding before saving"));
  var error=ValidateBranding(r);if(error is not null)return Task.FromResult(new SecurityResult(400,Message:error));
  static string? Clean(string? x)=>string.IsNullOrWhiteSpace(x)?null:x.Trim();
  return repository.SaveBrandingAsync(company,actor,r with{DisplayName=r.DisplayName.Trim(),Address=Clean(r.Address),Phone=Clean(r.Phone),Email=Clean(r.Email),Website=Clean(r.Website),TaxNumber=Clean(r.TaxNumber)},version,ct);
 }
 public static string? ValidateBranding(BrandingRequest r){
  if(string.IsNullOrWhiteSpace(r.DisplayName)||r.DisplayName.Length>200||r.Address?.Length>500||r.Phone?.Length>60||r.Email?.Length>254||r.Website?.Length>254||r.TaxNumber?.Length>80)return "Invalid company print details";
  if(!string.IsNullOrWhiteSpace(r.Email)&&!System.Net.Mail.MailAddress.TryCreate(r.Email,out _))return "Invalid company email";
  if(!string.IsNullOrWhiteSpace(r.Website)&&(!Uri.TryCreate(r.Website,UriKind.Absolute,out var uri)||uri.Scheme is not ("https" or "http")))return "Website must use http or https";
  if(r.LogoDataUrl is null)return null;
  if(!r.LogoDataUrl.StartsWith("data:image/png;base64,",StringComparison.Ordinal)||r.LogoDataUrl.Length>700000)return "Logo must be a PNG image up to 512 KB";
  try{
   var bytes=Convert.FromBase64String(r.LogoDataUrl[22..]);
   if(bytes.Length is <45 or >524288||!bytes.AsSpan(0,8).SequenceEqual(new byte[]{137,80,78,71,13,10,26,10}))return "Invalid PNG logo";
   bool header=false,data=false,end=false;
   for(int i=8;i<bytes.Length;){
    if(i+12>bytes.Length)return "Invalid PNG structure";
    var n=BinaryPrimitives.ReadUInt32BigEndian(bytes.AsSpan(i,4));if(n>524288||i+12L+n>bytes.Length)return "Invalid PNG structure";
    int count=(int)n;var kind=System.Text.Encoding.ASCII.GetString(bytes,i+4,4);
    uint crc=0xffffffff;for(int j=i+4;j<i+8+count;j++){crc^=bytes[j];for(int k=0;k<8;k++)crc=(crc>>1)^((crc&1)!=0?0xedb88320u:0);}crc^=0xffffffff;
    if(crc!=BinaryPrimitives.ReadUInt32BigEndian(bytes.AsSpan(i+8+count,4)))return "Damaged PNG logo";
    if(!header){if(kind!="IHDR"||count!=13)return "Invalid PNG header";var w=BinaryPrimitives.ReadUInt32BigEndian(bytes.AsSpan(i+8,4));var h=BinaryPrimitives.ReadUInt32BigEndian(bytes.AsSpan(i+12,4));if(w is <1 or >2048||h is <1 or >2048)return "Logo dimensions must not exceed 2048 pixels";header=true;}
    if(kind=="IDAT")data=true;
    i+=count+12;if(kind=="IEND"){if(count!=0||i!=bytes.Length)return "Invalid PNG end";end=true;break;}
   }
   return header&&data&&end?null:"Incomplete PNG logo";
  }catch(FormatException){return "Invalid PNG encoding";}
 }
}
