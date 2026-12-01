using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using LogisticsERP.Application.Assignments;
using LogisticsERP.Application.PostDeliveryReturns;
using Xunit;

namespace LogisticsERP.Tests;

public sealed partial class AdvancedAuthIntegrationTests
{
    static readonly string[] OperationReports = ["summary", "shipments", "custody", "delivery-attempts", "returns"];
    async Task<string> OperationsReporter(long company) =>
        (await Login(await NewUser(company, "OPS_REPORTS_READ"))).AccessToken;

    async Task<JsonElement> OperationsReport(string path, string token)
    {
        using var r = await Send(HttpMethod.Get, "/api/v1/reports/operations/" + path, token: token);
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        return await r.Content.ReadFromJsonAsync<JsonElement>();
    }

    [AuthIntegrationFact]
    public async Task OperationsReporting_Empty_Company_Returns_Zero_And_Empty_Pages()
    {
        await Init(); var token = await OperationsReporter(await Company());
        var summary = await OperationsReport("summary", token);
        foreach (var field in new[] { "shipmentsCreated", "currentCustodyCount", "deliveryAttemptCount", "attemptedShipmentCount", "returnRequestCount" })
            Assert.Equal(0, summary.GetProperty(field).GetInt64());
        foreach (var field in new[] { "shipmentsByCurrentStatus", "currentCustodyByType", "deliveryAttemptsByResult", "returnsByKindAndStatus" })
            Assert.Empty(summary.GetProperty(field).EnumerateArray());
        foreach (var path in OperationReports.Skip(1))
        {
            var page = await OperationsReport(path, token);
            Assert.Equal(0, page.GetProperty("totalCount").GetInt64());
            Assert.Empty(page.GetProperty("items").EnumerateArray());
        }
    }

    [AuthIntegrationFact]
    public async Task OperationsReporting_Summary_Does_Not_Multiply_Shipments_By_Attempts()
    {
        var f = await DeliveryFixture();
        using var dispatch = await Dispatch(f.Shipment, f.Token, f.Tag);
        using var failed = await Attempt(f.Shipment, f.Token, dispatch.Headers.ETag!.ToString(), "CUSTOMER_NOT_AVAILABLE", null, "No customer");
        using var again = await Dispatch(f.Shipment, f.Token, failed.Headers.ETag!.ToString());
        using var delivered = await Attempt(f.Shipment, f.Token, again.Headers.ETag!.ToString());
        Assert.Equal(HttpStatusCode.Created, delivered.StatusCode);
        var report = await OperationsReport("summary", await OperationsReporter(f.Company));
        Assert.Equal(2, report.GetProperty("shipmentsCreated").GetInt64());
        Assert.Equal(2, report.GetProperty("deliveryAttemptCount").GetInt64());
        Assert.Equal(1, report.GetProperty("attemptedShipmentCount").GetInt64());
        Assert.Equal(1, report.GetProperty("currentCustodyCount").GetInt64());
        Assert.Equal(2, report.GetProperty("shipmentsByCurrentStatus").EnumerateArray().Sum(x => x.GetProperty("count").GetInt64()));
        Assert.Equal(1, Assert.Single(report.GetProperty("deliveryAttemptsByResult").EnumerateArray(), x => x.GetProperty("resultCode").GetString() == "DELIVERED").GetProperty("count").GetInt64());
    }

    [AuthIntegrationFact]
    public async Task OperationsReporting_Paging_Is_Stable_When_Creation_Timestamps_Match()
    {
        var f = await AssignmentFixture(); var token = await OperationsReporter(f.Company);
        await Scalar("UPDATE ops.Shipment SET CreatedAt=CONVERT(date,SYSUTCDATETIME()) WHERE CompanyID=@id", ("@id", f.Company));
        var first = await OperationsReport("shipments?pageSize=1", token);
        var second = await OperationsReport("shipments?pageSize=1&page=2", token);
        Assert.Equal(2, first.GetProperty("totalCount").GetInt64());
        Assert.Equal(f.Second.Id, Assert.Single(first.GetProperty("items").EnumerateArray()).GetProperty("id").GetInt64());
        Assert.Equal(f.First.Id, Assert.Single(second.GetProperty("items").EnumerateArray()).GetProperty("id").GetInt64());
        Assert.Empty((await OperationsReport("shipments?pageSize=1&page=3", token)).GetProperty("items").EnumerateArray());
    }

