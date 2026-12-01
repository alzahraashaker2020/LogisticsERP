namespace LogisticsERP.Data.Entities;
public sealed class FinPaymentStatusHistory {
 public long PaymentStatusHistoryID {get;set;}
 public long PaymentID {get;set;}
 public string? FromStatus {get;set;}
 public string ToStatus {get;set;} = null!;
 public long ActorUserID {get;set;}
 public string? EvidenceReference {get;set;}
 public DateTime OccurredAt {get;set;}
}

