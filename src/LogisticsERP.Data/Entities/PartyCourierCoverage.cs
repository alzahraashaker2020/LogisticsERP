namespace LogisticsERP.Data.Entities;
public sealed class PartyCourierCoverage {
 public long CourierCoverageID {get;set;}
 public long CourierID {get;set;}
 public int GovernorateID {get;set;}
 public int? AreaID {get;set;}
 public bool IsActive {get;set;}
}

