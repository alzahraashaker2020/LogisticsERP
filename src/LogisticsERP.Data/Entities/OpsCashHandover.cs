namespace LogisticsERP.Data.Entities;
public sealed class OpsCashHandover {
 public long CashHandoverID {get;set;}
 public long CompanyID {get;set;}
 public long BranchID {get;set;}
 public string HandoverNo {get;set;} = null!;
 public string HolderType {get;set;} = null!;
 public long? CourierID {get;set;}
 public long? AgentID {get;set;}
 public decimal ExpectedAmount {get;set;}
 public decimal HandedOverAmount {get;set;}
 public decimal? DifferenceAmount {get;set;}
 public string StatusCode {get;set;} = null!;
 public long? ReceivedByUserID {get;set;}
 public DateTime? HandoverAt {get;set;}
 public DateTime CreatedAt {get;set;}
 public byte[] RowVersion {get;set;} = null!;
 public decimal? SubmittedAmount {get;set;}
 public decimal? ConfirmedAmount {get;set;}
 public DateTime? ConfirmedAt {get;set;}
 public long? ConfirmationByUserID {get;set;}
}

