using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace LogisticsERP.Tests;

public sealed partial class AdvancedAuthIntegrationTests
{
    static void SecurityEvidence(string name, object value)
    {
        var directory = Environment.GetEnvironmentVariable("ERP_SECURITY_REVIEW_EVIDENCE");
        if (string.IsNullOrWhiteSpace(directory)) return;
        Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory, name + ".json"), JsonSerializer.Serialize(value, new JsonSerializerOptions { WriteIndented = true }));
    }

    [AuthIntegrationFact]
    public async Task SecurityReview_Disabled_Company_Cannot_Login_Refresh_Or_Use_Access()
    {
        await Init(); var company = await Company(); var user = await NewUser(company, "AUTH_USERS_READ"); var tokens = await Login(user);
        await Scalar("UPDATE core.Company SET IsActive=0 WHERE CompanyID=@id", ("@id", company));
        try
        {
            using var login = await LoginResponse(user);
            using var refresh = await Refresh(tokens.RefreshToken);
            using var access = await Send(HttpMethod.Get, "/api/v1/security/users", token: tokens.AccessToken);
            SecurityEvidence("disabled-company", new { expected = 401, login = (int)login.StatusCode, refresh = (int)refresh.StatusCode, access = (int)access.StatusCode });
            Assert.Equal(HttpStatusCode.Unauthorized, login.StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, refresh.StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, access.StatusCode);
        }
        finally { await Scalar("UPDATE core.Company SET IsActive=1 WHERE CompanyID=@id", ("@id", company)); }
    }

    [AuthIntegrationFact]
    public async Task SecurityReview_Database_Diagnostics_Are_Not_Anonymous()
    {
        await Init(); using var r = await Send(HttpMethod.Get, "/api/v1/system/database-readiness");
        var text = await r.Content.ReadAsStringAsync();
        SecurityEvidence("anonymous-diagnostics", new { expected = 401, actual = (int)r.StatusCode, exposesDatabase = text.Contains("\"database\""), exposesSchemaList = text.Contains("\"missingObjects\"") });
        Assert.Equal(HttpStatusCode.Unauthorized, r.StatusCode);
    }
}
