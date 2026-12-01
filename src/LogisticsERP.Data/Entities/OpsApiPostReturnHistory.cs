namespace LogisticsERP.Data.Entities;
public sealed class OpsApiPostReturnHistory {
 public long ID {get;set;}
 public long PostDeliveryReturnID {get;set;}
 public string ActionCode {get;set;} = null!;
 public string? FromStatus {get;set;}
 public string ToStatus {get;set;} = null!;
 public long ActorID {get;set;}
 public string? Notes {get;set;}
 public DateTime OccurredAt {get;set;}
}

