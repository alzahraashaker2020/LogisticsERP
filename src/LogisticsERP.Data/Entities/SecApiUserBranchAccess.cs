namespace LogisticsERP.Data.Entities;
public sealed class SecApiUserBranchAccess {
 public long UserID {get;set;}
 public long CompanyID {get;set;}
 public long BranchID {get;set;}
 public bool IsActive {get;set;}
 public long CreatedBy {get;set;}
 public DateTime CreatedAt {get;set;}
 public long ModifiedBy {get;set;}
 public DateTime ModifiedAt {get;set;}
 public byte[] RowVersion {get;set;} = null!;
}

