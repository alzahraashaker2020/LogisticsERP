using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using LogisticsERP.Application.Collections;
using LogisticsERP.Application.ShipmentOperations;
using LogisticsERP.Application.ShippingFees;
using Xunit;

namespace LogisticsERP.Tests;

public sealed partial class AdvancedAuthIntegrationTests
{
    async Task<(long Id, string Tag)> FixSubmitCash(CashFixtureData cash, long collection, long? fee = null)
    {
        var body = HandoverBody(cash, new HandoverLineRequest(collection, 200));
        if (fee is not null) body = body with { ShippingFeeLines = [new(fee.Value, 35)] };
        using var h = await CreateHandover(cash, body); Assert.Equal(HttpStatusCode.Created, h.StatusCode);
        var id = (await h.Content.ReadFromJsonAsync<HandoverDetails>())!.Handover.Id;
        using var sub = await SubmitHandover(id, cash.Token, h.Headers.ETag!.ToString()); Assert.Equal(HttpStatusCode.OK, sub.StatusCode);
        return (id, sub.Headers.ETag!.ToString());
    }

    [AuthIntegrationFact]
    public async Task LifecycleFix_Mixed_Cash_After_Refund_Offsets_Goods_Without_Phantom_Payment()
    {
        var f = await ReviewUnhandedCashReturn();
        using var fee = await CollectFee(f.Cash.Shipment, f.Return.Token, f.Return.Tag);
        Assert.Equal(HttpStatusCode.Created, fee.StatusCode);
        var fid = (await fee.Content.ReadFromJsonAsync<ShippingFeeInfo>())!.Id;
        var r = await PhysicalPostReturn(f.Return with { Tag = fee.Headers.ETag!.ToString() });
        var refundBody = RefundBody(); using var refunded = await PostRefund(f.Return, r.Id, r.Tag, refundBody);
        Assert.Equal(HttpStatusCode.OK, refunded.StatusCode);
        var h = await FixSubmitCash(f.Cash, f.Collection, fid);
        using var confirmed = await ConfirmHandover(h.Id, f.Cash.Token, h.Tag, 235); Assert.Equal(HttpStatusCode.OK, confirmed.StatusCode);
        var settlement = await ApprovedSettlement(f.Return.Finance); Assert.Equal(0m, settlement.Net);
        await AssertRefund(f.Return, r.Id, 200, 0, 0);
        Assert.Equal(0m, (await FinanceRead("accounts", f.Return.Finance.Account, f.Cash.Token)).GetProperty("balance").GetDecimal());
        Assert.Equal(0L, Convert.ToInt64(await Scalar("SELECT COUNT_BIG(*) FROM fin.Payment p JOIN fin.FinancialAccount a ON a.FinancialAccountID=p.FinancialAccountID WHERE a.CompanyID=@id", ("@id", f.Cash.Company))));
        using var retry = await PostRefund(f.Return, r.Id, r.Tag, refundBody); Assert.Equal(HttpStatusCode.OK, retry.StatusCode);
        using var duplicate = await CreateHandover(f.Cash, HandoverBody(f.Cash, new HandoverLineRequest(f.Collection, 200)));
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        var cash = await Report("cash-summary", f.Return.Token);
        Assert.Equal(0m, cash.GetProperty("currentUnhandedGoods").GetDecimal());
        Assert.Equal(0m, cash.GetProperty("currentUnhandedShipping").GetDecimal());
        Assert.Equal(35m, cash.GetProperty("recordedCashMovement").GetDecimal());
    }

    [AuthIntegrationFact]
    public async Task LifecycleFix_Goods_Cash_Before_Refund_Does_Not_Unfreeze_Merchant_Payout()
    {
        var f = await ReviewUnhandedCashReturn(); var r = await PhysicalPostReturn(f.Return);
        var h = await FixSubmitCash(f.Cash, f.Collection);
        using var confirmed = await ConfirmHandover(h.Id, f.Cash.Token, h.Tag); Assert.Equal(HttpStatusCode.OK, confirmed.StatusCode);
        using var frozen = await SettlementCreate(f.Return.Finance); Assert.Equal(HttpStatusCode.Conflict, frozen.StatusCode);
        using var refund = await PostRefund(f.Return, r.Id, r.Tag); Assert.Equal(HttpStatusCode.OK, refund.StatusCode);
        var settlement = await ApprovedSettlement(f.Return.Finance); Assert.Equal(0m, settlement.Net);
        Assert.Equal(-35m, (await FinanceRead("accounts", f.Return.Finance.Account, f.Cash.Token)).GetProperty("balance").GetDecimal());
        await AssertFinanciallyConsistent(f.Return.Token);
    }

