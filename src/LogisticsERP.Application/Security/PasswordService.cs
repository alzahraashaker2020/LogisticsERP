using System.Security.Cryptography;
namespace LogisticsERP.Application.Security;
public static class PasswordService
{
 const int Iterations=210_000;
 public static string Hash(string password)
 {
  if(!IsStrong(password)) throw new ArgumentException("Password must be 12-128 characters and contain upper, lower, digit and special character.");
  var salt=RandomNumberGenerator.GetBytes(16);
  var hash=Rfc2898DeriveBytes.Pbkdf2(password,salt,Iterations,HashAlgorithmName.SHA256,32);
  return $"PBKDF2-SHA256${Iterations}${Convert.ToBase64String(salt)}${Convert.ToBase64String(hash)}";
 }
 public static bool IsStrong(string? value)=>value is {Length:>=12 and <=128} && value.Any(char.IsUpper) && value.Any(char.IsLower) && value.Any(char.IsDigit) && value.Any(c=>!char.IsLetterOrDigit(c));
 public static bool Verify(string? password,string? stored)
 {
  if(string.IsNullOrEmpty(password)||string.IsNullOrEmpty(stored))return false;
  try {
   var p=stored.Split('$');if(p.Length!=4||p[0]!="PBKDF2-SHA256"||!int.TryParse(p[1],out var rounds)||rounds<100_000||rounds>2_000_000)return false;
   var salt=Convert.FromBase64String(p[2]);var expected=Convert.FromBase64String(p[3]);if(salt.Length!=16||expected.Length!=32)return false;
   var actual=Rfc2898DeriveBytes.Pbkdf2(password,salt,rounds,HashAlgorithmName.SHA256,32);
   return CryptographicOperations.FixedTimeEquals(expected,actual);
  }catch(FormatException){return false;}
 }
}

