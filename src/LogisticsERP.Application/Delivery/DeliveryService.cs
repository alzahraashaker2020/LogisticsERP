using System.Text.Json.Serialization;
namespace LogisticsERP.Application.Delivery;
public interface IDeliveryService {
 Task<DeliveryResult> HistoryDeliveryAsync(long company,long shipment,CancellationToken ct);
 Task<DeliveryResult> MutateDeliveryAsync(long company,long actor,long shipment,DeliveryAttemptRequest? request,string? tag,CancellationToken ct);
}
public sealed class DeliveryService(IDeliveryRepository repository):IDeliveryService {
 public Task<DeliveryResult> HistoryDeliveryAsync(long company,long shipment,CancellationToken ct)=>repository.HistoryDeliveryAsync(company,shipment,ct);
 public Task<DeliveryResult> MutateDeliveryAsync(long company,long actor,long shipment,DeliveryAttemptRequest? request,string? tag,CancellationToken ct)=>repository.MutateDeliveryAsync(company,actor,shipment,request,tag,ct);
}


