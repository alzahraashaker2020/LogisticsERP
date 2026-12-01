using System.Net;
using ClosedXML.Excel;
using Xunit;
namespace LogisticsERP.Tests;
public sealed partial class AdvancedAuthIntegrationTests
{
    [AuthIntegrationFact]
    public async Task Geography_Excel_Export_Is_Filtered_Read_Only_And_Requires_Geography_Permission()
    {
        await Init(); var company = await Company();
        var allowed = await Login(await NewUser(company, "CORE_GEOGRAPHY_READ"));
        var denied = await Login(await NewUser(company, "CORE_BRANCHES_READ"));
        var code = "EX" + Guid.NewGuid().ToString("N")[..15];
        var governorate = Convert.ToInt32(await Scalar("INSERT core.Governorate(Code,NameEn) VALUES(@code,N'Export Test'); SELECT SCOPE_IDENTITY()", ("@code", code)));
        var area = Convert.ToInt32(await Scalar("INSERT core.Area(GovernorateID,Code,NameEn) VALUES(@id,@code,N'Export Area'); SELECT SCOPE_IDENTITY()", ("@id", governorate), ("@code", code)));
        foreach (var path in new[] { "/api/v1/core/governorates/export?search=" + code, $"/api/v1/core/areas/export?governorateId={governorate}" })
        {
            using var anonymous = await Send(HttpMethod.Get, path); Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
            using var forbidden = await Send(HttpMethod.Get, path, token: denied.AccessToken); Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
            using var success = await Send(HttpMethod.Get, path, token: allowed.AccessToken);
            Assert.Equal(HttpStatusCode.OK, success.StatusCode);
            Assert.Equal("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", success.Content.Headers.ContentType!.MediaType);
            Assert.Contains(".xlsx", success.Content.Headers.ContentDisposition!.ToString());
            using var workbook = new XLWorkbook(new MemoryStream(await success.Content.ReadAsByteArrayAsync()));
            var sheet = workbook.Worksheet(1); Assert.Equal(2, sheet.LastRowUsed()!.RowNumber());
            Assert.Equal(code, sheet.Cell(2, 2).GetString()); Assert.True(sheet.Protection.IsProtected);
            Assert.Equal(path.Contains("/areas/") ? area : governorate, sheet.Cell(2, 1).GetValue<int>());
        }
        using var invalid = await Send(HttpMethod.Get, "/api/v1/core/areas/export?governorateId=0", token: allowed.AccessToken);
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        foreach (var path in new[] { "/api/v1/core/governorates", "/api/v1/core/areas" })
        { using var write = await Send(HttpMethod.Post, path, new { code, nameEn = "Forbidden" }, allowed.AccessToken); Assert.False(write.IsSuccessStatusCode); }
    }
}
