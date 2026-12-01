using System.Security.Cryptography;
using System.Text.Json;

namespace LogisticsERP.Application.Core;

public sealed record BranchWriteRequest(string BranchCode,string Name,string? Address,bool IsActive=true);
public sealed record WarehouseWriteRequest(string WarehouseCode,string Name,bool IsDefault=false,bool IsActive=true);
public sealed record ActiveRequest(bool? IsActive);
public sealed record CoreWriteResult(int Status,object? Value=null,string? Error=null);
public static class CoreVersion
{
    public static string Tag<T>(T value) => "\""+Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(value)))+"\"";
}
public interface ICoreWriteRepository
{
    Task<CoreWriteResult> SaveBranchAsync(long company,long actor,long? id,BranchWriteRequest? request,bool? active,string? version,CancellationToken ct);
    Task<CoreWriteResult> SaveWarehouseAsync(long company,long actor,long? id,long? branchId,WarehouseWriteRequest? request,bool? active,string? version,CancellationToken ct);
}

