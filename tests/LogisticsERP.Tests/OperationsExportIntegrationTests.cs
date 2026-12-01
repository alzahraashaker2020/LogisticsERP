using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Xml.Linq;
using LogisticsERP.Api.Reporting;
using Xunit;

namespace LogisticsERP.Tests;

public sealed partial class AdvancedAuthIntegrationTests
{
    async Task<byte[]> OperationsExport(string report, string token)
    {
        var split = report.Split('?', 2);
        var path = "/api/v1/reports/operations/" + split[0] + "/export" + (split.Length == 2 ? "?" + split[1] : "");
        using var r = await Send(HttpMethod.Get, path, token: token);
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        Assert.Equal(OperationsWorkbook.ContentType, r.Content.Headers.ContentType!.MediaType);
        Assert.EndsWith(".xlsx", r.Content.Headers.ContentDisposition!.FileNameStar!);
        Assert.True(r.Headers.CacheControl!.NoStore);
        var bytes = await r.Content.ReadAsByteArrayAsync();
        Assert.Equal((byte)'P', bytes[0]); Assert.Equal((byte)'K', bytes[1]);
        return bytes;
    }
    static List<XElement> ExportRows(byte[] bytes) => OperationsExportTests.Part(bytes, "xl/worksheets/sheet1.xml")
        .Descendants(OperationsExportTests.SheetNs + "row").Where(x => int.Parse(x.Attribute("r")!.Value) >= 8).ToList();
    static void ExportSample(string name, byte[] bytes)
    {
        var dir = Environment.GetEnvironmentVariable("ERP_OPERATIONS_EXPORT_SAMPLES");
        if (string.IsNullOrWhiteSpace(dir)) return;
        Directory.CreateDirectory(dir); File.WriteAllBytes(Path.Combine(dir, name + ".xlsx"), bytes);
    }
    async Task BulkReportShipments(long source, int amount)
    {
        // Large read-only-report fixtures stay in the explicitly guarded integration database.
        await Scalar("IF DB_NAME()<>N'LogisticsERP_UpgradeValidation' THROW 60701,'Wrong database.',1; " +
            "INSERT ops.Shipment(CompanyID,MerchantID,BranchID,ReceivingWarehouseID,GovernorateID,AreaID,TrackingNo,BarcodeValue,CustomerName,CustomerMobile,CustomerAddress,OrderAmount,ItemCount,CurrentStatusCode,CurrentLocationType,CreatedAt) " +
            "SELECT s.CompanyID,s.MerchantID,s.BranchID,s.ReceivingWarehouseID,s.GovernorateID,s.AreaID,CONCAT('IT_EXPORT_',NEWID()),CONCAT('IT_EXPORT_',NEWID()),N'Export fixture',N'0000000000',N'Fixture address',200,1,N'SORTED',N'WAREHOUSE',SYSUTCDATETIME() " +
            "FROM ops.Shipment s CROSS JOIN (SELECT TOP(@amount) ROW_NUMBER() OVER(ORDER BY a.object_id) AS n FROM sys.all_objects a CROSS JOIN sys.all_objects b) x WHERE s.ShipmentID=@id;",
            ("@amount", amount), ("@id", source));
    }

    [AuthIntegrationFact]
    public async Task OperationsExport_All_Five_Reports_Open_And_Match_API_Values()
    {
        var f = await PostFixtureCreate(fees: true); using var requested = await PostRequest(f);
        Assert.Equal(HttpStatusCode.Created, requested.StatusCode);
        var token = await OperationsReporter(f.Finance.Company);
        foreach (var report in OperationReports)
        {
            var json = await OperationsReport(report, token);
            var bytes = await OperationsExport(report, token);
            var rows = ExportRows(bytes);
            if (report == "summary")
            {
                var counts = new[] { "shipmentsCreated", "currentCustodyCount", "deliveryAttemptCount", "attemptedShipmentCount", "returnRequestCount" };
                for (var i = 0; i < counts.Length; i++)
                    Assert.Equal(json.GetProperty(counts[i]).GetInt64().ToString(CultureInfo.InvariantCulture),
                        rows[i].Elements(OperationsExportTests.SheetNs + "c").Single(x => x.Attribute("r")!.Value.StartsWith("D")).Element(OperationsExportTests.SheetNs + "v")!.Value);
            }
            else
            {
                Assert.Equal(json.GetProperty("totalCount").GetInt64(), rows.Count);
                Assert.Equal(json.GetProperty("items").EnumerateArray().Select(x => x.GetProperty("id").GetInt64().ToString(CultureInfo.InvariantCulture)),
                    rows.Select(x => OperationsExportTests.Text(x.Elements(OperationsExportTests.SheetNs + "c").First())));
            }
            ExportSample("operations-" + report, bytes);
        }
    }

