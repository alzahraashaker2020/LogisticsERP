namespace LogisticsERP.Data.Entities;
public sealed class AdminImportError {
 public long ImportErrorID {get;set;}
 public long ImportBatchID {get;set;}
 public int RowNo {get;set;}
 public string? ColumnName {get;set;}
 public string ErrorCode {get;set;} = null!;
 public string ErrorMessage {get;set;} = null!;
}

