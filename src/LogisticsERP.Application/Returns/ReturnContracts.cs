using System.Text.Json.Serialization;
namespace LogisticsERP.Application.Returns;
public sealed record ReturnRequest([property: JsonRequired] string ReasonCode,[property: JsonRequired] string Notes);
public sealed record ReturnActionRequest(string? Notes=null,long? WarehouseId=null);
public sealed record ReturnInfo(long Id,long ShipmentId,string ReasonCode,string? Notes,string Status,long RequestedByUserId,DateTimeOffset RequestedAt,long? ReviewedByUserId,DateTimeOffset? ReviewedAt);
public sealed record ReturnResult(int Status,object? Value=null,string? Error=null,string? Tag=null);
public interface IReturnRepository {
 Task<ReturnResult> HistoryReturnAsync(long company,long shipment,CancellationToken ct);
 Task<ReturnResult> MutateReturnAsync(long company,long actor,long shipment,long? id,string action,ReturnRequest? request,ReturnActionRequest? detail,string? tag,CancellationToken ct);
}