    [AuthIntegrationFact]
    public async Task OperationsExport_Includes_All_Matching_Rows_Beyond_Default_Page()
    {
        var f = await AssignmentFixture(); await BulkReportShipments(f.First.Id, 26);
        var token = await OperationsReporter(f.Company);
        var page = await OperationsReport("shipments", token);
        Assert.Equal(25, page.GetProperty("items").GetArrayLength());
        Assert.Equal(28, ExportRows(await OperationsExport("shipments", token)).Count);
    }

    [AuthIntegrationFact]
    public async Task OperationsExport_Filtered_Ids_And_Filter_Metadata_Match_The_Report()
    {
        var f = await AssignmentFixture(); var token = await OperationsReporter(f.Company);
        var filters = $"branchId={f.First.BranchId}&merchantId={f.First.MerchantId}&governorateId={f.First.GovernorateId}&areaId={f.First.AreaId}&status=SORTED";
        var json = await OperationsReport("shipments?" + filters, token);
        var bytes = await OperationsExport("shipments?" + filters, token);
        Assert.Equal(json.GetProperty("totalCount").GetInt64(), ExportRows(bytes).Count);
        var metadata = OperationsExportTests.Part(bytes, "xl/worksheets/sheet2.xml");
        Assert.Contains(metadata.Descendants(OperationsExportTests.SheetNs + "t"), x => x.Value == "SORTED");
        Assert.Contains(metadata.Descendants(OperationsExportTests.SheetNs + "t"), x => x.Value == f.Company.ToString(CultureInfo.InvariantCulture));
        Assert.Equal(f.First.MerchantId.ToString(CultureInfo.InvariantCulture), OperationsExportTests.Text(OperationsExportTests.Cell(metadata, "B13")));
    }

    [AuthIntegrationFact]
    public async Task OperationsExport_Rejects_Paging_And_Invalid_Filters_Instead_Of_Silent_Truncation()
    {
        await Init(); var token = await OperationsReporter(await Company());
        foreach (var query in new[] { "page=2", "pageSize=100", "page=0", "holderType=OTHER", "from=2026-10-12&to=2026-10-11", "status=UNKNOWN" })
        {
            using var r = await Send(HttpMethod.Get, "/api/v1/reports/operations/shipments/export?" + query, token: token);
            Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
            Assert.Equal("application/json", r.Content.Headers.ContentType!.MediaType);
        }
    }

    [AuthIntegrationFact]
    public async Task OperationsExport_Permissions_Company_Isolation_And_Bound_Parties_Are_Enforced()
    {
        var f = await AssignmentFixture(); var other = await OperationsReporter(await Company());
        var noPermission = (await Login(await NewUser(f.Company, "FIN_REPORTS_READ"))).AccessToken;
        var bound = await Linked(f.Company, "COURIER", f.Courier, ["OPS_REPORTS_READ"]);
        foreach (var report in OperationReports)
        {
            using var anon = await Send(HttpMethod.Get, $"/api/v1/reports/operations/{report}/export");
            Assert.Equal(HttpStatusCode.Unauthorized, anon.StatusCode);
            foreach (var token in new[] { noPermission, bound.Token })
            {
                using var denied = await Send(HttpMethod.Get, $"/api/v1/reports/operations/{report}/export", token: token);
                Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
            }
        }
        Assert.Empty(ExportRows(await OperationsExport("shipments?companyId=" + f.Company, other)));
        using var foreign = await Send(HttpMethod.Get, $"/api/v1/reports/operations/shipments/export?branchId={f.First.BranchId}", token: other);
        Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
    }

    [AuthIntegrationFact]
    public async Task OperationsExport_Empty_Reports_Still_Have_Valid_Headers()
    {
        await Init(); var token = await OperationsReporter(await Company());
        foreach (var report in OperationReports.Skip(1))
        {
            var bytes = await OperationsExport(report, token);
            Assert.Empty(ExportRows(bytes));
            Assert.NotNull(OperationsExportTests.Cell(OperationsExportTests.Part(bytes, "xl/worksheets/sheet1.xml"), "A7"));
        }
    }

