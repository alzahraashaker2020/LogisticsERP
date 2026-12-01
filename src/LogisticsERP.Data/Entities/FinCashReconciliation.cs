namespace LogisticsERP.Data.Entities;
public sealed class FinCashReconciliation {
 public long CashReconciliationID {get;set;}
 public long CompanyID {get;set;}
 public long BranchID {get;set;}
 public long? CashHandoverID {get;set;}
 public long? CourierID {get;set;}
 public long? AgentID {get;set;}
 public decimal ExpectedAmount {get;set;}
 public decimal ActualAmount {get;set;}
 public decimal? DifferenceAmount {get;set;}
 public string ReasonCode {get;set;} = null!;
 public string StatusCode {get;set;} = null!;
 public long CreatedByUserID {get;set;}
 public long? ApprovedByUserID {get;set;}
 public DateTime CreatedAt {get;set;}
 public DateTime? ApprovedAt {get;set;}
 public byte[] RowVersion {get;set;} = null!;
}

