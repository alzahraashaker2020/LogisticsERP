namespace LogisticsERP.Data.Entities;
public sealed class SecRole {
 public long RoleID {get;set;}
 public long CompanyID {get;set;}
 public string RoleCode {get;set;} = null!;
 public string Name {get;set;} = null!;
 public bool IsActive {get;set;}
}

