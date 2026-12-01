namespace LogisticsERP.Data.Entities;
public sealed class FinAdjustment {
 public long AdjustmentID {get;set;}
 public long FinancialAccountID {get;set;}
 public long? ShipmentID {get;set;}
 public long? SettlementID {get;set;}
 public string AdjustmentTypeCode {get;set;} = null!;
 public decimal Amount {get;set;}
 public string Reason {get;set;} = null!;
 public string StatusCode {get;set;} = null!;
 public long CreatedByUserID {get;set;}
 public long? ApprovedByUserID {get;set;}
 public DateTime CreatedAt {get;set;}
 public DateTime? ApprovedAt {get;set;}
 public long? ReversalOfAdjustmentID {get;set;}
 public string? SourceEventCode {get;set;}
 public long? SourceEventID {get;set;}
 public DateTime? PostedAt {get;set;}
 public string? ReasonCode {get;set;}
}

