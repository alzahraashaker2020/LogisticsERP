using System.Text.Json.Serialization;
namespace LogisticsERP.Application.Collections;
public interface ICashService {
 Task<CashResult> GetShipmentCollectionsAsync(long company,long shipment,CancellationToken ct);
 Task<CashResult> CollectCashAsync(long company,long actor,long shipment,CollectionRequest request,string? tag,CancellationToken ct);
 Task<CashResult> GetAllCashHandoversAsync(long company,long? branch,string? holderType,long? holderId,string? status,int page,int pageSize,CancellationToken ct);
 Task<CashResult> GetCashHandoverAsync(long company,long id,CancellationToken ct);
 Task<CashResult> CreateCashHandoverAsync(long company,long actor,CashHandoverRequest request,CancellationToken ct);
 Task<CashResult> UpdateCashHandoverStatusAsync(long company,long actor,long id,string action,decimal? amount,string? tag,CancellationToken ct);
}
public sealed class CashService(ICashRepository repository):ICashService {
 public Task<CashResult> GetShipmentCollectionsAsync(long company,long shipment,CancellationToken ct)=>repository.GetShipmentCollectionsAsync(company,shipment,ct);
 public Task<CashResult> CollectCashAsync(long company,long actor,long shipment,CollectionRequest request,string? tag,CancellationToken ct)=>repository.CollectCashAsync(company,actor,shipment,request,tag,ct);
 public Task<CashResult> GetAllCashHandoversAsync(long company,long? branch,string? holderType,long? holderId,string? status,int page,int pageSize,CancellationToken ct)=>repository.GetAllCashHandoversAsync(company,branch,holderType,holderId,status,page,pageSize,ct);
 public Task<CashResult> GetCashHandoverAsync(long company,long id,CancellationToken ct)=>repository.GetCashHandoverAsync(company,id,ct);
 public Task<CashResult> CreateCashHandoverAsync(long company,long actor,CashHandoverRequest request,CancellationToken ct)=>repository.CreateCashHandoverAsync(company,actor,request,ct);
 public Task<CashResult> UpdateCashHandoverStatusAsync(long company,long actor,long id,string action,decimal? amount,string? tag,CancellationToken ct)=>repository.UpdateCashHandoverStatusAsync(company,actor,id,action,amount,tag,ct);
}


