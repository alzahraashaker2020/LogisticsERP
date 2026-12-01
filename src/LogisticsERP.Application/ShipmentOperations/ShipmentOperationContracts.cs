using System.Text.Json.Serialization;
namespace LogisticsERP.Application.ShipmentOperations;
public sealed record ShipmentCancelRequest([property:JsonRequired] string Reason);
public sealed record ShipmentContactRequest([property:JsonRequired] string CustomerName,[property:JsonRequired] string CustomerMobile,[property:JsonRequired] string CustomerAddress,[property:JsonRequired] string Reason);
public sealed record ShipmentOperationResult(int Status,object? Value=null,string? Error=null,string? Tag=null);
public interface IShipmentOperationsRepository {
 Task<ShipmentOperationResult> MutateShipmentOperationsAsync(long company,long actor,long shipment,ShipmentCancelRequest? cancel,ShipmentContactRequest? contact,string? tag,CancellationToken ct);
 Task<ShipmentOperationResult> ScheduleShipmentOperationsAsync(long company,int page,int pageSize,DateTimeOffset? dueBefore,CancellationToken ct);
}

