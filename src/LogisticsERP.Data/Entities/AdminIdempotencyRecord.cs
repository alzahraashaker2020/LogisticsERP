namespace LogisticsERP.Data.Entities;
public sealed class AdminIdempotencyRecord {
 public long IdempotencyRecordID {get;set;}
 public long CompanyID {get;set;}
 public string OperationCode {get;set;} = null!;
 public string ActorScope {get;set;} = null!;
 public string IdempotencyKey {get;set;} = null!;
 public byte[] RequestHash {get;set;} = null!;
 public int? ResponseStatusCode {get;set;}
 public string? ResponseJson {get;set;}
 public string ProcessingStatus {get;set;} = null!;
 public DateTime CreatedAt {get;set;}
 public DateTime? CompletedAt {get;set;}
}

