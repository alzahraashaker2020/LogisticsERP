namespace LogisticsERP.Data.Entities;
public sealed class SecExternalUserLink {
 public long ExternalUserLinkID {get;set;}
 public long UserID {get;set;}
 public string PartyType {get;set;} = null!;
 public long? MerchantID {get;set;}
 public long? CourierID {get;set;}
 public long? AgentID {get;set;}
 public bool IsActive {get;set;}
}

