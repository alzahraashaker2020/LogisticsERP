using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.Tokens;
namespace LogisticsERP.Application.Security;
public sealed class JwtService(IConfiguration config)
{
 public string Issuer=>config["Jwt:Issuer"]??"LogisticsERP";
 public string Audience=>config["Jwt:Audience"]??"LogisticsERP.Api";
 public int AccessMinutes=>15;
 public SymmetricSecurityKey Key {get{
  var raw=config["Jwt:SigningKey"]??throw new InvalidOperationException("Missing Jwt:SigningKey in user-secrets (32+ random characters)");
  if(Encoding.UTF8.GetByteCount(raw)<32)throw new InvalidOperationException("Jwt:SigningKey must be at least 32 bytes");
  return new SymmetricSecurityKey(Encoding.UTF8.GetBytes(raw));
 }}
 public string Create(IdentityInfo user,IReadOnlyCollection<string> permissions,Guid family)
 {
  var claims=new List<Claim>{new(JwtRegisteredClaimNames.Sub,user.UserId.ToString()),new("company_id",user.CompanyId.ToString()),new("username",user.Username),new("security_stamp",user.SecurityStamp?.ToString()??""),new("session_id",family.ToString()),new(JwtRegisteredClaimNames.Jti,Guid.NewGuid().ToString())};
  claims.AddRange(permissions.Select(p=>new Claim("permission",p)));
  var token=new JwtSecurityToken(Issuer,Audience,claims,expires:DateTime.UtcNow.AddMinutes(AccessMinutes),signingCredentials:new SigningCredentials(Key,SecurityAlgorithms.HmacSha256));
  return new JwtSecurityTokenHandler().WriteToken(token);
 }
}