    [AuthIntegrationFact]
    public async Task OperationsReporting_UTC_Date_Range_Includes_End_Day_And_Excludes_Next_Midnight()
    {
        var f = await AssignmentFixture(); var token = await OperationsReporter(f.Company);
        await Scalar("UPDATE ops.Shipment SET CreatedAt=CASE WHEN ShipmentID=@first THEN '2026-01-10T00:00:00' ELSE '2026-01-11T00:00:00' END WHERE CompanyID=@company", ("@first", f.First.Id), ("@company", f.Company));
        var page = await OperationsReport("shipments?from=2026-01-10&to=2026-01-10", token);
        Assert.Equal(f.First.Id, Assert.Single(page.GetProperty("items").EnumerateArray()).GetProperty("id").GetInt64());
        await Scalar("UPDATE ops.Shipment SET CreatedAt='2026-01-10T23:59:59' WHERE ShipmentID=@id", ("@id", f.First.Id));
        Assert.Equal(1, (await OperationsReport("shipments?from=2026-01-10&to=2026-01-10", token)).GetProperty("totalCount").GetInt64());
        Assert.Equal(2, (await OperationsReport("shipments?from=2026-01-10&to=2026-01-11", token)).GetProperty("totalCount").GetInt64());
    }

    [AuthIntegrationFact]
    public async Task OperationsReporting_Current_Custody_Includes_Old_Open_Rows_And_Excludes_Closed_Rows()
    {
        var f = await AssignmentFixture(); var token = await OperationsReporter(f.Company);
        using var a = await AssignShipment(f.First, "COURIER", f.Courier, f.Token);
        var id = (await a.Content.ReadFromJsonAsync<AssignmentMutation>())!.Assignment.Id;
        using var confirmed = await ConfirmAssignment(f.First.Id, id, f.Token, a.Headers.ETag!.ToString());
        Assert.Equal(HttpStatusCode.OK, confirmed.StatusCode);
        await Scalar("UPDATE ops.CustodyHistory SET FromAt='2020-01-01' WHERE ShipmentID=@id AND ToAt IS NULL", ("@id", f.First.Id));
        var all = await OperationsReport("custody", token);
        Assert.Equal(2, all.GetProperty("totalCount").GetInt64());
        var old = Assert.Single(all.GetProperty("items").EnumerateArray(), x => x.GetProperty("shipmentId").GetInt64() == f.First.Id);
        Assert.Equal("COURIER", old.GetProperty("holderType").GetString());
        Assert.True(old.GetProperty("heldSeconds").GetInt64() > 365 * 86400);
        var day = DateTime.UtcNow.ToString("yyyy-MM-dd");
        var period = await OperationsReport($"custody?from={day}&to={day}", token);
        Assert.Equal(f.Second.Id, Assert.Single(period.GetProperty("items").EnumerateArray()).GetProperty("shipmentId").GetInt64());
        var summary = await OperationsReport("summary", token);
        Assert.Equal(2, summary.GetProperty("currentCustodyCount").GetInt64());
    }

    [AuthIntegrationFact]
    public async Task OperationsReporting_Attempts_Use_Event_Date_And_Historical_Assignee()
    {
        var f = await CashFixture("AGENT"); var token = await OperationsReporter(f.Company);
        await Scalar("UPDATE ops.Shipment SET CreatedAt='2020-01-01' WHERE ShipmentID=@id", ("@id", f.Shipment));
        var page = await OperationsReport($"delivery-attempts?holderType=AGENT&holderId={f.Holder}&status=DELIVERED", token);
        Assert.Equal(1, page.GetProperty("totalCount").GetInt64());
        var row = Assert.Single(page.GetProperty("items").EnumerateArray());
        Assert.Equal(f.Attempt, row.GetProperty("id").GetInt64());
        Assert.Equal(f.Holder, row.GetProperty("holderId").GetInt64());
        var shipments = await OperationsReport("shipments?status=DELIVERED", token);
        Assert.Equal(0, shipments.GetProperty("totalCount").GetInt64());
    }

