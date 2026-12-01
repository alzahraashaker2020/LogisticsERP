namespace LogisticsERP.Data.Entities;
public sealed class FinApiShippingCharge {
 public long ShipmentID {get;set;}
 public long CompanyID {get;set;}
 public long AssignmentID {get;set;}
 public string HolderType {get;set;} = null!;
 public long? CourierID {get;set;}
 public long? AgentID {get;set;}
 public decimal FeeDue {get;set;}
 public decimal HolderShare {get;set;}
 public decimal? CompanyShare {get;set;}
 public decimal CustomerCollected {get;set;}
 public decimal MerchantCharged {get;set;}
 public DateTime? FinalizedAt {get;set;}
}

