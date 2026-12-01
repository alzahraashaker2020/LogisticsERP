namespace LogisticsERP.Data.Entities;
public sealed class CoreArea {
 public int AreaID {get;set;}
 public int GovernorateID {get;set;}
 public string Code {get;set;} = null!;
 public string NameEn {get;set;} = null!;
 public string? NameAr {get;set;}
 public bool IsActive {get;set;}
}

