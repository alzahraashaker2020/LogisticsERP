namespace LogisticsERP.Data.Entities;
public sealed class RefShipmentStatus {
 public string StatusCode {get;set;} = null!;
 public string StatusName {get;set;} = null!;
 public int SortOrder {get;set;}
 public bool IsTerminal {get;set;}
 public bool IsActive {get;set;}
}

