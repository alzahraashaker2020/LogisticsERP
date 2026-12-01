namespace LogisticsERP.Data.Entities;
public sealed class PriceAgentPrice {
 public long AgentPriceID {get;set;}
 public long AgentID {get;set;}
 public int GovernorateID {get;set;}
 public int AreaID {get;set;}
 public decimal AgentFee {get;set;}
 public DateTime EffectiveFrom {get;set;}
 public DateTime? EffectiveTo {get;set;}
 public int VersionNo {get;set;}
 public bool IsActive {get;set;}
 public byte[] RowVersion {get;set;} = null!;
}

