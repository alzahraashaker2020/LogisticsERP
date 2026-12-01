namespace LogisticsERP.Application.Parties;

public enum PartyKind { Merchant,Courier,Agent }
public sealed record PartyInfo(long Id,long CompanyId,string Code,string Name,string? Mobile,string? Email,string? Address,string? NationalId,string? CommercialRegistrationNo,string? TaxNo,long? BranchId,string StatusCode,bool IsActive);
public sealed record PartyRequest(string Code,string Name,string? Mobile=null,string? Email=null,string? Address=null,string? NationalId=null,string? CommercialRegistrationNo=null,string? TaxNo=null,long? BranchId=null,bool IsActive=true);
public sealed record PartyBranchInfo(long Id,long BranchId,bool IsDefault,bool IsActive);
public sealed record PartyBranchItem(long BranchId,bool IsDefault=false,bool IsActive=true);
public sealed record PartyBranchesRequest(PartyBranchItem[]? Items);
public sealed record PartyCoverageInfo(long Id,int GovernorateId,int? AreaId,bool IsActive);
public sealed record PartyCoverageItem(int GovernorateId,int? AreaId=null,bool IsActive=true);
public sealed record PartyCoverageRequest(PartyCoverageItem[]? Items);
public sealed record PartyResult(int Status,object? Value=null,string? Error=null,string? Version=null);
public interface IPartyRepository
{
    Task<PartyResult> GetAllPartiesAsync(PartyKind kind,long company,LogisticsERP.Application.Core.CoreListFilter filter,CancellationToken ct);
    Task<PartyResult> GetPartyAsync(PartyKind kind,long company,long id,CancellationToken ct);
    Task<PartyResult> SavePartyAsync(PartyKind kind,long company,long actor,long? id,PartyRequest? request,bool? active,string? version,CancellationToken ct);
    Task<PartyResult> ManagePartyBranchesAsync(PartyKind kind,long company,long actor,long id,PartyBranchItem[]? items,string? version,CancellationToken ct);
    Task<PartyResult> ManagePartyCoverageAsync(PartyKind kind,long company,long actor,long id,PartyCoverageItem[]? items,string? version,CancellationToken ct);
}