    [AuthIntegrationFact]
    public async Task LifecycleFix_Concurrent_Refund_And_Cash_Confirmation_Conserve_Amounts()
    {
        var f = await ReviewUnhandedCashReturn(); var h = await FixSubmitCash(f.Cash, f.Collection);
        var r = await PhysicalPostReturn(f.Return);
        var results = await Task.WhenAll(ConfirmHandover(h.Id, f.Cash.Token, h.Tag), PostRefund(f.Return, r.Id, r.Tag));
        try { Assert.All(results, x => Assert.Equal(HttpStatusCode.OK, x.StatusCode)); }
        finally { foreach (var x in results) x.Dispose(); }
        var settlement = await ApprovedSettlement(f.Return.Finance); Assert.Equal(0m, settlement.Net);
        Assert.Equal(200m, Convert.ToDecimal(await Scalar("SELECT SUM(EligibleAmount) FROM fin.SettlementEligibilityAllocation WHERE CollectionID=@id", ("@id", f.Collection))));
        Assert.Equal(1L, Convert.ToInt64(await Scalar("SELECT COUNT_BIG(*) FROM ops.CustomerRefund WHERE ShipmentID=@id", ("@id", f.Cash.Shipment))));
        await AssertFinanciallyConsistent(f.Return.Token);
    }

    [AuthIntegrationFact]
    public async Task LifecycleFix_Return_Handover_Audit_Failure_Rolls_Back_Eligibility()
    {
        var f = await ReviewUnhandedCashReturn(); var h = await FixSubmitCash(f.Cash, f.Collection);
        var r = await PhysicalPostReturn(f.Return); using var refund = await PostRefund(f.Return, r.Id, r.Tag);
        Assert.Equal(HttpStatusCode.OK, refund.StatusCode);
        var trigger = "IT_FailLateCash_" + Guid.NewGuid().ToString("N");
        try
        {
            await Scalar($"CREATE TRIGGER admin.[{trigger}] ON admin.AuditLog AFTER INSERT AS BEGIN IF EXISTS(SELECT 1 FROM inserted WHERE CompanyID={f.Cash.Company} AND EntityType='ops.CashHandover' AND ActionCode='CONFIRM') THROW 51000,'Injected late handover audit failure',1; END");
            using var failed = await ConfirmHandover(h.Id, f.Cash.Token, h.Tag); Assert.Equal(HttpStatusCode.InternalServerError, failed.StatusCode);
            Assert.Equal("SUBMITTED", await Scalar("SELECT StatusCode FROM ops.CashHandover WHERE CashHandoverID=@id", ("@id", h.Id)));
            Assert.Equal(0L, Convert.ToInt64(await Scalar("SELECT COUNT_BIG(*) FROM fin.SettlementEligibilityAllocation WHERE CollectionID=@id", ("@id", f.Collection))));
        }
        finally { await Scalar($"DROP TRIGGER IF EXISTS admin.[{trigger}]"); }
        using var success = await ConfirmHandover(h.Id, f.Cash.Token, h.Tag); Assert.Equal(HttpStatusCode.OK, success.StatusCode);
        await AssertFinanciallyConsistent(f.Return.Token);
    }

    [AuthIntegrationFact]
    public async Task LifecycleFix_Handover_Rejects_A_Collection_With_Wrong_Historical_Attempt()
    {
        var f = await ReviewUnhandedCashReturn(); await PhysicalPostReturn(f.Return);
        try
        {
            await Scalar("UPDATE ops.DeliveryAttempt SET ResultCode='OTHER' WHERE DeliveryAttemptID=@id", ("@id", f.Cash.Attempt));
            using var bad = await CreateHandover(f.Cash, HandoverBody(f.Cash, new HandoverLineRequest(f.Collection, 200)));
            Assert.Equal(HttpStatusCode.Conflict, bad.StatusCode);
        }
        finally { await Scalar("UPDATE ops.DeliveryAttempt SET ResultCode='DELIVERED' WHERE DeliveryAttemptID=@id", ("@id", f.Cash.Attempt)); }
    }

