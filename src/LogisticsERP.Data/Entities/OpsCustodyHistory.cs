namespace LogisticsERP.Data.Entities;
public sealed class OpsCustodyHistory {
 public long CustodyHistoryID {get;set;}
 public long ShipmentID {get;set;}
 public long? AssignmentID {get;set;}
 public string HolderType {get;set;} = null!;
 public long? WarehouseID {get;set;}
 public long? CourierID {get;set;}
 public long? AgentID {get;set;}
 public DateTime FromAt {get;set;}
 public DateTime? ToAt {get;set;}
 public long? ConfirmedByUserID {get;set;}
}

