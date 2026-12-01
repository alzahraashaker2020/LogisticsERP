using System.Text.Json.Serialization;
using LogisticsERP.Application.Core;
namespace LogisticsERP.Application.Shipments;
public sealed record ShipmentRequest([property: JsonRequired] long MerchantId,[property: JsonRequired] long BranchId,[property: JsonRequired] int GovernorateId,[property: JsonRequired] int AreaId,[property: JsonRequired] string CustomerName,[property: JsonRequired] string CustomerMobile,[property: JsonRequired] string CustomerAddress,[property: JsonRequired] decimal OrderAmount,[property: JsonRequired] int ItemCount,string? MerchantOrderNo=null,string? ShipmentDescription=null);
public sealed record ShipmentInfo(long Id,long CompanyId,long MerchantId,long BranchId,int GovernorateId,int AreaId,string TrackingNo,string BarcodeValue,string? MerchantOrderNo,string CustomerName,string CustomerMobile,string CustomerAddress,decimal OrderAmount,int ItemCount,string? ShipmentDescription,string Status,string Location,bool IsLockedForMerchantEdit,DateTimeOffset CreatedAt,string RowVersion,long? ReceivingWarehouseId=null,DateTimeOffset? ReceivedAt=null);
public sealed record ShipmentCreated(ShipmentInfo Shipment,long MerchantPriceId,decimal ShippingFee);
public sealed record ShipmentHistory(long Id,string? FromStatus,string ToStatus,long ChangedByUserId,DateTimeOffset ChangedAt,string? Notes);
public sealed record ShipmentReceiveRequest([property: JsonRequired] long WarehouseId,string? Notes=null);
public sealed record ShipmentCustody(long Id,string HolderType,long? WarehouseId,long? CourierId,long? AgentId,DateTimeOffset FromAt,DateTimeOffset? ToAt,long? ConfirmedByUserId);
public sealed record ShipmentResult(int Status,object? Value=null,string? Error=null,string? Tag=null);
public interface IShipmentRepository {
 Task<ShipmentResult> GetAllShipmentsAsync(long company,int page,int size,string? status,string? search,long? merchant,CancellationToken ct);
 Task<ShipmentResult> GetShipmentAsync(long company,long id,bool history,CancellationToken ct);
 Task<ShipmentResult> GetShipmentCustodyAsync(long company,long id,CancellationToken ct);
 Task<ShipmentResult> ReceiveShipmentAsync(long company,long actor,long id,ShipmentReceiveRequest request,string? tag,CancellationToken ct);
 Task<ShipmentResult> CreateShipmentAsync(long company,long actor,ShipmentRequest request,CancellationToken ct);
}


