using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace LogisticsERP.Tests;

public sealed class AuthIntegrationFactAttribute : FactAttribute
{
    public AuthIntegrationFactAttribute()
    {
        if (Environment.GetEnvironmentVariable("ERP_AUTH_INTEGRATION_ALLOW_WRITES") != "YES")
            Skip = "Requires explicit authorization and a dedicated integration database.";
    }
}

[CollectionDefinition("Auth integration", DisableParallelization = true)]
public sealed class AuthIntegrationCollection { }

[Collection("Auth integration")]
public sealed class AuthIntegrationTests : IDisposable
{
    private readonly HttpClient client = new(new ApiEnvelopeHandler());
    private static string Required(string key) => Environment.GetEnvironmentVariable(key)
        ?? throw new InvalidOperationException($"Missing {key}");
    private void Configure()
    {
        Assert.Equal("YES", Required("ERP_AUTH_INTEGRATION_ALLOW_WRITES"));
        client.BaseAddress = new Uri(Required("ERP_AUTH_INTEGRATION_URL").TrimEnd('/') + "/");
        client.Timeout = TimeSpan.FromSeconds(30);
    }
    private async Task<Tokens> Login(string account = "ADMIN")
    {
        var response = await client.PostAsJsonAsync("api/v1/auth/login", new
        {
            companyId = long.Parse(Required($"ERP_AUTH_{account}_COMPANY")),
            username = Required($"ERP_AUTH_{account}_USERNAME"),
            password = Required($"ERP_AUTH_{account}_PASSWORD")
        });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var tokens = await response.Content.ReadFromJsonAsync<Tokens>();
        Assert.NotNull(tokens);
        Assert.False(string.IsNullOrWhiteSpace(tokens.AccessToken));
        Assert.False(string.IsNullOrWhiteSpace(tokens.RefreshToken));
        Assert.Equal(900, tokens.ExpiresInSeconds);
        return tokens;
    }
    private async Task<HttpResponseMessage> Get(string path, string? token = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        if (token != null) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return await client.SendAsync(request);
    }
    private async Task<HttpResponseMessage> Logout(Tokens tokens, string? refresh = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "api/v1/auth/logout");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", tokens.AccessToken);
        request.Content = JsonContent.Create(new { refreshToken = refresh ?? tokens.RefreshToken });
        return await client.SendAsync(request);
    }
    private async Task<HttpResponseMessage> Refresh(string token) =>
        await client.PostAsJsonAsync("api/v1/auth/refresh", new { refreshToken = token });

    [AuthIntegrationFact]
    public async Task Login_And_Me_Return_Expected_Identity()
    {
        Configure(); var tokens = await Login();
        try
        {
            using var response = await Get("api/v1/auth/me", tokens.AccessToken);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var body = await response.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal(long.Parse(Required("ERP_AUTH_ADMIN_COMPANY")), body.GetProperty("companyId").GetInt64());
            Assert.Equal(Required("ERP_AUTH_ADMIN_USERNAME"), body.GetProperty("username").GetString());
        }
        finally { using var cleanup = await Logout(tokens); }
    }

    [AuthIntegrationFact]
    public async Task Invalid_Request_And_Unknown_User_Are_Rejected()
    {
        Configure();
        using var invalid = await client.PostAsJsonAsync("api/v1/auth/login", new { companyId = 0, username = "", password = "" });
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        using var unknown = await client.PostAsJsonAsync("api/v1/auth/login", new
        { companyId = long.Parse(Required("ERP_AUTH_ADMIN_COMPANY")), username = "missing_" + Guid.NewGuid().ToString("N"), password = "InvalidPassword1!" });
        Assert.Equal(HttpStatusCode.Unauthorized, unknown.StatusCode);
    }

    [AuthIntegrationFact]
    public async Task Missing_Malformed_And_Tampered_Jwt_Are_Rejected()
    {
        Configure();
        using var missing = await Get("api/v1/auth/me");
        Assert.Equal(HttpStatusCode.Unauthorized, missing.StatusCode);
        using var malformed = await Get("api/v1/auth/me", "invalid.jwt.token");
        Assert.Equal(HttpStatusCode.Unauthorized, malformed.StatusCode);
        var tokens = await Login();
        try
        {
            var parts = tokens.AccessToken.Split('.');
            parts[2] = (parts[2][0] == 'A' ? "B" : "A") + parts[2][1..];
            using var tampered = await Get("api/v1/auth/me", string.Join('.', parts));
            Assert.Equal(HttpStatusCode.Unauthorized, tampered.StatusCode);
        }
        finally { using var cleanup = await Logout(tokens); }
    }

    [AuthIntegrationFact]
    public async Task Refresh_Rotates_And_Replay_Revokes_Descendant()
    {
        Configure(); var original = await Login(); Tokens? next = null;
        try
        {
            using var rotated = await Refresh(original.RefreshToken);
            Assert.Equal(HttpStatusCode.OK, rotated.StatusCode);
            next = await rotated.Content.ReadFromJsonAsync<Tokens>(); Assert.NotNull(next);
            Assert.NotEqual(original.RefreshToken, next.RefreshToken);
            Assert.NotEqual(original.AccessToken, next.AccessToken);
            using var replay = await Refresh(original.RefreshToken);
            Assert.Equal(HttpStatusCode.Unauthorized, replay.StatusCode);
            using var descendant = await Refresh(next.RefreshToken);
            Assert.Equal(HttpStatusCode.Unauthorized, descendant.StatusCode);
        }
        finally { using var cleanup = await Logout(next ?? original); }
    }

    [AuthIntegrationFact]
    public async Task Logout_Revokes_Refresh_And_Access_Token_Immediately()
    {
        Configure(); var tokens = await Login();
        try
        {
            using var logout = await Logout(tokens); Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
            using var repeated = await Logout(tokens); Assert.Equal(HttpStatusCode.Unauthorized, repeated.StatusCode);
            using var refreshed = await Refresh(tokens.RefreshToken); Assert.Equal(HttpStatusCode.Unauthorized, refreshed.StatusCode);
            using var me = await Get("api/v1/auth/me", tokens.AccessToken); Assert.Equal(HttpStatusCode.Unauthorized, me.StatusCode);
        }
        finally { using var cleanup = await Logout(tokens); }
    }

    [AuthIntegrationFact]
    public async Task Rbac_Distinguishes_Anonymous_Denied_And_Allowed()
    {
        Configure();
        using var anonymous = await Get("api/v1/security/users"); Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        var denied = await Login("NO_PERMISSION");
        try
        {
            using var response = await Get("api/v1/security/users", denied.AccessToken);
            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        }
        finally { using var cleanup = await Logout(denied); }
        var admin = await Login();
        try
        {
            using var allowed = await Get("api/v1/security/users", admin.AccessToken);
            Assert.Equal(HttpStatusCode.OK, allowed.StatusCode);
        }
        finally { using var cleanup = await Logout(admin); }
    }
    public void Dispose() => client.Dispose();
    public sealed record Tokens(string AccessToken, string RefreshToken, int ExpiresInSeconds);
}

