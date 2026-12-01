using System.Text.Json.Serialization;
using LogisticsERP.Application.Collections;
namespace LogisticsERP.Application.PartyAccess;
public sealed record PartyBindingRequest([property:JsonRequired] string PartyType,[property:JsonRequired] long PartyId);
public sealed record PartyBindingActiveRequest([property:JsonRequired] bool IsActive);
public sealed record MyHandoverRequest([property:JsonRequired] Guid RequestId,[property:JsonRequired] long BranchId,[property:JsonRequired] IReadOnlyList<HandoverLineRequest> Lines,IReadOnlyList<FeeHandoverLineRequest>? ShippingFeeLines=null);
public sealed record PartyAccessScope(long UserId,long CompanyId,string PartyType,long PartyId,bool IsActive,bool PartyActive,string RowVersion);
public sealed record PartyAccessResult(int Status,object? Value=null,string? Error=null,string? Tag=null,bool Replayed=false);
public interface IPartyAccessRepository {
 Task<PartyAccessScope?> ScopePartyAccessAsync(long company,long user,CancellationToken ct);
 Task<PartyAccessResult> AdminPartyAccessAsync(long company,long actor,long user,PartyBindingRequest? request,bool? active,string? tag,CancellationToken ct);
 Task<PartyAccessResult> GetPartyAccessAsync(long company,long actor,string kind,long? id,int page,int pageSize,CancellationToken ct);
 Task<PartyAccessResult> MutatePartyAccessAsync(long company,long actor,string action,long id,object? body,string? tag,CancellationToken ct);
}

