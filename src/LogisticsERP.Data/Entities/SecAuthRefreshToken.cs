namespace LogisticsERP.Data.Entities;
public sealed class SecAuthRefreshToken {
 public long TokenID {get;set;}
 public long UserID {get;set;}
 public byte[] TokenHash {get;set;} = null!;
 public Guid FamilyID {get;set;}
 public DateTime ExpiresAt {get;set;}
 public DateTime? RevokedAt {get;set;}
 public DateTime CreatedAt {get;set;}
 public long? ReplacedByTokenID {get;set;}
}

