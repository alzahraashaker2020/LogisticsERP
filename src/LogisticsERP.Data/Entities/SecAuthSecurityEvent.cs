namespace LogisticsERP.Data.Entities;
public sealed class SecAuthSecurityEvent {
 public long EventID {get;set;}
 public long? UserID {get;set;}
 public long? CompanyID {get;set;}
 public string EventCode {get;set;} = null!;
 public DateTime OccurredAt {get;set;}
 public string? CorrelationId {get;set;}
 public string? Details {get;set;}
}

