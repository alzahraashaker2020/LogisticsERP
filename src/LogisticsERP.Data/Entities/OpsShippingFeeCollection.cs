namespace LogisticsERP.Data.Entities;
public sealed class OpsShippingFeeCollection {
 public long ShippingFeeCollectionID {get;set;}
 public long CompanyID {get;set;}
 public long ShipmentID {get;set;}
 public long AssignmentID {get;set;}
 public string HolderType {get;set;} = null!;
 public long? CourierID {get;set;}
 public long? AgentID {get;set;}
 public decimal Amount {get;set;}
 public Guid RequestID {get;set;}
 public string? ReferenceNo {get;set;}
 public long CreatedByUserID {get;set;}
 public DateTime CollectionAt {get;set;}
}

