namespace LogisticsERP.Data.Entities;
public sealed class FinShippingFeeRecovery {
 public long ShippingFeeRecoveryID {get;set;}
 public long ShipmentID {get;set;}
 public long FinancialSnapshotID {get;set;}
 public decimal FeeDue {get;set;}
 public decimal FeeReserved {get;set;}
 public decimal FeeRecovered {get;set;}
 public byte[] RowVersion {get;set;} = null!;
}

