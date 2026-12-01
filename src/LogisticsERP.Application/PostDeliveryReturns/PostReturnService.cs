using System.Text.Json.Serialization;
namespace LogisticsERP.Application.PostDeliveryReturns;
public interface IPostReturnService {
 Task<PostReturnResult> GetPostReturnAsync(long company,long shipment,long? id,CancellationToken ct);
 Task<PostReturnResult> MutatePostReturnAsync(long company,long actor,long shipment,long? id,string action,PostReturnRequest? request,PostReturnAction? detail,CustomerRefundRequest? refund,string? tag,CancellationToken ct);
}
public sealed class PostReturnService(IPostReturnRepository repository):IPostReturnService {
 public Task<PostReturnResult> GetPostReturnAsync(long company,long shipment,long? id,CancellationToken ct)=>repository.GetPostReturnAsync(company,shipment,id,ct);
 public Task<PostReturnResult> MutatePostReturnAsync(long company,long actor,long shipment,long? id,string action,PostReturnRequest? request,PostReturnAction? detail,CustomerRefundRequest? refund,string? tag,CancellationToken ct)=>repository.MutatePostReturnAsync(company,actor,shipment,id,action,request,detail,refund,tag,ct);
}


