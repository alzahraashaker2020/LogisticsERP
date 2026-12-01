
namespace LogisticsERP.Application.BranchAccess;
public interface IBranchAccessService {
 Task<BranchAccessScope?> ScopeBranchAccessAsync(long company, long user, CancellationToken ct);
 Task<BranchAccessResult> AdminBranchAccessAsync(long company, long actor, long user, long? branch, bool? active, string? tag, CancellationToken ct);
}
public sealed class BranchAccessService(IBranchAccessRepository repository):IBranchAccessService {
 public Task<BranchAccessScope?> ScopeBranchAccessAsync(long company, long user, CancellationToken ct)=>repository.ScopeBranchAccessAsync(company,user,ct);
 public Task<BranchAccessResult> AdminBranchAccessAsync(long company, long actor, long user, long? branch, bool? active, string? tag, CancellationToken ct)=>repository.AdminBranchAccessAsync(company,actor,user,branch,active,tag,ct);
}


