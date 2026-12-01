using System.Text.Json.Serialization;
namespace LogisticsERP.Application.PostDeliveryReturns;
public sealed record PostReturnRequest([property:JsonRequired] string ReasonCode,[property:JsonRequired] string Notes);
public sealed record PostReturnAction(string? Notes=null,string? HolderType=null,long? HolderId=null,long? WarehouseId=null);
public sealed record CustomerRefundRequest([property:JsonRequired] decimal Amount,[property:JsonRequired] string Method,[property:JsonRequired] string Reference,[property:JsonRequired] Guid RequestId);
public sealed record PostReturnResult(int Status,object? Value=null,string? Error=null,string? Tag=null,bool Replayed=false);
public interface IPostReturnRepository {
 Task<PostReturnResult> GetPostReturnAsync(long company,long shipment,long? id,CancellationToken ct);
 Task<PostReturnResult> MutatePostReturnAsync(long company,long actor,long shipment,long? id,string action,PostReturnRequest? request,PostReturnAction? detail,CustomerRefundRequest? refund,string? tag,CancellationToken ct);
}

