namespace LogisticsERP.Data.Entities;
public sealed class OpsReturnPickupAssignment {
 public long ReturnPickupAssignmentID {get;set;}
 public long PostDeliveryReturnID {get;set;}
 public long? CourierID {get;set;}
 public long? AgentID {get;set;}
 public string StatusCode {get;set;} = null!;
 public long AssignedByUserID {get;set;}
 public DateTime AssignedAt {get;set;}
 public DateTime? ReceivedAt {get;set;}
}

