namespace LogisticsERP.Data.Entities;
public sealed class FinSettlement {
 public long SettlementID {get;set;}
 public long FinancialAccountID {get;set;}
 public string SettlementNo {get;set;} = null!;
 public DateOnly PeriodFrom {get;set;}
 public DateOnly PeriodTo {get;set;}
 public string StatusCode {get;set;} = null!;
 public decimal GrossAmount {get;set;}
 public decimal AdjustmentAmount {get;set;}
 public decimal NetAmount {get;set;}
 public long CreatedByUserID {get;set;}
 public DateTime CreatedAt {get;set;}
 public long? ApprovedByUserID {get;set;}
 public DateTime? ApprovedAt {get;set;}
 public byte[] RowVersion {get;set;} = null!;
}

