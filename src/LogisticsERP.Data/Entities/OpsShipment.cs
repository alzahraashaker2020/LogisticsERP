namespace LogisticsERP.Data.Entities;
public sealed class OpsShipment {
 public long ShipmentID {get;set;}
 public long CompanyID {get;set;}
 public long MerchantID {get;set;}
 public long BranchID {get;set;}
 public long? ReceivingWarehouseID {get;set;}
 public int GovernorateID {get;set;}
 public int AreaID {get;set;}
 public string TrackingNo {get;set;} = null!;
 public string BarcodeValue {get;set;} = null!;
 public string? MerchantOrderNo {get;set;}
 public string CustomerName {get;set;} = null!;
 public string CustomerMobile {get;set;} = null!;
 public string CustomerAddress {get;set;} = null!;
 public decimal OrderAmount {get;set;}
 public int ItemCount {get;set;}
 public string? ShipmentDescription {get;set;}
 public string CurrentStatusCode {get;set;} = null!;
 public string CurrentLocationType {get;set;} = null!;
 public bool IsLockedForMerchantEdit {get;set;}
 public DateTime CreatedAt {get;set;}
 public DateTime? ReceivedAt {get;set;}
 public byte[] RowVersion {get;set;} = null!;
}

