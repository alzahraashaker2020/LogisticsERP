namespace LogisticsERP.Data.Entities;
public sealed class AdminSystemPolicy {
 public long SystemPolicyID {get;set;}
 public long CompanyID {get;set;}
 public string PolicyCode {get;set;} = null!;
 public string ValueTypeCode {get;set;} = null!;
 public string PolicyValue {get;set;} = null!;
 public int VersionNo {get;set;}
 public DateTime EffectiveFrom {get;set;}
 public DateTime? EffectiveTo {get;set;}
 public bool IsActive {get;set;}
 public long? CreatedByUserID {get;set;}
 public DateTime CreatedAt {get;set;}
}

