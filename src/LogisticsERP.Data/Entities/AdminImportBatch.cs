namespace LogisticsERP.Data.Entities;
public sealed class AdminImportBatch {
 public long ImportBatchID {get;set;}
 public long CompanyID {get;set;}
 public long? MerchantID {get;set;}
 public string TemplateTypeCode {get;set;} = null!;
 public string TemplateVersion {get;set;} = null!;
 public string FileName {get;set;} = null!;
 public string StatusCode {get;set;} = null!;
 public int TotalRows {get;set;}
 public int SuccessRows {get;set;}
 public int FailedRows {get;set;}
 public long CreatedByUserID {get;set;}
 public DateTime CreatedAt {get;set;}
}

