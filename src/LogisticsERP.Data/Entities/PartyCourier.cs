namespace LogisticsERP.Data.Entities;
public sealed class PartyCourier {
 public long CourierID {get;set;}
 public long CompanyID {get;set;}
 public long BranchID {get;set;}
 public string CourierCode {get;set;} = null!;
 public string Name {get;set;} = null!;
 public string? Mobile {get;set;}
 public string? NationalID {get;set;}
 public string StatusCode {get;set;} = null!;
 public bool IsActive {get;set;}
 public DateTime CreatedAt {get;set;}
}