    [AuthIntegrationFact]
    public async Task LifecycleFix_Free_Shipping_Agent_Can_Settle_And_Pay_Without_Fake_Cash()
    {
        var f = await FreeShippingFixture("AGENT", 12);
        var account = Convert.ToInt64(await Scalar("SELECT FinancialAccountID FROM fin.FinancialAccount WHERE CompanyID=@id AND AccountTypeCode='AGENT_PAYABLE'", ("@id", f.Company)));
        var finance = new FinanceFixtureData(f.Company, account, account, f.Token, f.Shipment);
        var s = await ApprovedSettlement(finance); Assert.Equal(12m, s.Net);
        await ReviewPay(finance, account, s.Id, 12);
        Assert.Equal(0m, (await FinanceRead("accounts", account, f.Token)).GetProperty("balance").GetDecimal());
        Assert.Equal(0L, Convert.ToInt64(await Scalar("SELECT COUNT_BIG(*) FROM ops.ShippingFeeCollection WHERE ShipmentID=@id", ("@id", f.Shipment))));
        await AssertFinanciallyConsistent(await ReportingToken(f.Company));
    }

    [AuthIntegrationFact]
    public async Task LifecycleFix_Free_Shipping_Zero_Cost_Has_No_Phantom_Ledger()
    {
        var f = await FreeShippingFixture(cost: 0);
        Assert.Equal(1L, Convert.ToInt64(await Scalar("SELECT COUNT_BIG(*) FROM fin.ApiShippingCharge WHERE ShipmentID=@id AND FeeDue=0 AND HolderShare=0", ("@id", f.Shipment))));
        Assert.Equal(0L, Convert.ToInt64(await Scalar("SELECT COUNT_BIG(*) FROM fin.LedgerEntry WHERE ShipmentID=@id", ("@id", f.Shipment))));
        await AssertFinanciallyConsistent(await ReportingToken(f.Company));
    }

    [AuthIntegrationFact]
    public async Task LifecycleFix_Reconciliation_Detects_A_Completely_Missing_Service_Charge()
    {
        var f = await FreeShippingFixture(); var token = await ReportingToken(f.Company);
        try
        {
            await Scalar("DELETE FROM fin.ApiShippingCharge WHERE ShipmentID=@id", ("@id", f.Shipment));
            var report = await Report("reconciliation", token); Assert.False(report.GetProperty("isConsistent").GetBoolean());
            Assert.Contains(report.GetProperty("items").EnumerateArray(), x => x.GetProperty("code").GetString() == "SHIPPING_CHARGE_MISSING" && x.GetProperty("entityId").GetInt64() == f.Shipment);
        }
        finally
        {
            await Scalar("INSERT fin.ApiShippingCharge(ShipmentID,CompanyID,AssignmentID,HolderType,CourierID,FeeDue,HolderShare) SELECT s.ShipmentID,s.CompanyID,a.AssignmentID,a.AssigneeType,a.CourierID,0,7 FROM ops.Shipment s JOIN ops.Assignment a ON a.ShipmentID=s.ShipmentID AND a.StatusCode='CONFIRMED' WHERE s.ShipmentID=@id", ("@id", f.Shipment));
        }
        await AssertFinanciallyConsistent(token);
    }

    [AuthIntegrationFact]
    public async Task LifecycleFix_Service_Accrual_And_Delivery_Roll_Back_Together_On_Audit_Failure()
    {
        var f = await CashFixture(delivered: false);
        var token = (await Login(await NewUser(f.Company, DeliveryCodes))).AccessToken;
        using var dispatch = await Dispatch(f.Shipment, token, f.Tag); Assert.Equal(HttpStatusCode.OK, dispatch.StatusCode);
        var trigger = "IT_FailAccrual_" + Guid.NewGuid().ToString("N");
        try
        {
            await Scalar($"CREATE TRIGGER admin.[{trigger}] ON admin.AuditLog AFTER INSERT AS BEGIN IF EXISTS(SELECT 1 FROM inserted WHERE CompanyID={f.Company} AND ActionCode='DELIVERY_ATTEMPT') THROW 51000,'Injected service audit failure',1; END");
            using var failed = await Attempt(f.Shipment, token, dispatch.Headers.ETag!.ToString()); Assert.Equal(HttpStatusCode.InternalServerError, failed.StatusCode);
            Assert.Equal("OUT_FOR_DELIVERY", await Scalar("SELECT CurrentStatusCode FROM ops.Shipment WHERE ShipmentID=@id", ("@id", f.Shipment)));
            Assert.Equal(0L, Convert.ToInt64(await Scalar("SELECT COUNT_BIG(*) FROM fin.ApiShippingCharge WHERE ShipmentID=@id", ("@id", f.Shipment))));
            Assert.Equal(0L, Convert.ToInt64(await Scalar("SELECT COUNT_BIG(*) FROM fin.LedgerEntry WHERE ShipmentID=@id", ("@id", f.Shipment))));
        }
        finally { await Scalar($"DROP TRIGGER IF EXISTS admin.[{trigger}]"); }
        using var success = await Attempt(f.Shipment, token, dispatch.Headers.ETag!.ToString()); Assert.Equal(HttpStatusCode.Created, success.StatusCode);
        Assert.Equal(1L, Convert.ToInt64(await Scalar("SELECT COUNT_BIG(*) FROM fin.LedgerEntry WHERE ShipmentID=@id AND SourceEventCode='SHIPPING_SERVICE_EARNED'", ("@id", f.Shipment))));
    }

