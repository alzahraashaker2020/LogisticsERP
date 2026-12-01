using System.Text.Json.Serialization;
namespace LogisticsERP.Application.Returns;
public interface IReturnService {
 Task<ReturnResult> HistoryReturnAsync(long company,long shipment,CancellationToken ct);
 Task<ReturnResult> MutateReturnAsync(long company,long actor,long shipment,long? id,string action,ReturnRequest? request,ReturnActionRequest? detail,string? tag,CancellationToken ct);
}
public sealed class ReturnService(IReturnRepository repository):IReturnService {
 public Task<ReturnResult> HistoryReturnAsync(long company,long shipment,CancellationToken ct)=>repository.HistoryReturnAsync(company,shipment,ct);
 public Task<ReturnResult> MutateReturnAsync(long company,long actor,long shipment,long? id,string action,ReturnRequest? request,ReturnActionRequest? detail,string? tag,CancellationToken ct)=>repository.MutateReturnAsync(company,actor,shipment,id,action,request,detail,tag,ct);
}


