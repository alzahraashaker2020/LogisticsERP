using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.Tokens;
using Xunit;

namespace LogisticsERP.Tests;

public sealed partial class AdvancedAuthIntegrationTests
{
    [AuthIntegrationFact]
    public async Task AuthSession_Logout_Invalidates_Access_And_Refresh_Immediately()
    {
        await Init(); var user = await NewUser(await Company(), "AUTH_USERS_READ"); var t = await Login(user);
        using var logout = await Send(HttpMethod.Post, "/api/v1/auth/logout", new { refreshToken = t.RefreshToken }, t.AccessToken);
        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        using var me = await Send(HttpMethod.Get, "/api/v1/auth/me", token: t.AccessToken); Assert.Equal(HttpStatusCode.Unauthorized, me.StatusCode);
        using var users = await Send(HttpMethod.Get, "/api/v1/security/users", token: t.AccessToken); Assert.Equal(HttpStatusCode.Unauthorized, users.StatusCode);
        using var refresh = await Refresh(t.RefreshToken); Assert.Equal(HttpStatusCode.Unauthorized, refresh.StatusCode);
    }

    [AuthIntegrationFact]
    public async Task AuthSession_Logout_Leaves_Other_Device_Access_And_Refresh_Valid()
    {
        await Init(); var user = await NewUser(await Company()); var a = await Login(user); var b = await Login(user);
        using var logout = await Send(HttpMethod.Post, "/api/v1/auth/logout", new { refreshToken = a.RefreshToken }, a.AccessToken); Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        using var me = await Send(HttpMethod.Get, "/api/v1/auth/me", token: b.AccessToken); Assert.Equal(HttpStatusCode.OK, me.StatusCode);
        using var refresh = await Refresh(b.RefreshToken); Assert.Equal(HttpStatusCode.OK, refresh.StatusCode);
    }

    [AuthIntegrationFact]
    public async Task AuthSession_Rotated_Token_Can_Log_Out_Its_Whole_Device_Family()
    {
        await Init(); var user = await NewUser(await Company()); var old = await Login(user);
        using var rotated = await Refresh(old.RefreshToken); Assert.Equal(HttpStatusCode.OK, rotated.StatusCode);
        var next = (await rotated.Content.ReadFromJsonAsync<LogisticsERP.Application.Security.AuthTokens>())!;
        using var logout = await Send(HttpMethod.Post, "/api/v1/auth/logout", new { refreshToken = old.RefreshToken }, next.AccessToken); Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        foreach (var token in new[] { old.AccessToken, next.AccessToken })
        { using var me = await Send(HttpMethod.Get, "/api/v1/auth/me", token: token); Assert.Equal(HttpStatusCode.Unauthorized, me.StatusCode); }
        using var refresh = await Refresh(next.RefreshToken); Assert.Equal(HttpStatusCode.Unauthorized, refresh.StatusCode);
    }

    [AuthIntegrationFact]
    public async Task AuthSession_One_Device_Cannot_Log_Out_Another_Device_With_Its_Token()
    {
        await Init(); var user = await NewUser(await Company()); var a = await Login(user); var b = await Login(user);
        using var mismatch = await Send(HttpMethod.Post, "/api/v1/auth/logout", new { refreshToken = b.RefreshToken }, a.AccessToken); Assert.Equal(HttpStatusCode.NotFound, mismatch.StatusCode);
        foreach (var token in new[] { a.AccessToken, b.AccessToken })
        { using var me = await Send(HttpMethod.Get, "/api/v1/auth/me", token: token); Assert.Equal(HttpStatusCode.OK, me.StatusCode); }
    }

    [AuthIntegrationFact]
    public async Task AuthSession_Refresh_Reuse_Invalidates_Access_Of_That_Family()
    {
        await Init(); var user = await NewUser(await Company()); var old = await Login(user);
        using var rotated = await Refresh(old.RefreshToken); Assert.Equal(HttpStatusCode.OK, rotated.StatusCode);
        var next = (await rotated.Content.ReadFromJsonAsync<LogisticsERP.Application.Security.AuthTokens>())!;
        using var reuse = await Refresh(old.RefreshToken); Assert.Equal(HttpStatusCode.Unauthorized, reuse.StatusCode);
        using var me = await Send(HttpMethod.Get, "/api/v1/auth/me", token: next.AccessToken); Assert.Equal(HttpStatusCode.Unauthorized, me.StatusCode);
    }

    [AuthIntegrationFact]
    public async Task AuthSession_Unknown_Refresh_Does_Not_Revoke_The_Current_Session()
    {
        await Init(); var user = await NewUser(await Company()); var t = await Login(user);
        using var bad = await Send(HttpMethod.Post, "/api/v1/auth/logout", new { refreshToken = "unknown" }, t.AccessToken); Assert.Equal(HttpStatusCode.NotFound, bad.StatusCode);
        using var me = await Send(HttpMethod.Get, "/api/v1/auth/me", token: t.AccessToken); Assert.Equal(HttpStatusCode.OK, me.StatusCode);
    }

    [AuthIntegrationFact]
    public async Task AuthSession_Concurrent_Refresh_And_Logout_Leave_No_Live_Family()
    {
        await Init(); var user = await NewUser(await Company()); var t = await Login(user);
        var results = await Task.WhenAll(Refresh(t.RefreshToken), Send(HttpMethod.Post, "/api/v1/auth/logout", new { refreshToken = t.RefreshToken }, t.AccessToken));
        try
        {
            Assert.Equal(HttpStatusCode.NoContent, results[1].StatusCode);
            Assert.True(results[0].StatusCode is HttpStatusCode.OK or HttpStatusCode.Unauthorized);
            if (results[0].StatusCode == HttpStatusCode.OK)
            {
                var next = (await results[0].Content.ReadFromJsonAsync<LogisticsERP.Application.Security.AuthTokens>())!;
                using var me = await Send(HttpMethod.Get, "/api/v1/auth/me", token: next.AccessToken); Assert.Equal(HttpStatusCode.Unauthorized, me.StatusCode);
            }
            Assert.Equal(0L, await ActiveTokens(user.Id));
        }
        finally { foreach (var result in results) result.Dispose(); }
    }

