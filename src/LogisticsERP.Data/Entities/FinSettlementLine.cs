namespace LogisticsERP.Data.Entities;
public sealed class FinSettlementLine {
 public long SettlementLineID {get;set;}
 public long SettlementID {get;set;}
 public long? ShipmentID {get;set;}
 public long LedgerEntryID {get;set;}
 public string LineTypeCode {get;set;} = null!;
 public decimal Amount {get;set;}
}

