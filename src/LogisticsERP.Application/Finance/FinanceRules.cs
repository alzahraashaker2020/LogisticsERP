namespace LogisticsERP.Application.Finance;
public static class FinanceRules {
 static bool Money(decimal amount)=>amount>0&&amount<=9999999999999999.99m&&decimal.Round(amount,2)==amount;
 public static string? ValidateSettlement(SettlementRequest r)=>r.AccountId<=0||r.RequestId==Guid.Empty||r.PeriodFrom>r.PeriodTo||r.PeriodTo.Year>=9999?"Invalid settlement fields":r.ShipmentIds is not null&&(r.ShipmentIds.Count is <1 or >100||r.ShipmentIds.Any(id=>id<=0)||r.ShipmentIds.Distinct().Count()!=r.ShipmentIds.Count)?"Invalid shipment selection":null;
 public static string? ValidatePayment(PaymentRequest r)=>r.AccountId<=0||r.RequestId==Guid.Empty||!Money(r.Amount)||r.Method is not("CASH" or "BANK_TRANSFER")||string.IsNullOrWhiteSpace(r.Reference)||r.Reference.Trim().Length>100||r.Lines is null||r.Lines.Count is <1 or >100||r.Lines.Any(l=>l is null||l.SettlementId<=0||!Money(l.Amount))||r.Lines.Select(l=>l.SettlementId).Distinct().Count()!=r.Lines.Count||r.Lines.Sum(l=>l.Amount)!=r.Amount?"Invalid payment fields or allocations":null;
}

