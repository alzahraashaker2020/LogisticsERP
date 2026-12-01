using System.Text.Json.Serialization;
namespace LogisticsERP.Application.Finance;
public sealed record SettlementRequest([property:JsonRequired] long AccountId,[property:JsonRequired] DateOnly PeriodFrom,[property:JsonRequired] DateOnly PeriodTo,[property:JsonRequired] Guid RequestId) {
 [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public IReadOnlyList<long>? ShipmentIds {get;init;}
}
public sealed record PaymentLine([property:JsonRequired] long SettlementId,[property:JsonRequired] decimal Amount);
public sealed record PaymentRequest([property:JsonRequired] long AccountId,[property:JsonRequired] decimal Amount,[property:JsonRequired] string Method,[property:JsonRequired] string Reference,[property:JsonRequired] Guid RequestId,[property:JsonRequired] IReadOnlyList<PaymentLine> Lines);
public sealed record FinanceAction([property:JsonRequired] string Reason);
public sealed record FinanceResult(int Status,object? Value=null,string? Error=null,string? Tag=null,bool Replayed=false);
public interface IFinanceRepository {
 Task<FinanceResult> GetFinanceAsync(long company,string kind,long? id,int page,int pageSize,CancellationToken ct);
 Task<FinanceResult> CreateFinanceAsync(long company,long actor,SettlementRequest? settlement,PaymentRequest? payment,CancellationToken ct);
 Task<FinanceResult> TransitionFinanceAsync(long company,long actor,string kind,long id,string action,string reason,string? tag,CancellationToken ct);
}

