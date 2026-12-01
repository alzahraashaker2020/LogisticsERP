namespace LogisticsERP.Data.Entities;
public sealed class FinSettlementSourceReservation {
 public long SettlementSourceReservationID {get;set;}
 public long SettlementID {get;set;}
 public long? EligibilityAllocationID {get;set;}
 public long? ShippingFeeRecoveryID {get;set;}
 public decimal Amount {get;set;}
 public string ReservationStatus {get;set;} = null!;
 public DateTime CreatedAt {get;set;}
}

