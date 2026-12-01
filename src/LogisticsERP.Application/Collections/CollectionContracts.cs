using System.Text.Json.Serialization;
namespace LogisticsERP.Application.Collections;
public sealed record CollectionRequest([property: JsonRequired] long DeliveryAttemptId,[property: JsonRequired] decimal Amount,[property: JsonRequired] Guid RequestId,string? ReferenceNo=null);
public sealed record CollectionInfo(long Id,long ShipmentId,long? DeliveryAttemptId,decimal Amount,string HolderType,long? CourierId,long? AgentId,string PaymentMethod,string? ReferenceNo,DateTimeOffset CollectionAt,string Status,long CreatedByUserId,decimal AllocatedAmount,decimal AvailableAmount);
public sealed record CollectionBalance(decimal OrderAmount,decimal CollectedAmount,decimal RemainingAmount,IReadOnlyList<CollectionInfo> Collections);
public sealed record HandoverLineRequest([property: JsonRequired] long CollectionId,[property: JsonRequired] decimal Amount);
public sealed record FeeHandoverLineRequest([property: JsonRequired] long ShippingFeeCollectionId,[property: JsonRequired] decimal Amount);
public sealed record CashHandoverRequest([property: JsonRequired] Guid RequestId,[property: JsonRequired] long BranchId,[property: JsonRequired] string HolderType,[property: JsonRequired] long HolderId,[property: JsonRequired] IReadOnlyList<HandoverLineRequest> Lines,IReadOnlyList<FeeHandoverLineRequest>? ShippingFeeLines=null);
public sealed record HandoverConfirmRequest([property: JsonRequired] decimal Amount);
public sealed record HandoverInfo(long Id,long CompanyId,long BranchId,string HandoverNo,string HolderType,long? CourierId,long? AgentId,decimal ExpectedAmount,decimal HandedOverAmount,string Status,decimal? SubmittedAmount,decimal? ConfirmedAmount,DateTimeOffset? ConfirmedAt,long? ReceivedByUserId,DateTimeOffset CreatedAt,string RowVersion);
public sealed record HandoverLineInfo(long Id,long CollectionId,decimal Amount);
public sealed record FeeHandoverLineInfo(long Id,long ShippingFeeCollectionId,decimal Amount);
public sealed record HandoverDetails(HandoverInfo Handover,IReadOnlyList<HandoverLineInfo> Lines,IReadOnlyList<FeeHandoverLineInfo>? ShippingFeeLines=null);
public sealed record CashPage<T>(IReadOnlyList<T> Items,long TotalCount,int Page,int PageSize);
public sealed record CashResult(int Status,object? Value=null,string? Error=null,string? Tag=null,bool Replayed=false);
public interface ICashRepository {
 Task<CashResult> GetShipmentCollectionsAsync(long company,long shipment,CancellationToken ct);
 Task<CashResult> CollectCashAsync(long company,long actor,long shipment,CollectionRequest request,string? tag,CancellationToken ct);
 Task<CashResult> GetAllCashHandoversAsync(long company,long? branch,string? holderType,long? holderId,string? status,int page,int pageSize,CancellationToken ct);
 Task<CashResult> GetCashHandoverAsync(long company,long id,CancellationToken ct);
 Task<CashResult> CreateCashHandoverAsync(long company,long actor,CashHandoverRequest request,CancellationToken ct);
 Task<CashResult> UpdateCashHandoverStatusAsync(long company,long actor,long id,string action,decimal? amount,string? tag,CancellationToken ct);
}


