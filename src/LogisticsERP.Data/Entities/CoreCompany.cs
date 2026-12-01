namespace LogisticsERP.Data.Entities;
public sealed class CoreCompany {
 public byte[] SaaSVersion {get;set;}=[];
 public long CompanyID {get;set;}
 public string CompanyCode {get;set;} = null!;
 public string Name {get;set;} = null!;
 public string DefaultCurrencyCode {get;set;} = null!;
 public string TimeZoneId {get;set;} = null!;
 public bool IsActive {get;set;}
 public DateTime CreatedAt {get;set;}
}

