using System.Text.Json.Serialization;
namespace LogisticsERP.Application.Sorting;
public sealed record SortingItem([property: JsonRequired] long ShipmentId,[property: JsonRequired] string ETag);
public sealed record SortingRequest([property: JsonRequired] long WarehouseId,[property: JsonRequired] SortingItem[] Items);
public sealed record SortingBatchInfo(long Id,long CompanyId,long BranchId,long WarehouseId,string BatchNo,long CreatedByUserId,DateTimeOffset CreatedAt);
public sealed record SortingBatchDetails(SortingBatchInfo Batch,IReadOnlyList<long> ShipmentIds);
public sealed record SortingRejection(long ShipmentId,string Outcome,string Reason,string Message);
public sealed record SortingOutcome(SortingBatchInfo? Batch,IReadOnlyList<long> AcceptedShipmentIds,IReadOnlyList<SortingRejection> Rejected) {
 public int AcceptedCount=>AcceptedShipmentIds.Count;
 public int RejectedCount=>Rejected.Count;
}
public sealed record SortingResult(int Status,object? Value=null,string? Error=null);
public interface ISortingRepository {
 Task<SortingResult> GetSortingAsync(long company,long? id,int page,int size,CancellationToken ct);
 Task<SortingResult> CreateSortingAsync(long company,long actor,SortingRequest request,CancellationToken ct);
}