    [AuthIntegrationFact]
    public async Task OperationsExport_Preserves_Leading_Zero_Tracking_And_Formula_Like_Text()
    {
        var f = await AssignmentFixture(); var token = await OperationsReporter(f.Company);
        var tracking = $"=HYPERLINK(\"https://x/{f.Company}\",\"اختبار\")";
        var leadingZero = "000123456789012345678901" + f.Company.ToString(CultureInfo.InvariantCulture);
        await Scalar("UPDATE ops.Shipment SET TrackingNo=CASE WHEN ShipmentID=@first THEN @tracking ELSE @zero END WHERE CompanyID=@company",
            ("@first", f.First.Id), ("@tracking", tracking), ("@zero", leadingZero), ("@company", f.Company));
        var sheet = OperationsExportTests.Part(await OperationsExport("shipments", token), "xl/worksheets/sheet1.xml");
        Assert.Empty(sheet.Descendants(OperationsExportTests.SheetNs + "f"));
        Assert.Equal(new[] { leadingZero, tracking }, new[] { "B8", "B9" }.Select(x => OperationsExportTests.Text(OperationsExportTests.Cell(sheet, x))));
    }

    [AuthIntegrationFact]
    public async Task OperationsExport_10000_Rows_Succeed_And_10001_Return_413()
    {
        var f = await AssignmentFixture(); await BulkReportShipments(f.First.Id, 9998);
        var token = await OperationsReporter(f.Company); var clock = Stopwatch.StartNew();
        var bytes = await OperationsExport("shipments", token); clock.Stop();
        Assert.Equal(10000, ExportRows(bytes).Count);
        ExportSample("operations-shipments-10000-test-rows", bytes);
        var dir = Environment.GetEnvironmentVariable("ERP_OPERATIONS_EXPORT_SAMPLES");
        if (!string.IsNullOrWhiteSpace(dir)) File.WriteAllText(Path.Combine(dir, "performance.txt"),
            $"10000 fixture rows: {clock.Elapsed.TotalSeconds:F3}s; {bytes.Length} bytes. Includes HTTP, SQL and workbook generation.");
        await BulkReportShipments(f.First.Id, 1);
        using var tooLarge = await Send(HttpMethod.Get, "/api/v1/reports/operations/shipments/export", token: token);
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, tooLarge.StatusCode);
        Assert.Equal("application/json", tooLarge.Content.Headers.ContentType!.MediaType);
        Assert.Equal(10001, (await OperationsReport("shipments?pageSize=1", token)).GetProperty("totalCount").GetInt64());
        Assert.Empty(ExportRows(await OperationsExport("shipments?status=DELIVERED", token)));
    }

    [AuthIntegrationFact]
    public async Task OperationsExport_Reads_Do_Not_Modify_Source_Audit_Or_Financial_Rows()
    {
        var f = await FinanceFixture(true); var token = await OperationsReporter(f.Company);
        const string state = "SELECT CONCAT((SELECT COUNT_BIG(*) FROM admin.AuditLog WHERE CompanyID=@id),':',(SELECT SUM(CONVERT(bigint,CONVERT(binary(8),RowVersion))) FROM ops.Shipment WHERE CompanyID=@id),':',(SELECT COUNT_BIG(*) FROM fin.LedgerEntry l JOIN fin.FinancialAccount a ON a.FinancialAccountID=l.FinancialAccountID WHERE a.CompanyID=@id))";
        var before = await Scalar(state, ("@id", f.Company));
        foreach (var report in OperationReports) await OperationsExport(report, token);
        Assert.Equal(before, await Scalar(state, ("@id", f.Company)));
    }

    [AuthIntegrationFact]
    public async Task OperationsExport_Open_Warehouse_Custody_Matches_API_And_Preserves_Typed_Duration()
    {
        var f = await ReceivingFixture();
        using var received = await ReceiveShipment(f.Shipment.Id, f.Warehouse, f.Token, f.Tag);
        Assert.Equal(HttpStatusCode.OK, received.StatusCode);
        var token = await OperationsReporter(f.Company);
        var filter = $"holderType=WAREHOUSE&holderId={f.Warehouse}";
        var json = await OperationsReport("custody?" + filter, token);
        var bytes = await OperationsExport("custody?" + filter, token);
        Assert.Equal(json.GetProperty("totalCount").GetInt64(), ExportRows(bytes).Count);
        var sheet = OperationsExportTests.Part(bytes, "xl/worksheets/sheet1.xml");
        Assert.Equal(f.Shipment.Id.ToString(CultureInfo.InvariantCulture), OperationsExportTests.Text(OperationsExportTests.Cell(sheet, "C8")));
        Assert.Equal("مخزن", OperationsExportTests.Text(OperationsExportTests.Cell(sheet, "H8")));
        Assert.True(long.Parse(OperationsExportTests.Cell(sheet, "K8")!.Element(OperationsExportTests.SheetNs + "v")!.Value) >= 0);
        ExportSample("operations-custody-active", bytes);
    }
}


