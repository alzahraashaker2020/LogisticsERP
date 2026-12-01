namespace LogisticsERP.Data.Entities;
public sealed class FinFinancialSnapshot {
 public long FinancialSnapshotID {get;set;}
 public long ShipmentID {get;set;}
 public long? MerchantPriceID {get;set;}
 public long? CourierPriceID {get;set;}
 public long? AgentPriceID {get;set;}
 public decimal OriginalShippingFee {get;set;}
 public decimal AppliedShippingFee {get;set;}
 public bool IsPriceOverridden {get;set;}
 public string? OverrideReason {get;set;}
 public decimal OrderAmount {get;set;}
 public decimal CollectedAmount {get;set;}
 public decimal? DifferenceAmount {get;set;}
 public decimal CourierCost {get;set;}
 public decimal AgentCost {get;set;}
 public string PolicyVersion {get;set;} = null!;
 public DateTime CreatedAt {get;set;}
 public long? ApprovedByUserID {get;set;}
 public DateTime? ApprovedAt {get;set;}
}

