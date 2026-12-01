using LogisticsERP.Application.Security;
using Xunit;
namespace LogisticsERP.Tests;
public sealed class Phase2PasswordTests
{
 [Fact] public void StrongPasswordCanBeVerified(){var h=PasswordService.Hash("MyVeryStrong1!Password");Assert.True(PasswordService.Verify("MyVeryStrong1!Password",h));Assert.False(PasswordService.Verify("WrongVeryStrong1!Password",h));}
 [Fact] public void PasswordHashIsSalted(){Assert.NotEqual(PasswordService.Hash("MyVeryStrong1!Password"),PasswordService.Hash("MyVeryStrong1!Password"));}
 [Theory][InlineData("short1!A")][InlineData("alllowercase123!")][InlineData("ALLUPPERCASE123!")][InlineData("NoNumbersHere!")][InlineData("NoSpecial123A")]
 public void WeakPasswordRejected(string input)=>Assert.False(PasswordService.IsStrong(input));
 [Fact] public void CorruptHashRejected()=>Assert.False(PasswordService.Verify("AnyPassword1!","not-a-hash"));
}
