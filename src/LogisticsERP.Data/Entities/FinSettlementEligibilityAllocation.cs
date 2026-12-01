namespace LogisticsERP.Data.Entities;
public sealed class FinSettlementEligibilityAllocation {
 public long EligibilityAllocationID {get;set;}
 public long CollectionID {get;set;}
 public long CashHandoverLineID {get;set;}
 public long FinancialAccountID {get;set;}
 public decimal EligibleAmount {get;set;}
 public decimal ReservedAmount {get;set;}
 public decimal SettledAmount {get;set;}
 public byte[] RowVersion {get;set;} = null!;
}

