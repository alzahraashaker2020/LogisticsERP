namespace LogisticsERP.Application.BranchAccess;

public sealed record BranchAccessScope(long? BranchId, bool Assigned, bool IsActive, bool BranchActive, bool AllBranches, string? RowVersion);
public sealed class BranchAccessContext
{
    public BranchAccessScope? Scope { get; set; }
    public long? BranchId => Scope is { Assigned: true, IsActive: true, BranchActive: true, AllBranches: false } s ? s.BranchId : null;
}
public sealed record UserBranchRequest([property: System.Text.Json.Serialization.JsonRequired] long BranchId);
public sealed record UserBranchActiveRequest([property: System.Text.Json.Serialization.JsonRequired] bool IsActive);
public sealed record BranchAccessResult(int Status, object? Value = null, string? Error = null, string? Tag = null);
public interface IBranchAccessRepository
{
    Task<BranchAccessScope?> ScopeBranchAccessAsync(long company, long user, CancellationToken ct);
    Task<BranchAccessResult> AdminBranchAccessAsync(long company, long actor, long user, long? branch, bool? active, string? tag, CancellationToken ct);
}

