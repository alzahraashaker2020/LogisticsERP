namespace LogisticsERP.Data.Entities;
public sealed class FinFinancialAccount {
 public long FinancialAccountID {get;set;}
 public long CompanyID {get;set;}
 public string PartyType {get;set;} = null!;
 public long? MerchantID {get;set;}
 public long? CourierID {get;set;}
 public long? AgentID {get;set;}
 public string AccountCode {get;set;} = null!;
 public string StatusCode {get;set;} = null!;
 public bool IsActive {get;set;}
 public string AccountTypeCode {get;set;} = null!;
}

