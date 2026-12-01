using System.Text.Json.Serialization;
namespace LogisticsERP.Application.Finance;
public interface IFinanceService {
 Task<FinanceResult> GetFinanceAsync(long company,string kind,long? id,int page,int pageSize,CancellationToken ct);
 Task<FinanceResult> CreateFinanceAsync(long company,long actor,SettlementRequest? settlement,PaymentRequest? payment,CancellationToken ct);
 Task<FinanceResult> TransitionFinanceAsync(long company,long actor,string kind,long id,string action,string reason,string? tag,CancellationToken ct);
}
public sealed class FinanceService(IFinanceRepository repository):IFinanceService {
 public Task<FinanceResult> GetFinanceAsync(long company,string kind,long? id,int page,int pageSize,CancellationToken ct)=>repository.GetFinanceAsync(company,kind,id,page,pageSize,ct);
 public Task<FinanceResult> CreateFinanceAsync(long company,long actor,SettlementRequest? settlement,PaymentRequest? payment,CancellationToken ct){var error=settlement is not null?FinanceRules.ValidateSettlement(settlement):payment is not null?FinanceRules.ValidatePayment(payment):"Financial request required";return error is null?repository.CreateFinanceAsync(company,actor,settlement,payment,ct):Task.FromResult(new FinanceResult(400,Error:error));}
 public Task<FinanceResult> TransitionFinanceAsync(long company,long actor,string kind,long id,string action,string reason,string? tag,CancellationToken ct)=>repository.TransitionFinanceAsync(company,actor,kind,id,action,reason,tag,ct);
}



