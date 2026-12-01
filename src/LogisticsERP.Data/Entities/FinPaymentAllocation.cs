namespace LogisticsERP.Data.Entities;
public sealed class FinPaymentAllocation {
 public long PaymentAllocationID {get;set;}
 public long PaymentID {get;set;}
 public long SettlementID {get;set;}
 public decimal Amount {get;set;}
 public long? ReversalOfPaymentAllocationID {get;set;}
 public DateTime AllocatedAt {get;set;}
}

