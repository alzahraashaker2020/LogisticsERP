namespace LogisticsERP.Data.Entities;
public sealed class OpsManifest {
 public long ManifestID {get;set;}
 public long CompanyID {get;set;}
 public long BranchID {get;set;}
 public string ManifestNo {get;set;} = null!;
 public string AssigneeType {get;set;} = null!;
 public long? CourierID {get;set;}
 public long? AgentID {get;set;}
 public string StatusCode {get;set;} = null!;
 public long CreatedByUserID {get;set;}
 public DateTime CreatedAt {get;set;}
}

