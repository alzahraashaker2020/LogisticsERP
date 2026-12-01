using System.Text.Json.Serialization;
using LogisticsERP.Application.Collections;
namespace LogisticsERP.Application.PartyAccess;
public interface IPartyAccessService {
 Task<PartyAccessScope?> ScopePartyAccessAsync(long company,long user,CancellationToken ct);
 Task<PartyAccessResult> AdminPartyAccessAsync(long company,long actor,long user,PartyBindingRequest? request,bool? active,string? tag,CancellationToken ct);
 Task<PartyAccessResult> GetPartyAccessAsync(long company,long actor,string kind,long? id,int page,int pageSize,CancellationToken ct);
 Task<PartyAccessResult> MutatePartyAccessAsync(long company,long actor,string action,long id,object? body,string? tag,CancellationToken ct);
}
public sealed class PartyAccessService(IPartyAccessRepository repository):IPartyAccessService {
 public Task<PartyAccessScope?> ScopePartyAccessAsync(long company,long user,CancellationToken ct)=>repository.ScopePartyAccessAsync(company,user,ct);
 public Task<PartyAccessResult> AdminPartyAccessAsync(long company,long actor,long user,PartyBindingRequest? request,bool? active,string? tag,CancellationToken ct)=>repository.AdminPartyAccessAsync(company,actor,user,request,active,tag,ct);
 public Task<PartyAccessResult> GetPartyAccessAsync(long company,long actor,string kind,long? id,int page,int pageSize,CancellationToken ct)=>repository.GetPartyAccessAsync(company,actor,kind,id,page,pageSize,ct);
 public Task<PartyAccessResult> MutatePartyAccessAsync(long company,long actor,string action,long id,object? body,string? tag,CancellationToken ct)=>repository.MutatePartyAccessAsync(company,actor,action,id,body,tag,ct);
}


