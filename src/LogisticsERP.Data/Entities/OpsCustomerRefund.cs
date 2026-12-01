namespace LogisticsERP.Data.Entities;
public sealed class OpsCustomerRefund {
 public long CustomerRefundID {get;set;}
 public long CompanyID {get;set;}
 public long PostDeliveryReturnID {get;set;}
 public long ShipmentID {get;set;}
 public long FinancialAccountID {get;set;}
 public decimal Amount {get;set;}
 public string Method {get;set;} = null!;
 public string Reference {get;set;} = null!;
 public Guid RequestID {get;set;}
 public byte[] PayloadHash {get;set;} = null!;
 public long RefundedByUserID {get;set;}
 public DateTime RefundedAt {get;set;}
}

