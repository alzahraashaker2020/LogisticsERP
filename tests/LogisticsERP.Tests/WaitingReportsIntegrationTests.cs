using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using LogisticsERP.Application.Assignments;
using LogisticsERP.Application.Delivery;
using Xunit;

namespace LogisticsERP.Tests;

public sealed partial class AdvancedAuthIntegrationTests
{
    async Task AgeWaitingHistory(long shipment, int hours) => await Scalar(
        // History stores whole seconds; truncate rather than round so the exact
        // 24-hour fixture never lands a fraction of a second in the future.
        "DECLARE @clock datetime2(7)=SYSUTCDATETIME(); UPDATE ops.ShipmentStatusHistory SET ChangedAt=DATEADD(hour,-@hours,DATEADD(nanosecond,-DATEPART(nanosecond,@clock),@clock)) WHERE ShipmentID=@id",
        ("@hours", hours), ("@id", shipment));

    [AuthIntegrationFact]
    public async Task WaitingReports_Empty_Company_And_Swagger()
    {
        await Init(); var token = await OperationsReporter(await Company());
        var r = await OperationsReport("waiting", token);
        Assert.Equal(0, r.GetProperty("totalCount").GetInt64());
        Assert.Empty(r.GetProperty("countsByStage").EnumerateArray());
        Assert.Empty(ExportRows(await OperationsExport("waiting", token)));
        using var swagger = await Send(HttpMethod.Get, "/swagger/v1/swagger.json");
        var paths = (await swagger.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("paths");
        Assert.True(paths.TryGetProperty("/api/v1/reports/operations/waiting", out _));
        Assert.True(paths.TryGetProperty("/api/v1/reports/operations/waiting/export", out _));
    }

    [AuthIntegrationFact]
    public async Task WaitingReports_Receipt_Then_Sorting_Uses_Current_Stage()
    {
        var f = await ReceivingFixture(); var token = await OperationsReporter(f.Company);
        var before = Assert.Single((await OperationsReport("waiting", token)).GetProperty("items").EnumerateArray());
        Assert.Equal("RECEIPT", before.GetProperty("stage").GetString());
        using var receive = await ReceiveShipment(f.Shipment.Id, f.Warehouse, f.Token, f.Tag);
        Assert.Equal(HttpStatusCode.OK, receive.StatusCode);
        var after = Assert.Single((await OperationsReport("waiting", token)).GetProperty("items").EnumerateArray());
        Assert.Equal("SORTING", after.GetProperty("stage").GetString());
        Assert.Equal("STATUS_HISTORY", after.GetProperty("waitingSinceSource").GetString());
        Assert.False(after.GetProperty("isOverdue").GetBoolean());
    }

    [AuthIntegrationFact]
    public async Task WaitingReports_Assignment_Handover_Dispatch_And_Delivery_Transitions()
    {
        var f = await AssignmentFixture(); var token = await OperationsReporter(f.Company);
        Assert.Equal(2, (await OperationsReport("waiting?waitingStage=ASSIGNMENT", token)).GetProperty("totalCount").GetInt64());
        using var assign = await AssignShipment(f.First, "AGENT", f.Agent, f.Token);
        Assert.Equal(HttpStatusCode.Created, assign.StatusCode);
        var a = (await assign.Content.ReadFromJsonAsync<AssignmentMutation>())!;
        var handover = Assert.Single((await OperationsReport("waiting?waitingStage=HANDOVER", token)).GetProperty("items").EnumerateArray());
        Assert.Equal("WAREHOUSE", handover.GetProperty("holderType").GetString());
        using var confirm = await ConfirmAssignment(f.First.Id, a.Assignment.Id, f.Token, assign.Headers.ETag!.ToString());
        Assert.Equal(HttpStatusCode.OK, confirm.StatusCode);
        var dispatch = Assert.Single((await OperationsReport("waiting?waitingStage=DISPATCH", token)).GetProperty("items").EnumerateArray());
        Assert.Equal("AGENT", dispatch.GetProperty("holderType").GetString());
        Assert.Equal(f.Agent, dispatch.GetProperty("holderId").GetInt64());
    }

    [AuthIntegrationFact]
    public async Task WaitingReports_Delivery_24Hours_And_Completed_Shipment_Leaves_Queue()
    {
        var f = await DeliveryFixture(); var token = await OperationsReporter(f.Company);
        using var dispatch = await Dispatch(f.Shipment, f.Token, f.Tag);
        Assert.Equal(HttpStatusCode.OK, dispatch.StatusCode);
        await AgeWaitingHistory(f.Shipment, 23);
        Assert.Equal(0, (await OperationsReport("waiting?overdueOnly=true", token)).GetProperty("totalCount").GetInt64());
        await AgeWaitingHistory(f.Shipment, 24);
        var overdue = Assert.Single((await OperationsReport("waiting?overdueOnly=true", token)).GetProperty("items").EnumerateArray());
        Assert.Equal(f.Shipment, overdue.GetProperty("id").GetInt64());
        Assert.True(overdue.GetProperty("isOverdue").GetBoolean());
        Assert.Equal("DELIVERY_24H", overdue.GetProperty("deadlineReason").GetString());
        Assert.InRange(overdue.GetProperty("overdueSeconds").GetInt64(), 0, 120);
        using var delivered = await Attempt(f.Shipment, f.Token, dispatch.Headers.ETag!.ToString());
        Assert.Equal(HttpStatusCode.Created, delivered.StatusCode);
        Assert.Equal(0, (await OperationsReport("waiting?waitingStage=DELIVERY_ATTEMPT", token)).GetProperty("totalCount").GetInt64());
    }

    [AuthIntegrationFact]
    public async Task WaitingReports_Failed_Attempt_Resets_Current_Timer_And_Redispatch_Deadline()
    {
        var f = await DeliveryFixture(); var token = await OperationsReporter(f.Company);
        using var dispatch = await Dispatch(f.Shipment, f.Token, f.Tag);
        await AgeWaitingHistory(f.Shipment, 48);
        using var failed = await Attempt(f.Shipment, f.Token, dispatch.Headers.ETag!.ToString(), "OTHER", null, "Retry");
        Assert.Equal(HttpStatusCode.Created, failed.StatusCode);
        var row = Assert.Single((await OperationsReport("waiting?waitingStage=DISPATCH", token)).GetProperty("items").EnumerateArray());
        Assert.InRange(row.GetProperty("waitingSeconds").GetInt64(), 0, 120);
        Assert.False(row.GetProperty("isOverdue").GetBoolean());
        using var again = await Dispatch(f.Shipment, f.Token, failed.Headers.ETag!.ToString());
        Assert.Equal(HttpStatusCode.OK, again.StatusCode);
        Assert.Equal(0, (await OperationsReport("waiting?overdueOnly=true", token)).GetProperty("totalCount").GetInt64());
    }

    [AuthIntegrationFact]
    public async Task WaitingReports_Future_And_Past_Redelivery_Schedules_Are_Distinct()
    {
        var f = await DeliveryFixture(); var token = await OperationsReporter(f.Company);
        using var dispatch = await Dispatch(f.Shipment, f.Token, f.Tag);
        using var scheduled = await Send(HttpMethod.Post, $"/api/v1/shipments/{f.Shipment}/delivery-attempts",
            new DeliveryAttemptRequest("RESCHEDULE", null, "Tomorrow", DateTimeOffset.UtcNow.AddDays(1)), f.Token, dispatch.Headers.ETag!.ToString());
        Assert.Equal(HttpStatusCode.Created, scheduled.StatusCode);
        var future = Assert.Single((await OperationsReport("waiting?waitingStage=DISPATCH", token)).GetProperty("items").EnumerateArray());
        Assert.Equal("FUTURE", future.GetProperty("scheduleState").GetString());
        Assert.False(future.GetProperty("isOverdue").GetBoolean());
        await Scalar("UPDATE z SET ScheduledAt=DATEADD(hour,-2,SYSUTCDATETIME()) FROM ops.ApiDeliverySchedule z JOIN ops.DeliveryAttempt d ON d.DeliveryAttemptID=z.DeliveryAttemptID WHERE d.ShipmentID=@id", ("@id", f.Shipment));
        var past = Assert.Single((await OperationsReport("waiting?overdueOnly=true", token)).GetProperty("items").EnumerateArray());
        Assert.Equal("DUE", past.GetProperty("scheduleState").GetString());
        Assert.Equal("REDELIVERY_SCHEDULE", past.GetProperty("deadlineReason").GetString());
        Assert.InRange(past.GetProperty("overdueSeconds").GetInt64(), 7200, 7320);
        using var again = await Dispatch(f.Shipment, f.Token, scheduled.Headers.ETag!.ToString());
        using var failed = await Attempt(f.Shipment, f.Token, again.Headers.ETag!.ToString(), "OTHER", null, "New attempt");
        Assert.Equal(HttpStatusCode.Created, failed.StatusCode);
        var latest = Assert.Single((await OperationsReport("waiting?waitingStage=DISPATCH", token)).GetProperty("items").EnumerateArray());
        Assert.Equal("UNSCHEDULED", latest.GetProperty("scheduleState").GetString());
        Assert.False(latest.GetProperty("isOverdue").GetBoolean());
    }

    [AuthIntegrationFact]
    public async Task WaitingReports_Old_Rows_Stage_Filter_Age_And_Stable_Paging()
    {
        var f = await AssignmentFixture(); var token = await OperationsReporter(f.Company);
        await Scalar("UPDATE ops.ShipmentStatusHistory SET ChangedAt='2026-01-10T00:00:00' WHERE ShipmentID IN(@a,@b)", ("@a", f.First.Id), ("@b", f.Second.Id));
        var first = await OperationsReport($"waiting?waitingStage=ASSIGNMENT&minWaitingHours=24&branchId={f.First.BranchId}&merchantId={f.First.MerchantId}&governorateId={f.First.GovernorateId}&areaId={f.First.AreaId}&status=SORTED&pageSize=1", token);
        Assert.Equal(2, first.GetProperty("totalCount").GetInt64());
        Assert.Equal(f.First.Id, Assert.Single(first.GetProperty("items").EnumerateArray()).GetProperty("id").GetInt64());
        Assert.Equal(2, Assert.Single(first.GetProperty("countsByStage").EnumerateArray()).GetProperty("count").GetInt64());
        var second = await OperationsReport("waiting?pageSize=1&page=2", token);
        Assert.Equal(f.Second.Id, Assert.Single(second.GetProperty("items").EnumerateArray()).GetProperty("id").GetInt64());
        Assert.Equal(2, (await OperationsReport("waiting?from=2026-01-10&to=2026-01-10", token)).GetProperty("totalCount").GetInt64());
        Assert.Equal(0, (await OperationsReport("waiting?from=2026-01-11&to=2026-01-11", token)).GetProperty("totalCount").GetInt64());
        Assert.Equal(2, (await OperationsReport("waiting?overdueOnly=false", token)).GetProperty("totalCount").GetInt64());
    }

    [AuthIntegrationFact]
    public async Task WaitingReports_Return_Stages_And_Terminal_States()
    {
        var f = await AssignmentFixture(); var token = await OperationsReporter(f.Company);
        foreach (var (status, stage) in new[] { ("MISSING_FROM_MERCHANT", "RECEIPT_EXCEPTION"), ("CUSTOMER_REFUSED", "RETURN_REVIEW"), ("RETURN_REQUESTED", "RETURN_REVIEW"), ("RETURN_APPROVED", "RETURN_START"), ("RETURN_IN_PROGRESS", "RETURN_TRANSPORT"), ("RETURNED_TO_WAREHOUSE", "MERCHANT_HANDOVER") })
        {
            await Scalar("UPDATE ops.Shipment SET CurrentStatusCode=@s WHERE ShipmentID=@id", ("@s", status), ("@id", f.First.Id));
            var row = Assert.Single((await OperationsReport("waiting?waitingStage=" + stage, token)).GetProperty("items").EnumerateArray());
            Assert.Equal(f.First.Id, row.GetProperty("id").GetInt64());
            Assert.Equal("CREATED_AT_FALLBACK", row.GetProperty("waitingSinceSource").GetString());
        }
        foreach (var status in new[] { "CANCELLED", "DELIVERED", "RETURNED_TO_MERCHANT" })
        {
            await Scalar("UPDATE ops.Shipment SET CurrentStatusCode=@s WHERE ShipmentID=@id", ("@s", status), ("@id", f.First.Id));
            Assert.Equal(1, (await OperationsReport("waiting", token)).GetProperty("totalCount").GetInt64());
        }
    }

    [AuthIntegrationFact]
    public async Task WaitingReports_Unknown_Dispatch_Time_Is_Not_Falsely_Overdue()
    {
        var f = await DeliveryFixture(); var token = await OperationsReporter(f.Company);
        await Scalar("UPDATE ops.Shipment SET CurrentStatusCode='OUT_FOR_DELIVERY',CreatedAt=DATEADD(day,-10,SYSUTCDATETIME()) WHERE ShipmentID=@id", ("@id", f.Shipment));
        var row = Assert.Single((await OperationsReport("waiting?waitingStage=DELIVERY_ATTEMPT", token)).GetProperty("items").EnumerateArray());
        Assert.Equal("CREATED_AT_FALLBACK", row.GetProperty("waitingSinceSource").GetString());
        Assert.False(row.GetProperty("isOverdue").GetBoolean());
        Assert.False(row.TryGetProperty("dueAtUtc", out _));
    }

    [AuthIntegrationFact]
    public async Task WaitingReports_Validation_Company_Isolation_And_Party_Block()
    {
        var f = await AssignmentFixture(); var token = await OperationsReporter(f.Company);
        foreach (var path in new[] { "waiting?waitingStage=BAD", "waiting?minWaitingHours=-1", "waiting?minWaitingHours=87601", "waiting?overdueOnly=bad", "waiting?returnKind=PRE_DELIVERY", "waiting?page=0", "waiting?status=BAD", "waiting?from=2026-01-11&to=2026-01-10", "waiting?from=2020-01-01&to=2026-01-01", "shipments?minWaitingHours=1", "custody?overdueOnly=true" })
        {
            using var bad = await Send(HttpMethod.Get, "/api/v1/reports/operations/" + path, token: token);
            Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
        }
        var other = await OperationsReporter(await Company());
        Assert.Equal(0, (await OperationsReport("waiting?companyId=" + f.Company, other)).GetProperty("totalCount").GetInt64());
        using var foreign = await Send(HttpMethod.Get, "/api/v1/reports/operations/waiting?branchId=" + f.First.BranchId, token: other);
        Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
        var bound = await Linked(f.Company, "COURIER", f.Courier, ["OPS_REPORTS_READ"]);
        var denied = (await Login(await NewUser(f.Company, "OPS_SHIPMENTS_READ"))).AccessToken;
        foreach (var suffix in new[] { "", "/export" })
        {
            using var no = await Send(HttpMethod.Get, "/api/v1/reports/operations/waiting" + suffix, token: denied);
            Assert.Equal(HttpStatusCode.Forbidden, no.StatusCode);
            using var party = await Send(HttpMethod.Get, "/api/v1/reports/operations/waiting" + suffix, token: bound.Token);
            Assert.Equal(HttpStatusCode.Forbidden, party.StatusCode);
            using var anon = await Send(HttpMethod.Get, "/api/v1/reports/operations/waiting" + suffix);
            Assert.Equal(HttpStatusCode.Unauthorized, anon.StatusCode);
        }
    }

    [AuthIntegrationFact]
    public async Task WaitingReports_Export_All_Filtered_Rows_And_10000_Limit()
    {
        var f = await AssignmentFixture(); var token = await OperationsReporter(f.Company);
        await BulkReportShipments(f.First.Id, 26);
        var bytes = await OperationsExport("waiting?waitingStage=ASSIGNMENT", token);
        Assert.Equal(28, ExportRows(bytes).Count);
        var first = ExportRows(bytes)[0];
        Assert.Equal("انتظار الإسناد", OperationsExportTests.Text(first.Elements(OperationsExportTests.SheetNs + "c").Single(x => x.Attribute("r")!.Value == "E8")));
        ExportSample("waiting", bytes);
        await BulkReportShipments(f.First.Id, 9972);
        Assert.Equal(10000, ExportRows(await OperationsExport("waiting", token)).Count);
        await BulkReportShipments(f.First.Id, 1);
        using var tooMany = await Send(HttpMethod.Get, "/api/v1/reports/operations/waiting/export", token: token);
        Assert.Equal((HttpStatusCode)413, tooMany.StatusCode);
        Assert.Equal(10001, (await OperationsReport("waiting", token)).GetProperty("totalCount").GetInt64());
        Assert.Empty(ExportRows(await OperationsExport("waiting?overdueOnly=true", token)));
    }

    [AuthIntegrationFact]
    public async Task WaitingReports_Reads_Do_Not_Write_Business_Data()
    {
        var f = await AssignmentFixture(); var token = await OperationsReporter(f.Company);
        var version = (byte[])(await Scalar("SELECT RowVersion FROM ops.Shipment WHERE ShipmentID=@id", ("@id", f.First.Id)))!;
        var audit = await Scalar("SELECT COUNT_BIG(*) FROM admin.AuditLog WHERE CompanyID=@id", ("@id", f.Company));
        var ledger = await Scalar("SELECT COUNT_BIG(*) FROM fin.LedgerEntry WHERE ShipmentID=@id", ("@id", f.First.Id));
        await OperationsReport("waiting", token); await OperationsExport("waiting", token);
        Assert.Equal(version, (byte[])(await Scalar("SELECT RowVersion FROM ops.Shipment WHERE ShipmentID=@id", ("@id", f.First.Id)))!);
        Assert.Equal(audit, await Scalar("SELECT COUNT_BIG(*) FROM admin.AuditLog WHERE CompanyID=@id", ("@id", f.Company)));
        Assert.Equal(ledger, await Scalar("SELECT COUNT_BIG(*) FROM fin.LedgerEntry WHERE ShipmentID=@id", ("@id", f.First.Id)));
    }
}
