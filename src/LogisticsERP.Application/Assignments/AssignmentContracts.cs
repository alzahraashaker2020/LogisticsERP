using System.Text.Json.Serialization;
namespace LogisticsERP.Application.Assignments;
public sealed record AssignmentCancelRequest([property: JsonRequired] string Reason);
public sealed record AssignmentRequest([property: JsonRequired] string AssigneeType,[property: JsonRequired] long AssigneeId);
public sealed record AssignmentInfo(long Id,long ShipmentId,string AssigneeType,long? CourierId,long? AgentId,long AssignedByUserId,DateTimeOffset AssignedAt,DateTimeOffset? ReceiptConfirmedAt,string Status,long? CapturedPriceId=null,decimal? CapturedFee=null,string? CancelReason=null,long? CancelledBy=null,DateTimeOffset? CancelledAt=null);
public sealed record AssignmentMutation(AssignmentInfo Assignment,long? PriceId,decimal? Fee);
public sealed record AssignmentResult(int Status,object? Value=null,string? Error=null,string? Tag=null);
public interface IAssignmentRepository {
 Task<AssignmentResult> HistoryAssignmentAsync(long company,long shipment,CancellationToken ct);
 Task<AssignmentResult> MutateAssignmentAsync(long company,long actor,long shipment,long? assignment,AssignmentRequest? request,string? tag,CancellationToken ct,string? cancelReason=null);
}


