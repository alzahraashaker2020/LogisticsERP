namespace LogisticsERP.Data.Entities;
public sealed class CoreBranch {
 public long BranchID {get;set;}
 public long CompanyID {get;set;}
 public string BranchCode {get;set;} = null!;
 public string Name {get;set;} = null!;
 public string? Address {get;set;}
 public bool IsActive {get;set;}
 public DateTime CreatedAt {get;set;}
}

