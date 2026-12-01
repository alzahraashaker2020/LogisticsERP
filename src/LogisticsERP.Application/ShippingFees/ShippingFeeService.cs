using System.Text.Json.Serialization;
namespace LogisticsERP.Application.ShippingFees;
public interface IShippingFeeService {
 Task<ShippingResult> GetShippingFeeAsync(long company,long shipment,CancellationToken ct);
 Task<ShippingResult> CollectShippingFeeAsync(long company,long actor,long shipment,ShippingFeeRequest request,string? tag,CancellationToken ct);
}
public sealed class ShippingFeeService(IShippingFeeRepository repository):IShippingFeeService {
 public Task<ShippingResult> GetShippingFeeAsync(long company,long shipment,CancellationToken ct)=>repository.GetShippingFeeAsync(company,shipment,ct);
 public Task<ShippingResult> CollectShippingFeeAsync(long company,long actor,long shipment,ShippingFeeRequest request,string? tag,CancellationToken ct)=>repository.CollectShippingFeeAsync(company,actor,shipment,request,tag,ct);
}


