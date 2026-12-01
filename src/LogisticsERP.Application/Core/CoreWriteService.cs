using System.Security.Cryptography;
using System.Text.Json;
namespace LogisticsERP.Application.Core;
public interface ICoreWriteService {
 Task<CoreWriteResult> SaveBranchAsync(long company,long actor,long? id,BranchWriteRequest? request,bool? active,string? version,CancellationToken ct);
 Task<CoreWriteResult> SaveWarehouseAsync(long company,long actor,long? id,long? branchId,WarehouseWriteRequest? request,bool? active,string? version,CancellationToken ct);
}
public sealed class CoreWriteService(ICoreWriteRepository repository):ICoreWriteService {
 public Task<CoreWriteResult> SaveBranchAsync(long company,long actor,long? id,BranchWriteRequest? request,bool? active,string? version,CancellationToken ct)=>repository.SaveBranchAsync(company,actor,id,request,active,version,ct);
 public Task<CoreWriteResult> SaveWarehouseAsync(long company,long actor,long? id,long? branchId,WarehouseWriteRequest? request,bool? active,string? version,CancellationToken ct)=>repository.SaveWarehouseAsync(company,actor,id,branchId,request,active,version,ct);
}


