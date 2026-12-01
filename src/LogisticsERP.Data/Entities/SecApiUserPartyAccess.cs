namespace LogisticsERP.Data.Entities;
public sealed class SecApiUserPartyAccess {
 public long UserID {get;set;}
 public long CompanyID {get;set;}
 public string PartyType {get;set;} = null!;
 public long? CourierID {get;set;}
 public long? MerchantID {get;set;}
 public long? AgentID {get;set;}
 public bool IsActive {get;set;}
 public long CreatedBy {get;set;}
 public DateTime CreatedAt {get;set;}
 public long ModifiedBy {get;set;}
 public DateTime ModifiedAt {get;set;}
 public byte[] RowVersion {get;set;} = null!;
}


