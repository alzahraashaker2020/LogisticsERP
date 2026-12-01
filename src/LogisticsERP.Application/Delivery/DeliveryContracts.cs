using System.Text.Json.Serialization;
namespace LogisticsERP.Application.Delivery;
public sealed record DeliveryAttemptRequest([property: JsonRequired] string ResultCode,string? ReceiverName=null,string? Notes=null,DateTimeOffset? ScheduledAt=null);
public sealed record DeliveryAttemptInfo(long Id,long ShipmentId,long? AssignmentId,int AttemptNo,string ResultCode,string? FailureReasonCode,DateTimeOffset AttemptAt,string? ReceiverName,string? Notes,DateTimeOffset? ScheduledAt=null);
public sealed record DeliveryMutation(long? AttemptId,int? AttemptNo,string Status);
public sealed record DeliveryResult(int Status,object? Value=null,string? Error=null,string? Tag=null);
public interface IDeliveryRepository {
 Task<DeliveryResult> HistoryDeliveryAsync(long company,long shipment,CancellationToken ct);
 Task<DeliveryResult> MutateDeliveryAsync(long company,long actor,long shipment,DeliveryAttemptRequest? request,string? tag,CancellationToken ct);
}



