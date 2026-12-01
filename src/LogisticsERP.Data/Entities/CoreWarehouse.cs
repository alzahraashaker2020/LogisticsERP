namespace LogisticsERP.Data.Entities;
public sealed class CoreWarehouse {
 public long WarehouseID {get;set;}
 public long BranchID {get;set;}
 public string WarehouseCode {get;set;} = null!;
 public string Name {get;set;} = null!;
 public bool IsDefault {get;set;}
 public bool IsActive {get;set;}
 public DateTime CreatedAt {get;set;}
}

