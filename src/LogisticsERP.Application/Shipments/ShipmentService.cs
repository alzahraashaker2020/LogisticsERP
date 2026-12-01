using System.Text.Json.Serialization;
using LogisticsERP.Application.Core;
namespace LogisticsERP.Application.Shipments;
public interface IShipmentService {
 Task<ShipmentResult> GetAllShipmentsAsync(long company,int page,int size,string? status,string? search,long? merchant,CancellationToken ct);
 Task<ShipmentResult> GetShipmentAsync(long company,long id,bool history,CancellationToken ct);
 Task<ShipmentResult> GetShipmentCustodyAsync(long company,long id,CancellationToken ct);
 Task<ShipmentResult> ReceiveShipmentAsync(long company,long actor,long id,ShipmentReceiveRequest request,string? tag,CancellationToken ct);
 Task<ShipmentResult> CreateShipmentAsync(long company,long actor,ShipmentRequest request,CancellationToken ct);
}
public sealed class ShipmentService(IShipmentRepository repository):IShipmentService {
 public Task<ShipmentResult> GetAllShipmentsAsync(long company,int page,int size,string? status,string? search,long? merchant,CancellationToken ct)=>repository.GetAllShipmentsAsync(company,page,size,status,search,merchant,ct);
 public Task<ShipmentResult> GetShipmentAsync(long company,long id,bool history,CancellationToken ct)=>repository.GetShipmentAsync(company,id,history,ct);
 public Task<ShipmentResult> GetShipmentCustodyAsync(long company,long id,CancellationToken ct)=>repository.GetShipmentCustodyAsync(company,id,ct);
 public Task<ShipmentResult> ReceiveShipmentAsync(long company,long actor,long id,ShipmentReceiveRequest request,string? tag,CancellationToken ct){var error=ShipmentRules.ValidateReceiving(id,request);return error is null?repository.ReceiveShipmentAsync(company,actor,id,request,tag,ct):Task.FromResult(new ShipmentResult(400,Error:error));}
 public Task<ShipmentResult> CreateShipmentAsync(long company,long actor,ShipmentRequest request,CancellationToken ct){var error=ShipmentRules.ValidateCreation(request);return error is null?repository.CreateShipmentAsync(company,actor,request,ct):Task.FromResult(new ShipmentResult(400,Error:error));}
}



