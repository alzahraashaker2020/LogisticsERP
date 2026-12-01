namespace LogisticsERP.Data.Entities;
public sealed class OpsCollectionTransaction {
 public long CollectionID {get;set;}
 public long ShipmentID {get;set;}
 public long? DeliveryAttemptID {get;set;}
 public decimal Amount {get;set;}
 public string CollectedByType {get;set;} = null!;
 public long? CourierID {get;set;}
 public long? AgentID {get;set;}
 public long? CollectedByUserID {get;set;}
 public string PaymentMethodCode {get;set;} = null!;
 public string? ReferenceNo {get;set;}
 public DateTime CollectionAt {get;set;}
 public string StatusCode {get;set;} = null!;
 public long? ReversalOfCollectionID {get;set;}
 public long CreatedByUserID {get;set;}
 public DateTime CreatedAt {get;set;}
}

