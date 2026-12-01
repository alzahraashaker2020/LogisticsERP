namespace LogisticsERP.Data.Entities;
public sealed class AdminImportRow {
 public long ImportRowID {get;set;}
 public long ImportBatchID {get;set;}
 public int RowNo {get;set;}
 public string SourcePayloadJson {get;set;} = null!;
 public string ValidationStatus {get;set;} = null!;
 public long? ShipmentID {get;set;}
 public string? RowErrorJson {get;set;}
 public DateTime? ConfirmedAt {get;set;}
 public byte[] RowVersion {get;set;} = null!;
}

