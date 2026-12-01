namespace LogisticsERP.Application.Core;

public sealed record PageResult<T>(IReadOnlyList<T> Items, long TotalCount, int Page, int PageSize);
public sealed record CoreListFilter(int Page, int PageSize, string? Search, bool? IsActive);
public sealed record CompanyInfo(long CompanyId, string CompanyCode, string Name, string DefaultCurrencyCode, string TimeZoneId, bool IsActive);
public sealed record BranchInfo(long BranchId, long CompanyId, string BranchCode, string Name, string? Address, bool IsActive);
public sealed record WarehouseInfo(long WarehouseId, long BranchId, string WarehouseCode, string Name, bool IsDefault, bool IsActive);
public sealed record GovernorateInfo(int GovernorateId, string Code, string NameEn, string? NameAr, bool IsActive);
public sealed record AreaInfo(int AreaId, int GovernorateId, string Code, string NameEn, string? NameAr, bool IsActive);

public interface ICoreReadRepository
{
    Task<IReadOnlyList<CompanyInfo>> GetAllCompaniesAsync(long companyId, CancellationToken ct);
    Task<CompanyInfo?> GetCompanyAsync(long companyId, CancellationToken ct);
    Task<PageResult<BranchInfo>> GetAllBranchesAsync(long companyId, CoreListFilter filter, CancellationToken ct);
    Task<BranchInfo?> GetBranchAsync(long companyId, long branchId, CancellationToken ct);
    Task<PageResult<WarehouseInfo>> GetAllWarehousesAsync(long companyId, long? branchId, CoreListFilter filter, CancellationToken ct);
    Task<WarehouseInfo?> GetWarehouseAsync(long companyId, long warehouseId, CancellationToken ct);
    Task<PageResult<GovernorateInfo>> GetAllGovernoratesAsync(CoreListFilter filter, CancellationToken ct);
    Task<PageResult<AreaInfo>> GetAllAreasAsync(int? governorateId, CoreListFilter filter, CancellationToken ct);
}

