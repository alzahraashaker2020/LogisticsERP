namespace LogisticsERP.Data.Entities;
public sealed class FinApiCustomerRefundRecovery {
 public long CustomerRefundID {get;set;}
 public long FinancialAccountID {get;set;}
 public decimal Amount {get;set;}
 public decimal CoveredAmount {get;set;}
 public decimal ReservedAmount {get;set;}
 public decimal RecoveredAmount {get;set;}
}

