using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using LogisticsERP.Application.Collections;
using LogisticsERP.Application.Assignments;
using LogisticsERP.Application.Delivery;
using LogisticsERP.Application.PostDeliveryReturns;
using LogisticsERP.Application.Shipments;
using LogisticsERP.Application.Sorting;
using LogisticsERP.Application.ShipmentOperations;
using Xunit;

namespace LogisticsERP.Tests;

public sealed partial class AdvancedAuthIntegrationTests
{
    static void ReviewEvidence(string name, object value)
    {
        var directory = Environment.GetEnvironmentVariable("ERP_LIFECYCLE_REVIEW_EVIDENCE");
        if (string.IsNullOrWhiteSpace(directory)) return;
        Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory, name + ".json"), JsonSerializer.Serialize(value, new JsonSerializerOptions { WriteIndented = true }));
    }
    async Task<long> ReviewPay(FinanceFixtureData f, long account, long settlement, decimal amount)
    {
        using var created = await PaymentCreate(f, PaymentBody(account, settlement, amount));
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var id = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt64();
        using var paid = await FinanceChange("payments", id, "confirm", f.Token, created.Headers.ETag!.ToString());
        Assert.Equal(HttpStatusCode.OK, paid.StatusCode);
        Assert.Equal("PAID", (await FinanceRead("settlements", settlement, f.Token)).GetProperty("status").GetString());
        return id;
    }

    [AuthIntegrationFact]
    public async Task LifecycleReview_Courier_Delivery_Refusal_Return_Cash_And_Both_Payouts()
    {
        // Fixture traverses creation, receipt, sorting, assignment, physical
        // handover, departure, delivery/refusal, merchant return and cash receipt
        // through public APIs; business states are not injected by this review.
        var f = await FinanceFixture(fees: true);
        var reports = await ReportingToken(f.Company);
        await AssertFinanciallyConsistent(reports);
        var merchant = await ApprovedSettlement(f);
        Assert.Equal(165m, merchant.Net);
        await ReviewPay(f, f.Account, merchant.Id, merchant.Net);
        var courier = await ApprovedSettlement(f, f.HolderAccount);
        Assert.Equal(14m, courier.Net);
        await ReviewPay(f, f.HolderAccount, courier.Id, courier.Net);
        Assert.Equal(0m, (await FinanceRead("accounts", f.Account, f.Token)).GetProperty("balance").GetDecimal());
        Assert.Equal(0m, (await FinanceRead("accounts", f.HolderAccount, f.Token)).GetProperty("balance").GetDecimal());
        await AssertFinanciallyConsistent(reports);
        var cash = await Report("cash-summary", reports);
        Assert.Equal(200m, cash.GetProperty("goodsHandedOver").GetDecimal());
        Assert.Equal(35m, cash.GetProperty("shippingFeesHandedOver").GetDecimal());
        Assert.Equal(179m, cash.GetProperty("netBankPayments").GetDecimal());
        var operations = await OperationsReporter(f.Company);
        Assert.Equal(0, (await OperationsReport("waiting", operations)).GetProperty("totalCount").GetInt64());
        Assert.Equal(0, (await OperationsReport("custody", operations)).GetProperty("totalCount").GetInt64());
        var summary = await OperationsReport("summary", operations);
        Assert.Equal(2, summary.GetProperty("deliveryAttemptCount").GetInt64());
        Assert.Equal(1, summary.GetProperty("returnRequestCount").GetInt64());
    }

    [AuthIntegrationFact]
    public async Task LifecycleReview_Agent_Paid_Return_Fee_Late_Fee_Handover_And_Payouts()
    {
        var f = await FinanceFixture(fees: true, type: "AGENT", refusedFee: 35);
        var merchant = await ApprovedSettlement(f); Assert.Equal(200m, merchant.Net);
        await ReviewPay(f, f.Account, merchant.Id, merchant.Net);
        var agentFirst = await ApprovedSettlement(f, f.HolderAccount); Assert.Equal(12m, agentFirst.Net);
        await ReviewPay(f, f.HolderAccount, agentFirst.Id, agentFirst.Net);
        var returned = Convert.ToInt64(await Scalar("SELECT ShipmentID FROM ops.Shipment WHERE CompanyID=@id AND CurrentStatusCode='RETURNED_TO_MERCHANT'", ("@id", f.Company)));
        var fee = Convert.ToInt64(await Scalar("SELECT ShippingFeeCollectionID FROM ops.ShippingFeeCollection WHERE ShipmentID=@id", ("@id", returned)));
        var holder = Convert.ToInt64(await Scalar("SELECT AgentID FROM ops.Assignment WHERE ShipmentID=@id AND StatusCode='CONFIRMED'", ("@id", returned)));
        var branch = Convert.ToInt64(await Scalar("SELECT BranchID FROM ops.Shipment WHERE ShipmentID=@id", ("@id", returned)));
        using var handover = await Send(HttpMethod.Post, "/api/v1/cash-handovers", new CashHandoverRequest(Guid.NewGuid(), branch, "AGENT", holder, [], [new(fee, 35)]), f.Token);
        Assert.Equal(HttpStatusCode.Created, handover.StatusCode);
        var hid = (await handover.Content.ReadFromJsonAsync<HandoverDetails>())!.Handover.Id;
        using var sub = await SubmitHandover(hid, f.Token, handover.Headers.ETag!.ToString());
        Assert.Equal(HttpStatusCode.OK, sub.StatusCode);
        using var confirmed = await ConfirmHandover(hid, f.Token, sub.Headers.ETag!.ToString(), 35);
        Assert.Equal(HttpStatusCode.OK, confirmed.StatusCode);
        var agentSecond = await ApprovedSettlement(f, f.HolderAccount); Assert.Equal(12m, agentSecond.Net);
        await ReviewPay(f, f.HolderAccount, agentSecond.Id, agentSecond.Net);
        Assert.Equal(0m, (await FinanceRead("accounts", f.Account, f.Token)).GetProperty("balance").GetDecimal());
        Assert.Equal(0m, (await FinanceRead("accounts", f.HolderAccount, f.Token)).GetProperty("balance").GetDecimal());
        var reports = await ReportingToken(f.Company); await AssertFinanciallyConsistent(reports);
        Assert.Equal(70m, (await Report("cash-summary", reports)).GetProperty("shippingFeesHandedOver").GetDecimal());
    }

    [AuthIntegrationFact]
    public async Task LifecycleReview_Return_After_Merchant_Paid_Refund_And_Payment_Reversal()
    {
        var f = await PostFixtureCreate(); var merchant = await ApprovedSettlement(f.Finance);
        using var created = await PaymentCreate(f.Finance, PaymentBody(f.Finance.Account, merchant.Id, 200));
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var pid = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt64();
        using var paid = await FinanceChange("payments", pid, "confirm", f.Token, created.Headers.ETag!.ToString());
        Assert.Equal(HttpStatusCode.OK, paid.StatusCode);
        var r = await PhysicalPostReturn(f); using var refund = await PostRefund(f, r.Id, r.Tag);
        Assert.Equal(HttpStatusCode.OK, refund.StatusCode);
        await AssertRefund(f, r.Id, 200, 0, 200);
        Assert.Equal(-235m, (await FinanceRead("accounts", f.Finance.Account, f.Token)).GetProperty("balance").GetDecimal());
        using var reversal = await FinanceChange("payments", pid, "reverse", f.Token, paid.Headers.ETag!.ToString());
        Assert.Equal(HttpStatusCode.OK, reversal.StatusCode);
        await AssertRefund(f, r.Id, 200, 200, 0);
        Assert.Equal(-35m, (await FinanceRead("accounts", f.Finance.Account, f.Token)).GetProperty("balance").GetDecimal());
        Assert.Equal(1L, Convert.ToInt64(await Scalar("SELECT COUNT_BIG(*) FROM fin.LedgerEntry WHERE ShipmentID=@id AND SourceEventCode='SHIPPING_SERVICE_EARNED'", ("@id", f.Finance.Shipment))));
        var token = await OperationsReporter(f.Finance.Company);
        var returns = await OperationsReport("returns?returnKind=POST_DELIVERY", token);
        Assert.Equal("CLOSED", Assert.Single(returns.GetProperty("items").EnumerateArray()).GetProperty("status").GetString());
        Assert.DoesNotContain((await OperationsReport("custody", token)).GetProperty("items").EnumerateArray(), x => x.GetProperty("shipmentId").GetInt64() == f.Finance.Shipment);
    }

    [AuthIntegrationFact]
    public async Task LifecycleReview_Unpaid_Merchant_Claim_Refund_Covers_Only_Actual_Goods()
    {
        var f = await PostFixtureCreate(amount: 80); var merchant = await ApprovedSettlement(f.Finance);
        Assert.Equal(80m, merchant.Net);
        var r = await PhysicalPostReturn(f);
        using var refund = await PostRefund(f, r.Id, r.Tag, RefundBody(80)); Assert.Equal(HttpStatusCode.OK, refund.StatusCode);
        await AssertRefund(f, r.Id, 80, 80, 0);
        Assert.Equal(0m, (await FinanceRead("settlements", merchant.Id, f.Token)).GetProperty("netAmount").GetDecimal());
        Assert.Equal(-35m, (await FinanceRead("accounts", f.Finance.Account, f.Token)).GetProperty("balance").GetDecimal());
        Assert.Equal(80m, (await Report("cash-summary", f.Token)).GetProperty("cashCustomerRefunds").GetDecimal());
    }

    // Regression cases discovered by the lifecycle review remain enabled.
    async Task<(PostFixture Return, CashFixtureData Cash, long Collection)> ReviewUnhandedCashReturn()
    {
        var c = await CashFixture(); using var collected = await CollectCash(c);
        Assert.Equal(HttpStatusCode.Created, collected.StatusCode);
        var collection = (await collected.Content.ReadFromJsonAsync<CollectionInfo>())!.Id;
        var token = await RecoveryToken(c.Company);
        var warehouse = Convert.ToInt64(await Scalar("SELECT ReceivingWarehouseID FROM ops.Shipment WHERE ShipmentID=@id", ("@id", c.Shipment)));
        var account = Convert.ToInt64(await Scalar("SELECT FinancialAccountID FROM fin.FinancialAccount WHERE CompanyID=@id AND AccountTypeCode='MERCHANT_PAYABLE'", ("@id", c.Company)));
        return (new(new(c.Company, account, 0, token, c.Shipment), token, collected.Headers.ETag!.ToString(), c.Holder, warehouse), c with { Token = token, Tag = collected.Headers.ETag!.ToString() }, collection);
    }

    [AuthIntegrationFact]
    public async Task LifecycleReview_Regression_Goods_Cash_Can_Be_Handed_Over_After_Physical_Return()
    {
        var f = await ReviewUnhandedCashReturn(); await PhysicalPostReturn(f.Return);
        using var handover = await CreateHandover(f.Cash, HandoverBody(f.Cash, new HandoverLineRequest(f.Collection, 200)));
        ReviewEvidence("late-goods-handover", new { shipment = f.Cash.Shipment, expectedStatus = 201, actualStatus = (int)handover.StatusCode, problem = await handover.Content.ReadAsStringAsync() });
        Assert.Equal(HttpStatusCode.Created, handover.StatusCode);
    }

    [AuthIntegrationFact]
    public async Task LifecycleReview_Regression_Pending_Cash_Handover_Can_Confirm_After_Physical_Return()
    {
        var f = await ReviewUnhandedCashReturn();
        using var handover = await CreateHandover(f.Cash, HandoverBody(f.Cash, new HandoverLineRequest(f.Collection, 200)));
        Assert.Equal(HttpStatusCode.Created, handover.StatusCode);
        var hid = (await handover.Content.ReadFromJsonAsync<HandoverDetails>())!.Handover.Id;
        using var submitted = await SubmitHandover(hid, f.Cash.Token, handover.Headers.ETag!.ToString());
        Assert.Equal(HttpStatusCode.OK, submitted.StatusCode);
        await PhysicalPostReturn(f.Return);
        using var confirmed = await ConfirmHandover(hid, f.Cash.Token, submitted.Headers.ETag!.ToString());
        ReviewEvidence("pending-goods-handover", new { shipment = f.Cash.Shipment, handover = hid, expectedStatus = 200, actualStatus = (int)confirmed.StatusCode, problem = await confirmed.Content.ReadAsStringAsync() });
        Assert.Equal(HttpStatusCode.OK, confirmed.StatusCode);
    }

    [AuthIntegrationFact]
    public async Task LifecycleReview_Regression_Successful_Free_Shipping_Still_Creates_Regional_Entitlement()
    {
        var f = await FreeShippingFixture();
        Assert.Equal(0m, (await ReadFee(f.Shipment, f.Token)).FeeDue);
        Assert.Equal(7m, (await ReadFee(f.Shipment, f.Token)).HolderShare);
        Assert.Equal(1L, Convert.ToInt64(await Scalar("SELECT COUNT_BIG(*) FROM fin.LedgerEntry WHERE ShipmentID=@id AND SourceEventCode='SHIPPING_SERVICE_EARNED' AND CreditAmount=7", ("@id", f.Shipment))));
        await AssertFinanciallyConsistent(await ReportingToken(f.Company));
        var account = Convert.ToInt64(await Scalar("SELECT FinancialAccountID FROM fin.FinancialAccount WHERE CompanyID=@company AND AccountTypeCode='COURIER_PAYABLE'", ("@company", f.Company)));
        var finance = new FinanceFixtureData(f.Company, account, account, f.Token, f.Shipment);
        var settlement = await ApprovedSettlement(finance); Assert.Equal(7m, settlement.Net);
        await ReviewPay(finance, account, settlement.Id, 7);
        Assert.Equal(0m, (await FinanceRead("accounts", account, f.Token)).GetProperty("balance").GetDecimal());
        Assert.Equal(0L, Convert.ToInt64(await Scalar("SELECT COUNT_BIG(*) FROM ops.ShippingFeeCollection WHERE ShipmentID=@id", ("@id", f.Shipment))));
    }

    async Task<(long Company, long Shipment, string Token, string Tag)> FreeShippingFixture(string type = "COURIER", decimal cost = 7, bool delivered = true)
    {
        var f = await ShipmentFixture(withPrice: false);
        using var replacement = await Send(HttpMethod.Post, $"/api/v1/pricing/merchants/{f.Body.MerchantId}",
            PriceBody(f.Body.GovernorateId, f.Body.AreaId, DateTimeOffset.UtcNow.AddDays(-1), fee: 0), f.Token);
        Assert.Equal(HttpStatusCode.Created, replacement.StatusCode);
        var codes = AssignmentCodes.Concat(DeliveryCodes).Concat(PartyCodes).Concat(PriceCodes).Concat(FeeCodes).Concat(FinanceCodes).Concat(ShipmentCodes).Concat(["OPS_SHIPMENTS_RECEIVE", "OPS_SORTING_CREATE", "OPS_SORTING_READ"]).ToArray();
        var token = (await Login(await NewUser(f.Company, codes))).AccessToken;
        using var created = await Send(HttpMethod.Post, "/api/v1/shipments", f.Body, token);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var ship = (await created.Content.ReadFromJsonAsync<ShipmentCreated>())!.Shipment;
        var warehouse = await NewWarehouse(ship.BranchId, "FREE_REVIEW");
        using var received = await ReceiveShipment(ship.Id, warehouse, token, created.Headers.ETag!.ToString());
        Assert.Equal(HttpStatusCode.OK, received.StatusCode);
        ship = (await received.Content.ReadFromJsonAsync<ShipmentInfo>())!;
        using var sorted = await Send(HttpMethod.Post, "/api/v1/sorting/batches", SortBody(warehouse, ship), token);
        Assert.Equal(HttpStatusCode.Created, sorted.StatusCode);
        var party = await CreateParty(type == "COURIER" ? "couriers" : "agents", token, "FREE_HOLDER", ship.BranchId);
        if (type == "COURIER")
            await Scalar("INSERT party.CourierCoverage(CourierID,GovernorateID,AreaID) VALUES(@id,@gov,NULL)", ("@id", party.Value.Id), ("@gov", ship.GovernorateId));
        else
            await Scalar("INSERT party.AgentCoverage(AgentID,GovernorateID,AreaID) VALUES(@id,@gov,@area);INSERT party.AgentBranch(AgentID,BranchID) VALUES(@id,@branch)", ("@id", party.Value.Id), ("@gov", ship.GovernorateId), ("@area", ship.AreaId), ("@branch", ship.BranchId));
        using var price = await Send(HttpMethod.Post, type == "COURIER" ? "/api/v1/pricing/couriers" : $"/api/v1/pricing/agents/{party.Value.Id}", PriceBody(ship.GovernorateId, ship.AreaId, DateTimeOffset.UtcNow.AddDays(-1), fee: cost), token);
        Assert.Equal(HttpStatusCode.Created, price.StatusCode);
        using var current = await Send(HttpMethod.Get, $"/api/v1/shipments/{ship.Id}", token: token);
        ship = (await current.Content.ReadFromJsonAsync<ShipmentInfo>())!;
        using var assigned = await AssignShipment(ship, type, party.Value.Id, token);
        Assert.Equal(HttpStatusCode.Created, assigned.StatusCode);
        var aid = (await assigned.Content.ReadFromJsonAsync<AssignmentMutation>())!.Assignment.Id;
        using var confirm = await ConfirmAssignment(ship.Id, aid, token, assigned.Headers.ETag!.ToString());
        Assert.Equal(HttpStatusCode.OK, confirm.StatusCode);
        using var dispatched = await Dispatch(ship.Id, token, confirm.Headers.ETag!.ToString());
        Assert.Equal(HttpStatusCode.OK, dispatched.StatusCode);
        using var attempted = await Attempt(ship.Id, token, dispatched.Headers.ETag!.ToString(), delivered ? "DELIVERED" : "CUSTOMER_REFUSED", delivered ? "Customer" : null, "Service finished");
        Assert.Equal(HttpStatusCode.Created, attempted.StatusCode);
        return (f.Company, ship.Id, token, attempted.Headers.ETag!.ToString());
    }

    [AuthIntegrationFact]
    public async Task LifecycleReview_Regression_Missing_From_Merchant_Can_Cancel_Before_Receipt()
    {
        var f = await ReceivingFixture(); var token = await RecoveryToken(f.Company);
        // This existing reference status has no API producer. Seed a legacy
        // unreceived shipment state only in the guarded integration fixture.
        await Scalar("IF DB_NAME()<>'LogisticsERP_UpgradeValidation' THROW 60701,'Wrong database.',1; UPDATE ops.Shipment SET CurrentStatusCode='MISSING_FROM_MERCHANT' WHERE ShipmentID=@id", ("@id", f.Shipment.Id));
        using var read = await Send(HttpMethod.Get, $"/api/v1/shipments/{f.Shipment.Id}", token: token);
        Assert.Equal(HttpStatusCode.OK, read.StatusCode);
        using var cancelled = await Send(HttpMethod.Patch, $"/api/v1/shipments/{f.Shipment.Id}/cancel", new ShipmentCancelRequest("Merchant cancelled missing shipment before receipt"), token, read.Headers.ETag!.ToString());
        ReviewEvidence("missing-shipment-cancellation", new { shipment = f.Shipment.Id, status = "MISSING_FROM_MERCHANT", expectedStatus = 200, actualStatus = (int)cancelled.StatusCode, problem = await cancelled.Content.ReadAsStringAsync() });
        Assert.Equal(HttpStatusCode.OK, cancelled.StatusCode);
    }
}

