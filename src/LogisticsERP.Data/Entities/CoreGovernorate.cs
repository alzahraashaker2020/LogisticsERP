namespace LogisticsERP.Data.Entities;
public sealed class CoreGovernorate {
 public int GovernorateID {get;set;}
 public string Code {get;set;} = null!;
 public string NameEn {get;set;} = null!;
 public string? NameAr {get;set;}
 public bool IsActive {get;set;}
}

