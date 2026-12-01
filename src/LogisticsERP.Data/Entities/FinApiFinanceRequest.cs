namespace LogisticsERP.Data.Entities;
public sealed class FinApiFinanceRequest {
 public long CompanyID {get;set;}
 public string Operation {get;set;} = null!;
 public Guid RequestID {get;set;}
 public byte[] PayloadHash {get;set;} = null!;
 public long EntityID {get;set;}
}

