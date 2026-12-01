namespace LogisticsERP.Data.Entities;
public sealed class OpsPostDeliveryReturn {
 public long PostDeliveryReturnID {get;set;}
 public long ShipmentID {get;set;}
 public string ReasonCode {get;set;} = null!;
 public string? ReasonNotes {get;set;}
 public string StatusCode {get;set;} = null!;
 public long RequestedByUserID {get;set;}
 public long? ApprovedByUserID {get;set;}
 public DateTime RequestedAt {get;set;}
 public DateTime? ApprovedAt {get;set;}
 public DateTime? ClosedAt {get;set;}
 public byte[] RowVersion {get;set;} = null!;
}

