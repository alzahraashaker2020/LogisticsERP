namespace LogisticsERP.Data.Entities;
public sealed class OpsApiReturnContext {
 public long ReturnRequestID {get;set;}
 public string SourceStatusCode {get;set;} = null!;
 public long AssignmentID {get;set;}
}

