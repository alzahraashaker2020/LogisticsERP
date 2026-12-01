namespace LogisticsERP.Data.Entities;
public sealed class AdminAuditLog {
 public long AuditLogID {get;set;}
 public long CompanyID {get;set;}
 public long? UserID {get;set;}
 public string EntityType {get;set;} = null!;
 public string EntityID {get;set;} = null!;
 public string ActionCode {get;set;} = null!;
 public string? OldValueJson {get;set;}
 public string? NewValueJson {get;set;}
 public long? BranchID {get;set;}
 public string? IPAddress {get;set;}
 public DateTime CreatedAt {get;set;}
}

