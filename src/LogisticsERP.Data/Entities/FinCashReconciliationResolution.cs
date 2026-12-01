namespace LogisticsERP.Data.Entities;
public sealed class FinCashReconciliationResolution {
 public long CashReconciliationResolutionID {get;set;}
 public long CashReconciliationID {get;set;}
 public string ResolutionType {get;set;} = null!;
 public decimal Amount {get;set;}
 public long? CashHandoverID {get;set;}
 public long? AdjustmentID {get;set;}
 public long? SettlementID {get;set;}
 public string StatusCode {get;set;} = null!;
 public long? ApprovedByUserID {get;set;}
 public DateTime? PostedAt {get;set;}
 public DateTime CreatedAt {get;set;}
}

