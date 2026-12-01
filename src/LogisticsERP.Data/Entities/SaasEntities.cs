namespace LogisticsERP.Data.Entities;
public sealed class CoreCompanyBranding {
 public long CompanyID{get;set;} public string DisplayName{get;set;}="";public string? Address{get;set;}public string? Phone{get;set;}public string? Email{get;set;}public string? Website{get;set;}public string? TaxNumber{get;set;}public string? LogoDataUrl{get;set;}public byte[] RowVersion{get;set;}=[];
}
public sealed class SecPlatformAdmin {
 public long PlatformAdminID{get;set;}public string Username{get;set;}="";public string PasswordHash{get;set;}="";public Guid SecurityStamp{get;set;}public bool IsActive{get;set;}public int FailedCount{get;set;}public DateTime? LockedUntil{get;set;}
}
public sealed class SecPlatformAudit {
 public string? Details{get;set;}
 public long EventID{get;set;}public long PlatformAdminID{get;set;}public long? CompanyID{get;set;}public string EventCode{get;set;}="";public DateTime OccurredAt{get;set;}
}
