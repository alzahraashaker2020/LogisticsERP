namespace LogisticsERP.Data.Entities;
public sealed class SecPermission {
 public long PermissionID {get;set;}
 public string PermissionCode {get;set;} = null!;
 public string? Description {get;set;}
 public bool IsActive {get;set;}
}

