using System.Security.Cryptography;
using System.Text.Json;
namespace LogisticsERP.Application.Core;
public interface ICoreReadService {
 Task<IReadOnlyList<CompanyInfo>> GetAllCompaniesAsync(long companyId,CancellationToken ct);
 Task<CompanyInfo?> GetCompanyAsync(long companyId, CancellationToken ct);
 Task<PageResult<BranchInfo>> GetAllBranchesAsync(long companyId, CoreListFilter filter, CancellationToken ct);
 Task<BranchInfo?> GetBranchAsync(long companyId, long branchId, CancellationToken ct);
 Task<PageResult<WarehouseInfo>> GetAllWarehousesAsync(long companyId, long? branchId, CoreListFilter filter, CancellationToken ct);
 Task<WarehouseInfo?> GetWarehouseAsync(long companyId, long warehouseId, CancellationToken ct);
 Task<PageResult<GovernorateInfo>> GetAllGovernoratesAsync(CoreListFilter filter, CancellationToken ct);
 Task<PageResult<AreaInfo>> GetAllAreasAsync(int? governorateId, CoreListFilter filter, CancellationToken ct);
}
public sealed class CoreReadService(ICoreReadRepository repository):ICoreReadService {
 public Task<IReadOnlyList<CompanyInfo>> GetAllCompaniesAsync(long companyId,CancellationToken ct)=>repository.GetAllCompaniesAsync(companyId,ct);
 public Task<CompanyInfo?> GetCompanyAsync(long companyId, CancellationToken ct)=>repository.GetCompanyAsync(companyId,ct);
 public Task<PageResult<BranchInfo>> GetAllBranchesAsync(long companyId, CoreListFilter filter, CancellationToken ct)=>repository.GetAllBranchesAsync(companyId,filter,ct);
 public Task<BranchInfo?> GetBranchAsync(long companyId, long branchId, CancellationToken ct)=>repository.GetBranchAsync(companyId,branchId,ct);
 public Task<PageResult<WarehouseInfo>> GetAllWarehousesAsync(long companyId, long? branchId, CoreListFilter filter, CancellationToken ct)=>repository.GetAllWarehousesAsync(companyId,branchId,filter,ct);
 public Task<WarehouseInfo?> GetWarehouseAsync(long companyId, long warehouseId, CancellationToken ct)=>repository.GetWarehouseAsync(companyId,warehouseId,ct);
 public Task<PageResult<GovernorateInfo>> GetAllGovernoratesAsync(CoreListFilter filter, CancellationToken ct)=>repository.GetAllGovernoratesAsync(filter,ct);
 public Task<PageResult<AreaInfo>> GetAllAreasAsync(int? governorateId, CoreListFilter filter, CancellationToken ct)=>repository.GetAllAreasAsync(governorateId,filter,ct);
}


