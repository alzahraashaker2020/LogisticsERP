namespace LogisticsERP.Data.Entities;
public sealed class PartyAgent {
 public long AgentID {get;set;}
 public long CompanyID {get;set;}
 public string AgentCode {get;set;} = null!;
 public string Name {get;set;} = null!;
 public string? Mobile {get;set;}
 public string? Email {get;set;}
 public string? CommercialRegistrationNo {get;set;}
 public string? TaxNo {get;set;}
 public string StatusCode {get;set;} = null!;
 public bool IsActive {get;set;}
 public DateTime CreatedAt {get;set;}
}

