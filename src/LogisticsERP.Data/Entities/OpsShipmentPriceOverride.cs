namespace LogisticsERP.Data.Entities;
public sealed class OpsShipmentPriceOverride {
 public long ShipmentPriceOverrideID {get;set;}
 public long ShipmentID {get;set;}
 public decimal OldFee {get;set;}
 public decimal NewFee {get;set;}
 public string ReasonCode {get;set;} = null!;
 public string ReasonNotes {get;set;} = null!;
 public string ApprovalStatus {get;set;} = null!;
 public long RequestedByUserID {get;set;}
 public long? ApprovedByUserID {get;set;}
 public DateTime RequestedAt {get;set;}
 public DateTime? ApprovedAt {get;set;}
 public byte[] RowVersion {get;set;} = null!;
}