    [AuthIntegrationFact]
    public async Task OperationsReporting_Current_Holder_Filters_Exclude_Previous_Warehouse()
    {
        var f = await AssignmentFixture(); var token = await OperationsReporter(f.Company);
        using var a = await AssignShipment(f.First, "AGENT", f.Agent, f.Token);
        var id = (await a.Content.ReadFromJsonAsync<AssignmentMutation>())!.Assignment.Id;
        using var confirmed = await ConfirmAssignment(f.First.Id, id, f.Token, a.Headers.ETag!.ToString());
        Assert.Equal(HttpStatusCode.OK, confirmed.StatusCode);
        var page = await OperationsReport($"shipments?holderType=AGENT&holderId={f.Agent}", token);
        Assert.Equal(f.First.Id, Assert.Single(page.GetProperty("items").EnumerateArray()).GetProperty("id").GetInt64());
        var warehouse = await OperationsReport($"custody?holderType=WAREHOUSE&holderId={f.First.ReceivingWarehouseId}", token);
        Assert.Equal(f.Second.Id, Assert.Single(warehouse.GetProperty("items").EnumerateArray()).GetProperty("shipmentId").GetInt64());
    }

    [AuthIntegrationFact]
    public async Task OperationsReporting_Branch_Merchant_Region_And_Status_Filters_Combine()
    {
        var f = await AssignmentFixture(); var token = await OperationsReporter(f.Company);
        var filters = $"branchId={f.First.BranchId}&merchantId={f.First.MerchantId}&governorateId={f.First.GovernorateId}&areaId={f.First.AreaId}&status=SORTED";
        Assert.Equal(2, (await OperationsReport("shipments?" + filters, token)).GetProperty("totalCount").GetInt64());
        Assert.Equal(2, (await OperationsReport("summary?" + filters, token)).GetProperty("shipmentsCreated").GetInt64());
        Assert.Equal(0, (await OperationsReport("shipments?status=DELIVERED", token)).GetProperty("totalCount").GetInt64());
    }

    [AuthIntegrationFact]
    public async Task OperationsReporting_Separate_Return_Kinds_Share_Paging_Without_Id_Collision()
    {
        var f = await PostFixtureCreate(fees: true); using var created = await PostRequest(f);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var token = await OperationsReporter(f.Finance.Company);
        var combined = await OperationsReport("returns?pageSize=1", token);
        var second = await OperationsReport("returns?pageSize=1&page=2", token);
        Assert.Equal(2, combined.GetProperty("totalCount").GetInt64());
        var firstKind = Assert.Single(combined.GetProperty("items").EnumerateArray()).GetProperty("kind").GetString();
        var secondKind = Assert.Single(second.GetProperty("items").EnumerateArray()).GetProperty("kind").GetString();
        Assert.NotEqual(firstKind, secondKind);
        var pre = await OperationsReport("returns?returnKind=PRE_DELIVERY&status=COMPLETED", token);
        Assert.Single(pre.GetProperty("items").EnumerateArray());
        var post = await OperationsReport("returns?returnKind=POST_DELIVERY&status=REQUESTED", token);
        Assert.Single(post.GetProperty("items").EnumerateArray());
        Assert.Equal(2, (await OperationsReport("summary", token)).GetProperty("returnRequestCount").GetInt64());
    }

    [AuthIntegrationFact]
    public async Task OperationsReporting_Cancelled_Post_Return_Is_Retained_In_History()
    {
        var f = await RecoveryPost(); using var created = await PostRequest(f);
        var id = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt64();
        using var cancelled = await PostChange(f, id, "cancel", created.Headers.ETag!.ToString(), new PostReturnAction("Customer withdrew"));
        Assert.Equal(HttpStatusCode.OK, cancelled.StatusCode);
        var page = await OperationsReport("returns?status=CANCELLED&returnKind=POST_DELIVERY", await OperationsReporter(f.Finance.Company));
        Assert.Equal(id, Assert.Single(page.GetProperty("items").EnumerateArray()).GetProperty("id").GetInt64());
    }