    [AuthIntegrationFact]
    public async Task AuthSession_Expired_Device_Family_Invalidates_Access()
    {
        await Init(); var user = await NewUser(await Company()); var t = await Login(user);
        await Scalar("UPDATE sec.AuthRefreshToken SET ExpiresAt=DATEADD(minute,-1,SYSUTCDATETIME()) WHERE TokenHash=@hash", ("@hash", Hash(t.RefreshToken)));
        using var me = await Send(HttpMethod.Get, "/api/v1/auth/me", token: t.AccessToken); Assert.Equal(HttpStatusCode.Unauthorized, me.StatusCode);
    }

    [AuthIntegrationFact]
    public async Task AuthSession_Token_And_Profile_Responses_Are_Not_Cached()
    {
        await Init(); var user = await NewUser(await Company()); using var login = await LoginResponse(user);
        Assert.True(login.Headers.CacheControl?.NoStore);
        var t = (await login.Content.ReadFromJsonAsync<LogisticsERP.Application.Security.AuthTokens>())!;
        using var me = await Send(HttpMethod.Get, "/api/v1/auth/me", token: t.AccessToken); Assert.True(me.Headers.CacheControl?.NoStore);
        using var refresh = await Refresh(t.RefreshToken); Assert.True(refresh.Headers.CacheControl?.NoStore);
    }

    [AuthIntegrationFact]
    public async Task AuthSession_Missing_Unknown_Or_Foreign_Family_Is_Rejected()
    {
        await Init(); var company = await Company(); var user = await NewUser(company); var t = await Login(user);
        var other = await Login(await NewUser(company));
        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(t.AccessToken);
        var foreign = new JwtSecurityTokenHandler().ReadJwtToken(other.AccessToken).Claims.Single(x => x.Type == "session_id").Value;
        foreach (var family in new string?[] { null, Guid.NewGuid().ToString(), foreign })
        {
            var claims = jwt.Claims.Where(x => x.Type is not "session_id" and not "exp" and not "nbf" and not "iat" and not "iss" and not "aud").ToList();
            if (family is not null) claims.Add(new Claim("session_id", family));
            var signed = new JwtSecurityToken(jwt.Issuer, jwt.Audiences.Single(), claims, expires: DateTime.UtcNow.AddMinutes(15), signingCredentials: new(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(Env("Jwt__SigningKey"))), SecurityAlgorithms.HmacSha256));
            using var r = await Send(HttpMethod.Get, "/api/v1/auth/me", token: new JwtSecurityTokenHandler().WriteToken(signed)); Assert.Equal(HttpStatusCode.Unauthorized, r.StatusCode);
        }
    }

    [AuthIntegrationFact]
    public async Task AuthSession_Claimed_Permissions_Do_Not_Override_Database_Permissions()
    {
        await Init(); var user = await NewUser(await Company()); var t = await Login(user);
        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(t.AccessToken);
        var claims = jwt.Claims.Where(x => x.Type is not "permission" and not "exp" and not "nbf" and not "iat" and not "iss" and not "aud").Append(new Claim("permission", "AUTH_USERS_READ"));
        var signed = new JwtSecurityToken(jwt.Issuer, jwt.Audiences.Single(), claims, expires: DateTime.UtcNow.AddMinutes(15), signingCredentials: new(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(Env("Jwt__SigningKey"))), SecurityAlgorithms.HmacSha256));
        using var r = await Send(HttpMethod.Get, "/api/v1/security/users", token: new JwtSecurityTokenHandler().WriteToken(signed)); Assert.Equal(HttpStatusCode.Forbidden, r.StatusCode);
    }

    [AuthIntegrationFact]
    public async Task AuthSession_All_Business_Endpoints_Reject_Anonymous_And_Reads_Reject_No_Permission()
    {
        await Init(); using var swagger = await Send(HttpMethod.Get, "/swagger/v1/swagger.json");
        var paths = (await swagger.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("paths");
        var token = (await Login(await NewUser(await Company()))).AccessToken;
        var checkedRoutes = 0;
        foreach (var entry in paths.EnumerateObject())
        {
            if (!entry.Name.StartsWith("/api/v1/") || entry.Name.StartsWith("/api/v1/system/") || entry.Name is "/api/v1/auth/login" or "/api/v1/auth/refresh" or "/api/v1/platform/login") continue;
            var path = System.Text.RegularExpressions.Regex.Replace(entry.Name, "\\{[^}]+\\}", "1");
            foreach (var verb in entry.Value.EnumerateObject())
            {
                if (verb.Name is not ("get" or "post" or "put" or "patch" or "delete")) continue;
                using var anonymous = await Send(new HttpMethod(verb.Name.ToUpperInvariant()), path, verb.Name == "get" ? null : new { });
                Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode); checkedRoutes++;
                if (verb.Name == "get" && !path.StartsWith("/api/v1/auth/"))
                { using var denied = await Send(HttpMethod.Get, path, token: token); Assert.Equal(path.StartsWith("/api/v1/platform/")?HttpStatusCode.Unauthorized:HttpStatusCode.Forbidden, denied.StatusCode); }
            }
        }
        Assert.True(checkedRoutes > 80);
    }
}
