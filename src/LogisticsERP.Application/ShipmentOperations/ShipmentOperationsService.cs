using System.Text.Json.Serialization;
namespace LogisticsERP.Application.ShipmentOperations;
public interface IShipmentOperationsService {
 Task<ShipmentOperationResult> MutateShipmentOperationsAsync(long company,long actor,long shipment,ShipmentCancelRequest? cancel,ShipmentContactRequest? contact,string? tag,CancellationToken ct);
 Task<ShipmentOperationResult> ScheduleShipmentOperationsAsync(long company,int page,int pageSize,DateTimeOffset? dueBefore,CancellationToken ct);
}
public sealed class ShipmentOperationsService(IShipmentOperationsRepository repository):IShipmentOperationsService {
 public Task<ShipmentOperationResult> MutateShipmentOperationsAsync(long company,long actor,long shipment,ShipmentCancelRequest? cancel,ShipmentContactRequest? contact,string? tag,CancellationToken ct)=>repository.MutateShipmentOperationsAsync(company,actor,shipment,cancel,contact,tag,ct);
 public Task<ShipmentOperationResult> ScheduleShipmentOperationsAsync(long company,int page,int pageSize,DateTimeOffset? dueBefore,CancellationToken ct)=>repository.ScheduleShipmentOperationsAsync(company,page,pageSize,dueBefore,ct);
}


