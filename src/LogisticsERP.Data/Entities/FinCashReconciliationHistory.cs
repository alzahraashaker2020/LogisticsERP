namespace LogisticsERP.Data.Entities;
public sealed class FinCashReconciliationHistory {
 public long CashReconciliationHistoryID {get;set;}
 public long CashReconciliationID {get;set;}
 public string? FromStatus {get;set;}
 public string ToStatus {get;set;} = null!;
 public string ActionCode {get;set;} = null!;
 public long ActorUserID {get;set;}
 public string? Notes {get;set;}
 public DateTime OccurredAt {get;set;}
}

