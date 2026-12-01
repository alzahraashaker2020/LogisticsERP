namespace LogisticsERP.Data.Entities;
public sealed class OpsReturnRequest {
 public long ReturnRequestID {get;set;}
 public long ShipmentID {get;set;}
 public long RequestedByUserID {get;set;}
 public string ReasonCode {get;set;} = null!;
 public string? ReasonNotes {get;set;}
 public string StatusCode {get;set;} = null!;
 public DateTime RequestedAt {get;set;}
 public long? ReviewedByUserID {get;set;}
 public DateTime? ReviewedAt {get;set;}
}

