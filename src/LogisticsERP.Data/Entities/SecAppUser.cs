namespace LogisticsERP.Data.Entities;
public sealed class SecAppUser {
 public long UserID {get;set;}
 public long CompanyID {get;set;}
 public string Username {get;set;} = null!;
 public string? Email {get;set;}
 public byte[]? PasswordHash {get;set;}
 public string StatusCode {get;set;} = null!;
 public bool IsActive {get;set;}
 public DateTime? LastLoginAt {get;set;}
 public DateTime CreatedAt {get;set;}
}

