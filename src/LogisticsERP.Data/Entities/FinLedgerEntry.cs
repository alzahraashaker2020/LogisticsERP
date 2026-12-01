namespace LogisticsERP.Data.Entities;
public sealed class FinLedgerEntry {
 public long LedgerEntryID {get;set;}
 public long FinancialAccountID {get;set;}
 public long? ShipmentID {get;set;}
 public long? FinancialSnapshotID {get;set;}
 public string EntryTypeCode {get;set;} = null!;
 public decimal DebitAmount {get;set;}
 public decimal CreditAmount {get;set;}
 public string? ReferenceType {get;set;}
 public long? ReferenceID {get;set;}
 public DateTime PostedAt {get;set;}
 public long PostedByUserID {get;set;}
 public bool IsReversed {get;set;}
 public long? ReversalOfLedgerEntryID {get;set;}
 public string? SourceEventCode {get;set;}
 public long? SourceEventID {get;set;}
}