    [AuthIntegrationFact]
    public async Task OperationsReporting_Return_Dates_Are_Independent_Of_Shipment_Creation()
    {
        var f = await ReturnFixture(); using var requested = await RequestReturn(f.Shipment, f.Token, f.Tag);
        Assert.Equal(HttpStatusCode.Created, requested.StatusCode);
        await Scalar("UPDATE ops.Shipment SET CreatedAt='2020-01-01' WHERE ShipmentID=@id", ("@id", f.Shipment));
        var token = await OperationsReporter(f.Company);
        Assert.Equal(1, (await OperationsReport("returns", token)).GetProperty("totalCount").GetInt64());
        var summary = await OperationsReport("summary", token);
        Assert.Equal(1, summary.GetProperty("shipmentsCreated").GetInt64());
        Assert.Equal(1, summary.GetProperty("returnRequestCount").GetInt64());
    }

    [AuthIntegrationFact]
    public async Task OperationsReporting_Company_Claim_Overrides_Company_Query_And_Foreign_Filters_Return_404()
    {
        var f = await AssignmentFixture(); var foreignCompany = await Company();
        var token = await OperationsReporter(foreignCompany);
        Assert.Equal(0, (await OperationsReport("shipments?companyId=" + f.Company, token)).GetProperty("totalCount").GetInt64());
        foreach (var filter in new[] { "branchId=" + f.First.BranchId, "merchantId=" + f.First.MerchantId, $"holderType=COURIER&holderId={f.Courier}", $"holderType=AGENT&holderId={f.Agent}", $"holderType=WAREHOUSE&holderId={f.First.ReceivingWarehouseId}" })
        {
            using var denied = await Send(HttpMethod.Get, "/api/v1/reports/operations/shipments?" + filter, token: token);
            Assert.Equal(HttpStatusCode.NotFound, denied.StatusCode);
        }
    }

    [AuthIntegrationFact]
    public async Task OperationsReporting_Independent_Rbac_And_Anonymous_Denial()
    {
        var f = await AssignmentFixture(); var noReport = (await Login(await NewUser(f.Company, "OPS_SHIPMENTS_READ", "FIN_REPORTS_READ"))).AccessToken;
        foreach (var report in OperationReports)
        {
            using var denied = await Send(HttpMethod.Get, "/api/v1/reports/operations/" + report, token: noReport);
            Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
            using var anonymous = await Send(HttpMethod.Get, "/api/v1/reports/operations/" + report);
            Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        }
        await OperationsReport("shipments", await OperationsReporter(f.Company));
    }

    [AuthIntegrationFact]
    public async Task OperationsReporting_Bound_Party_Cannot_Read_Company_Reports_Even_With_Permission()
    {
        var f = await AssignmentFixture(); var x = await Linked(f.Company, "COURIER", f.Courier, ["OPS_REPORTS_READ"]);
        foreach (var report in OperationReports)
        {
            using var denied = await Send(HttpMethod.Get, "/api/v1/reports/operations/" + report, token: x.Token);
            Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        }
    }

    [AuthIntegrationFact]
    public async Task OperationsReporting_Invalid_Filters_Dates_And_Paging_Are_Rejected()
    {
        await Init(); var token = await OperationsReporter(await Company());
        foreach (var path in new[] { "shipments?page=0", "shipments?page=1000001", "custody?pageSize=101", "shipments?branchId=0", "shipments?merchantId=-1", "shipments?holderId=1", "shipments?holderType=OTHER", "shipments?status=UNKNOWN", "returns?returnKind=OTHER", "shipments?returnKind=PRE_DELIVERY", "delivery-attempts?holderType=WAREHOUSE", "delivery-attempts?status=SORTED", "returns?status=DELIVERED", "summary?from=2026-01-11&to=2026-01-10", "summary?from=2020-01-01&to=2026-01-01", "summary?to=9999-12-31", "summary?from=bad" })
        {
            using var bad = await Send(HttpMethod.Get, "/api/v1/reports/operations/" + path, token: token);
            Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
        }
    }

