namespace LogisticsERP.Data.Entities;
public sealed class OpsDeliveryAttempt {
 public long DeliveryAttemptID {get;set;}
 public long ShipmentID {get;set;}
 public long? AssignmentID {get;set;}
 public int AttemptNo {get;set;}
 public string ResultCode {get;set;} = null!;
 public string? FailureReasonCode {get;set;}
 public DateTime AttemptAt {get;set;}
 public string? ReceiverName {get;set;}
 public string? Notes {get;set;}
}

