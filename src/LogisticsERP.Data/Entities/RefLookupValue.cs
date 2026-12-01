namespace LogisticsERP.Data.Entities;
public sealed class RefLookupValue {
 public long LookupValueID {get;set;}
 public string LookupTypeCode {get;set;} = null!;
 public string ValueCode {get;set;} = null!;
 public string NameEn {get;set;} = null!;
 public string? NameAr {get;set;}
 public int SortOrder {get;set;}
 public bool IsActive {get;set;}
 public DateTime CreatedAt {get;set;}
}

