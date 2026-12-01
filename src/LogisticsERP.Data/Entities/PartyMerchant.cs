namespace LogisticsERP.Data.Entities;
public sealed class PartyMerchant {
 public long MerchantID {get;set;}
 public long CompanyID {get;set;}
 public string MerchantCode {get;set;} = null!;
 public string Name {get;set;} = null!;
 public string? Mobile {get;set;}
 public string? Email {get;set;}
 public string? Address {get;set;}
 public string StatusCode {get;set;} = null!;
 public bool IsActive {get;set;}
 public DateTime CreatedAt {get;set;}
}

