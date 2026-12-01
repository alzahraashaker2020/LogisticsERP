namespace LogisticsERP.Data.Entities;
public sealed class OpsSortingBatch {
 public long SortingBatchID {get;set;}
 public long CompanyID {get;set;}
 public long BranchID {get;set;}
 public long WarehouseID {get;set;}
 public string BatchNo {get;set;} = null!;
 public long CreatedByUserID {get;set;}
 public DateTime CreatedAt {get;set;}
}

