namespace LogisticsERP.Data.Entities;
public sealed class OpsCollectionReversalControl {
 public long CollectionID {get;set;}
 public decimal ReservedReversalAmount {get;set;}
 public decimal PostedReversalAmount {get;set;}
 public byte[] RowVersion {get;set;} = null!;
}

