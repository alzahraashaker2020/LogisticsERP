namespace LogisticsERP.Data.Entities;
public sealed class FinPayment {
 public long PaymentID {get;set;}
 public long FinancialAccountID {get;set;}
 public string PaymentNo {get;set;} = null!;
 public string PaymentMethodCode {get;set;} = null!;
 public decimal Amount {get;set;}
 public string? ReferenceNo {get;set;}
 public DateTime PaidAt {get;set;}
 public long CreatedByUserID {get;set;}
 public DateTime CreatedAt {get;set;}
 public string StatusCode {get;set;} = null!;
 public DateTime? ConfirmedAt {get;set;}
 public long? ConfirmedByUserID {get;set;}
 public long? ReversalOfPaymentID {get;set;}
 public byte[] RowVersion {get;set;} = null!;
}