    [AuthIntegrationFact]
    public async Task LifecycleFix_Missing_From_Merchant_Contact_Changes_Use_The_Reference_Status()
    {
        var f = await ReceivingFixture(); var token = await RecoveryToken(f.Company);
        await Scalar("UPDATE ops.Shipment SET CurrentStatusCode='MISSING_FROM_MERCHANT' WHERE ShipmentID=@id", ("@id", f.Shipment.Id));
        using var read = await Send(HttpMethod.Get, $"/api/v1/shipments/{f.Shipment.Id}", token: token);
        using var corrected = await Send(HttpMethod.Patch, $"/api/v1/shipments/{f.Shipment.Id}/contact", new ShipmentContactRequest("Correct name", "01000000001", "Correct address", "Merchant correction before receipt"), token, read.Headers.ETag!.ToString());
        Assert.Equal(HttpStatusCode.OK, corrected.StatusCode);
        using var cancelled = await CancelShipment(f.Shipment.Id, token, corrected.Headers.ETag!.ToString()); Assert.Equal(HttpStatusCode.OK, cancelled.StatusCode);
        Assert.Equal(0L, Convert.ToInt64(await Scalar("SELECT COUNT_BIG(*) FROM fin.LedgerEntry WHERE ShipmentID=@id", ("@id", f.Shipment.Id))));
    }

    [AuthIntegrationFact]
    public async Task LifecycleFix_Positive_Fee_Accrual_Does_Not_Bypass_Cash_Receipt_Eligibility()
    {
        var f = await CashFixture(); var token = await RecoveryToken(f.Company);
        var account = Convert.ToInt64(await Scalar("SELECT FinancialAccountID FROM fin.FinancialAccount WHERE CompanyID=@id AND AccountTypeCode='COURIER_PAYABLE'", ("@id", f.Company)));
        Assert.Equal(7m, (await FinanceRead("accounts", account, token)).GetProperty("balance").GetDecimal());
        var finance = new FinanceFixtureData(f.Company, account, account, token, f.Shipment);
        using var notCollected = await SettlementCreate(finance); Assert.Equal(HttpStatusCode.Conflict, notCollected.StatusCode);
        using var fee = await CollectFee(f.Shipment, token, f.Tag); Assert.Equal(HttpStatusCode.Created, fee.StatusCode);
        using var notHanded = await SettlementCreate(finance); Assert.Equal(HttpStatusCode.Conflict, notHanded.StatusCode);
        Assert.Equal(1L, Convert.ToInt64(await Scalar("SELECT COUNT_BIG(*) FROM fin.LedgerEntry WHERE ShipmentID=@id AND SourceEventCode='SHIPPING_SERVICE_EARNED'", ("@id", f.Shipment))));
    }

    [AuthIntegrationFact]
    public async Task LifecycleFix_Free_Shipping_Refusal_Does_Not_Duplicate_Entitlement()
    {
        var f = await FreeShippingFixture(delivered: false);
        var token = await RecoveryToken(f.Company);
        // Return permissions are granted separately from the recovery fixture.
        var warehouse = Convert.ToInt64(await Scalar("SELECT ReceivingWarehouseID FROM ops.Shipment WHERE ShipmentID=@id", ("@id", f.Shipment)));
        var returns = await FeeToken(f.Company);
        await CompleteReturn(f.Shipment, warehouse, returns, f.Tag);
        Assert.Equal(1L, Convert.ToInt64(await Scalar("SELECT COUNT_BIG(*) FROM fin.LedgerEntry WHERE ShipmentID=@id AND SourceEventCode='SHIPPING_SERVICE_EARNED'", ("@id", f.Shipment))));
        var account = Convert.ToInt64(await Scalar("SELECT FinancialAccountID FROM fin.FinancialAccount WHERE CompanyID=@id AND AccountTypeCode='COURIER_PAYABLE'", ("@id", f.Company)));
        var finance = new FinanceFixtureData(f.Company, account, account, token, f.Shipment);
        Assert.Equal(7m, (await ApprovedSettlement(finance)).Net);
        await AssertFinanciallyConsistent(token);
    }
}
