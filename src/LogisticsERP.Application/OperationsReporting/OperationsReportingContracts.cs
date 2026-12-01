namespace LogisticsERP.Application.OperationsReporting;

public sealed record OperationsReportQuery(
    DateOnly? From = null, DateOnly? To = null, long? BranchId = null,
    long? MerchantId = null, int? GovernorateId = null, int? AreaId = null,
    string? Status = null, string? HolderType = null, long? HolderId = null,
    string? ReturnKind = null, int Page = 1, int PageSize = 25, string? WaitingStage = null, int? MinWaitingHours = null, bool? OverdueOnly = null);

public sealed record OperationsReportResult(int Status, object? Value = null, string? Error = null);

public interface IOperationsReportingRepository
{
    Task<OperationsReportResult> GetOperationsReportingAsync(long company, string report, OperationsReportQuery query, CancellationToken ct, bool export = false);
}

