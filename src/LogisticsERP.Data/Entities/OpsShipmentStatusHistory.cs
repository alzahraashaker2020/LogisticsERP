namespace LogisticsERP.Data.Entities;
public sealed class OpsShipmentStatusHistory {
 public long ShipmentStatusHistoryID {get;set;}
 public long ShipmentID {get;set;}
 public string? FromStatusCode {get;set;}
 public string ToStatusCode {get;set;} = null!;
 public long ChangedByUserID {get;set;}
 public long? BranchID {get;set;}
 public string? Notes {get;set;}
 public DateTime ChangedAt {get;set;}
}

