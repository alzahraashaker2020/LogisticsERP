namespace LogisticsERP.Data.Entities;
public sealed class OpsApiAssignmentPricing {
 public long AssignmentID {get;set;}
 public string PriceType {get;set;} = null!;
 public long PriceID {get;set;}
 public decimal Fee {get;set;}
 public string? CancelReason {get;set;}
 public long? CancelledBy {get;set;}
 public DateTime? CancelledAt {get;set;}
}

