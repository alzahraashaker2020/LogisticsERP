using System.IdentityModel.Tokens.Jwt;using System.Security.Claims;using System.Security.Cryptography;using System.Text;using LogisticsERP.Application.Security;using LogisticsERP.Application.Tenancy;using Microsoft.IdentityModel.Tokens;
namespace LogisticsERP.Api.Security;
public sealed class PlatformTokens(JwtService jwt){
 public SymmetricSecurityKey Key=>new(HMACSHA256.HashData(jwt.Key.Key,Encoding.UTF8.GetBytes("LogisticsERP.Platform.SeparateSigningKey.v1")));
 public const string Audience="LogisticsERP.Platform";
 public string Create(PlatformIdentity u)=>new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(issuer:jwt.Issuer,audience:Audience,claims:[new("platform_sub",u.Id.ToString()),new("platform_stamp",u.Stamp.ToString()),new("platform_admin","true"),new("username",u.Username),new("jti",Guid.NewGuid().ToString())],expires:DateTime.UtcNow.AddMinutes(15),signingCredentials:new(Key,SecurityAlgorithms.HmacSha256)));
}
