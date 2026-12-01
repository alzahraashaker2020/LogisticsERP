namespace LogisticsERP.Data.Entities;
public sealed class FinSettlementApprovalHistory {
 public long SettlementApprovalHistoryID {get;set;}
 public long SettlementID {get;set;}
 public string? FromStatus {get;set;}
 public string ToStatus {get;set;} = null!;
 public string ActionCode {get;set;} = null!;
 public long ActorUserID {get;set;}
 public string? Reason {get;set;}
 public DateTime OccurredAt {get;set;}
}