    [AuthIntegrationFact]
    public async Task OperationsReporting_Reads_Do_Not_Change_Operational_Financial_Or_Audit_Data()
    {
        var f = await FinanceFixture(true); var token = await OperationsReporter(f.Company);
        const string state = "SELECT CONCAT((SELECT COUNT_BIG(*) FROM admin.AuditLog WHERE CompanyID=@id),':',(SELECT COUNT_BIG(*) FROM ops.Shipment WHERE CompanyID=@id),':',(SELECT COUNT_BIG(*) FROM ops.CustodyHistory h JOIN ops.Shipment s ON s.ShipmentID=h.ShipmentID WHERE s.CompanyID=@id),':',(SELECT COUNT_BIG(*) FROM ops.DeliveryAttempt d JOIN ops.Shipment s ON s.ShipmentID=d.ShipmentID WHERE s.CompanyID=@id),':',(SELECT COUNT_BIG(*) FROM fin.LedgerEntry l JOIN fin.FinancialAccount a ON a.FinancialAccountID=l.FinancialAccountID WHERE a.CompanyID=@id),':',(SELECT SUM(CONVERT(bigint,CONVERT(binary(8),RowVersion))) FROM ops.Shipment WHERE CompanyID=@id))";
        var before = await Scalar(state, ("@id", f.Company));
        foreach (var report in OperationReports) await OperationsReport(report, token);
        Assert.Equal(before, await Scalar(state, ("@id", f.Company)));
    }

    [AuthIntegrationFact]
    public async Task OperationsReporting_Does_Not_Expose_Contact_Details_Or_Financial_Margins()
    {
        var f = await CashFixture(); var token = await OperationsReporter(f.Company);
        foreach (var report in OperationReports)
        {
            var json = (await OperationsReport(report, token)).GetRawText();
            foreach (var field in new[] { "customerMobile", "customerAddress", "courierCost", "agentCost", "companyShare", "passwordHash" })
                Assert.DoesNotContain(field, json, StringComparison.OrdinalIgnoreCase);
        }
    }

    [AuthIntegrationFact]
    public async Task OperationsReporting_Reads_Alongside_Dispatch_Return_A_Consistent_Result()
    {
        var f = await DeliveryFixture(); var token = await OperationsReporter(f.Company);
        var report = Send(HttpMethod.Get, "/api/v1/reports/operations/summary", token: token);
        var dispatch = Dispatch(f.Shipment, f.Token, f.Tag);
        await Task.WhenAll(report, dispatch);
        using var reportResult = await report;
        using var dispatchResult = await dispatch;
        Assert.Equal(HttpStatusCode.OK, reportResult.StatusCode);
        Assert.Equal(HttpStatusCode.OK, dispatchResult.StatusCode);
        var json = await reportResult.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(2, json.GetProperty("shipmentsCreated").GetInt64());
        Assert.Equal(2, json.GetProperty("shipmentsByCurrentStatus").EnumerateArray().Sum(x => x.GetProperty("count").GetInt64()));
        Assert.Equal(0, json.GetProperty("deliveryAttemptCount").GetInt64());
        Assert.Equal(2, json.GetProperty("currentCustodyCount").GetInt64());
    }

    [AuthIntegrationFact]
    public async Task OperationsReporting_Reschedule_Date_Is_Included_In_Attempt_Report()
    {
        var f = await DeliveryFixture();
        using var dispatch = await Dispatch(f.Shipment, f.Token, f.Tag);
        var scheduled = DateTimeOffset.UtcNow.AddHours(6).ToOffset(TimeSpan.FromHours(3));
        using var attempt = await Send(HttpMethod.Post, $"/api/v1/shipments/{f.Shipment}/delivery-attempts",
            new LogisticsERP.Application.Delivery.DeliveryAttemptRequest("RESCHEDULE", null, "Customer requested later", scheduled),
            f.Token, dispatch.Headers.ETag!.ToString());
        Assert.Equal(HttpStatusCode.Created, attempt.StatusCode);
        var page = await OperationsReport("delivery-attempts?status=RESCHEDULE", await OperationsReporter(f.Company));
        var row = Assert.Single(page.GetProperty("items").EnumerateArray());
        var actual = DateTime.SpecifyKind(row.GetProperty("scheduledAtUtc").GetDateTime(), DateTimeKind.Utc);
        Assert.Equal(scheduled.UtcDateTime, actual);
    }
}
