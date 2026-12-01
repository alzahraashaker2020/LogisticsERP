namespace LogisticsERP.Data.Entities;
public sealed class PartyAgentCoverage {
 public long AgentCoverageID {get;set;}
 public long AgentID {get;set;}
 public int GovernorateID {get;set;}
 public int? AreaID {get;set;}
 public bool IsActive {get;set;}
}

