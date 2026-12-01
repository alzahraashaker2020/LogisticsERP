namespace LogisticsERP.Data.Entities;
public sealed class OpsApiCashRequest {
 public long CompanyID {get;set;}
 public Guid RequestID {get;set;}
 public string OperationCode {get;set;} = null!;
 public byte[] RequestHash {get;set;} = null!;
 public long? CollectionID {get;set;}
 public long? CashHandoverID {get;set;}
 public DateTime CreatedAt {get;set;}
}

