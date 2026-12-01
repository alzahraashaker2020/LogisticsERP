using System.Text.Json.Serialization;
namespace LogisticsERP.Application.Assignments;
public interface IAssignmentService {
 Task<AssignmentResult> HistoryAssignmentAsync(long company,long shipment,CancellationToken ct);
 Task<AssignmentResult> MutateAssignmentAsync(long company,long actor,long shipment,long? assignment,AssignmentRequest? request,string? tag,CancellationToken ct,string? cancelReason=null);
}
public sealed class AssignmentService(IAssignmentRepository repository):IAssignmentService {
 public Task<AssignmentResult> HistoryAssignmentAsync(long company,long shipment,CancellationToken ct)=>repository.HistoryAssignmentAsync(company,shipment,ct);
 public Task<AssignmentResult> MutateAssignmentAsync(long company,long actor,long shipment,long? assignment,AssignmentRequest? request,string? tag,CancellationToken ct,string? cancelReason=null)=>repository.MutateAssignmentAsync(company,actor,shipment,assignment,request,tag,ct,cancelReason);
}


