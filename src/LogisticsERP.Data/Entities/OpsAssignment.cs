namespace LogisticsERP.Data.Entities;
public sealed class OpsAssignment {
 public long AssignmentID {get;set;}
 public long ShipmentID {get;set;}
 public string AssigneeType {get;set;} = null!;
 public long? CourierID {get;set;}
 public long? AgentID {get;set;}
 public long AssignedByUserID {get;set;}
 public DateTime AssignedAt {get;set;}
 public DateTime? ReceiptConfirmedAt {get;set;}
 public string StatusCode {get;set;} = null!;
 public string? ReassignmentReasonCode {get;set;}
}

