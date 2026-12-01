using System.Text.Json.Serialization;
namespace LogisticsERP.Application.ShippingFees;
public sealed record ShippingFeeRequest([property: JsonRequired] decimal Amount,[property: JsonRequired] Guid RequestId,string? ReferenceNo=null);
public sealed record ShippingFeeInfo(long Id,decimal Amount,DateTimeOffset CollectionAt,long CreatedByUserId,decimal AllocatedAmount,decimal AvailableAmount);
public sealed record ShippingCharge(decimal FeeDue,decimal? HolderShare,decimal CompanyShare,decimal CustomerCollected,decimal MerchantCharged,decimal OutstandingAmount,string? HolderType,DateTimeOffset? FinalizedAt,IReadOnlyList<ShippingFeeInfo> Collections);
public sealed record ShippingResult(int Status,object? Value=null,string? Error=null,string? Tag=null,bool Replayed=false);
public interface IShippingFeeRepository {
 Task<ShippingResult> GetShippingFeeAsync(long company,long shipment,CancellationToken ct);
 Task<ShippingResult> CollectShippingFeeAsync(long company,long actor,long shipment,ShippingFeeRequest request,string? tag,CancellationToken ct);
}

