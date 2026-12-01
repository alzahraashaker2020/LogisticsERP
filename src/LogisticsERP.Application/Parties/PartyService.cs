
namespace LogisticsERP.Application.Parties;
public interface IPartyService {
 Task<PartyResult> GetAllPartiesAsync(PartyKind kind,long company,LogisticsERP.Application.Core.CoreListFilter filter,CancellationToken ct);
 Task<PartyResult> GetPartyAsync(PartyKind kind,long company,long id,CancellationToken ct);
 Task<PartyResult> SavePartyAsync(PartyKind kind,long company,long actor,long? id,PartyRequest? request,bool? active,string? version,CancellationToken ct);
 Task<PartyResult> ManagePartyBranchesAsync(PartyKind kind,long company,long actor,long id,PartyBranchItem[]? items,string? version,CancellationToken ct);
 Task<PartyResult> ManagePartyCoverageAsync(PartyKind kind,long company,long actor,long id,PartyCoverageItem[]? items,string? version,CancellationToken ct);
}
public sealed class PartyService(IPartyRepository repository):IPartyService {
 public Task<PartyResult> GetAllPartiesAsync(PartyKind kind,long company,LogisticsERP.Application.Core.CoreListFilter filter,CancellationToken ct)=>repository.GetAllPartiesAsync(kind,company,filter,ct);
 public Task<PartyResult> GetPartyAsync(PartyKind kind,long company,long id,CancellationToken ct)=>repository.GetPartyAsync(kind,company,id,ct);
 public Task<PartyResult> SavePartyAsync(PartyKind kind,long company,long actor,long? id,PartyRequest? request,bool? active,string? version,CancellationToken ct)=>request is not null&&!PartyRules.IsValid(kind,request)?Task.FromResult(new PartyResult(400,Error:"Invalid party fields")):repository.SavePartyAsync(kind,company,actor,id,request,active,version,ct);
 public Task<PartyResult> ManagePartyBranchesAsync(PartyKind kind,long company,long actor,long id,PartyBranchItem[]? items,string? version,CancellationToken ct)=>repository.ManagePartyBranchesAsync(kind,company,actor,id,items,version,ct);
 public Task<PartyResult> ManagePartyCoverageAsync(PartyKind kind,long company,long actor,long id,PartyCoverageItem[]? items,string? version,CancellationToken ct)=>repository.ManagePartyCoverageAsync(kind,company,actor,id,items,version,ct);
}



