namespace LogisticsERP.Data.Entities;
public sealed class PartyMerchantBranch {
 public long MerchantBranchID {get;set;}
 public long MerchantID {get;set;}
 public long BranchID {get;set;}
 public bool IsDefault {get;set;}
 public bool IsActive {get;set;}
}

