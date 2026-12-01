namespace LogisticsERP.Data.Entities;
public sealed class AuditFinancialChangeLog {
 public long AuditID {get;set;}
 public DateTime EventUTC {get;set;}
 public string TableName {get;set;} = null!;
 public string Operation {get;set;} = null!;
 public long? EntityID {get;set;}
 public long? ActorUserID {get;set;}
 public string SqlLogin {get;set;} = null!;
 public int SessionID {get;set;}
 public string? OldState {get;set;}
 public string? NewState {get;set;}
}

