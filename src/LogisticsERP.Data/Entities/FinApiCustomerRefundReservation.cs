namespace LogisticsERP.Data.Entities;
public sealed class FinApiCustomerRefundReservation {
 public long CustomerRefundID {get;set;}
 public long SettlementID {get;set;}
 public decimal Amount {get;set;}
 public string Status {get;set;} = null!;
}

