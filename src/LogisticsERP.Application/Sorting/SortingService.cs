using System.Text.Json.Serialization;
namespace LogisticsERP.Application.Sorting;
public interface ISortingService {
 Task<SortingResult> GetSortingAsync(long company,long? id,int page,int size,CancellationToken ct);
 Task<SortingResult> CreateSortingAsync(long company,long actor,SortingRequest request,CancellationToken ct);
}
public sealed class SortingService(ISortingRepository repository):ISortingService {
 public Task<SortingResult> GetSortingAsync(long company,long? id,int page,int size,CancellationToken ct)=>repository.GetSortingAsync(company,id,page,size,ct);
 public Task<SortingResult> CreateSortingAsync(long company,long actor,SortingRequest request,CancellationToken ct){var error=SortingRules.ValidateBatch(request);return error is null?repository.CreateSortingAsync(company,actor,request,ct):Task.FromResult(new SortingResult(400,Error:error));}
}



