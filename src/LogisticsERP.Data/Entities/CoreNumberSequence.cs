namespace LogisticsERP.Data.Entities;
public sealed class CoreNumberSequence {
 public long NumberSequenceID {get;set;}
 public long CompanyID {get;set;}
 public string DocumentTypeCode {get;set;} = null!;
 public string? Prefix {get;set;}
 public long NextNumber {get;set;}
 public byte NumberLength {get;set;}
 public string ResetPolicyCode {get;set;} = null!;
 public string? LastResetPeriod {get;set;}
 public byte[] RowVersion {get;set;} = null!;
}

