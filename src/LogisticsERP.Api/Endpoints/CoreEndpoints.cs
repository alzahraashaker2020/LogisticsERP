using System.Security.Claims;
using LogisticsERP.Application.Core;

namespace LogisticsERP.Api.Endpoints;

public sealed class CoreListQuery
{
    public int? Page { get; set; }
    public int? PageSize { get; set; }
    public string? Search { get; set; }
    public bool? IsActive { get; set; }
    public CoreListFilter ToFilter() => new(Page ?? 1,PageSize ?? 20,Search,IsActive);
    public bool IsValid() => (Page ?? 1) is >=1 and <=1_000_000 && (PageSize ?? 20) is >=1 and <=100 && (Search?.Length ?? 0)<=200;
}
public static class CoreEndpoints
{
    public static readonly string[] Permissions = ["CORE_COMPANY_READ","CORE_BRANCHES_READ","CORE_WAREHOUSES_READ","CORE_GEOGRAPHY_READ"];
    static long CompanyId(ClaimsPrincipal user) => long.Parse(user.FindFirstValue("company_id")!);
    static IResult Invalid() => Results.Problem(statusCode:400,title:"Invalid list filters",detail:"page must be 1–1000000, pageSize 1–100, search at most 200 characters, and filter IDs positive.");
    public static void MapCore(this WebApplication app)
    {
        var core=app.MapGroup("/api/v1/core").WithTags("Core master data").RequireAuthorization();
        core.MapGet("/governorates/export",async(string? search,bool? isActive,GeographyExportService service,CancellationToken ct)=>{
            if(search?.Length>200)return Invalid();
            return Results.File(await service.DownloadAsync(false,search,isActive,null,ct),"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet","governorates.xlsx");
        }).Produces(200,contentType:"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet").RequireAuthorization("CORE_GEOGRAPHY_READ");
        core.MapGet("/areas/export",async(string? search,bool? isActive,int? governorateId,GeographyExportService service,CancellationToken ct)=>{
            if(search?.Length>200 || governorateId is <=0)return Invalid();
            return Results.File(await service.DownloadAsync(true,search,isActive,governorateId,ct),"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet","areas.xlsx");
        }).Produces(200,contentType:"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet").RequireAuthorization("CORE_GEOGRAPHY_READ");
        core.MapGet("/company",async(ClaimsPrincipal user,ICoreReadService service,CancellationToken ct)=>{
            var value=await service.GetCompanyAsync(CompanyId(user),ct); return value is null?Results.NotFound():Results.Ok(value);
        }).RequireAuthorization("CORE_COMPANY_READ");
        core.MapGet("/branches",async([AsParameters] CoreListQuery query,ClaimsPrincipal user,ICoreReadService service,CancellationToken ct)=>query.IsValid()?Results.Ok(await service.GetAllBranchesAsync(CompanyId(user),query.ToFilter(),ct)):Invalid()).RequireAuthorization("CORE_BRANCHES_READ");
        core.MapGet("/branches/{id:long}",async(long id,ClaimsPrincipal user,ICoreReadService service,HttpContext ctx,CancellationToken ct)=>{
            if(id<=0)return Invalid(); var value=await service.GetBranchAsync(CompanyId(user),id,ct);if(value is not null)ctx.Response.Headers.ETag=CoreVersion.Tag(value);return value is null?Results.NotFound():Results.Ok(value);
        }).RequireAuthorization("CORE_BRANCHES_READ");
        core.MapGet("/warehouses",async([AsParameters] CoreListQuery query,long? branchId,ClaimsPrincipal user,ICoreReadService service,CancellationToken ct)=>query.IsValid() && (branchId is null or >0)?Results.Ok(await service.GetAllWarehousesAsync(CompanyId(user),branchId,query.ToFilter(),ct)):Invalid()).RequireAuthorization("CORE_WAREHOUSES_READ");
        core.MapGet("/warehouses/{id:long}",async(long id,ClaimsPrincipal user,ICoreReadService service,HttpContext ctx,CancellationToken ct)=>{
            if(id<=0)return Invalid();var value=await service.GetWarehouseAsync(CompanyId(user),id,ct);if(value is not null)ctx.Response.Headers.ETag=CoreVersion.Tag(value);return value is null?Results.NotFound():Results.Ok(value);
        }).RequireAuthorization("CORE_WAREHOUSES_READ");
        core.MapGet("/governorates",async([AsParameters] CoreListQuery query,ICoreReadService service,CancellationToken ct)=>query.IsValid()?Results.Ok(await service.GetAllGovernoratesAsync(query.ToFilter(),ct)):Invalid()).RequireAuthorization("CORE_GEOGRAPHY_READ");
        core.MapGet("/areas",async([AsParameters] CoreListQuery query,int? governorateId,ICoreReadService service,CancellationToken ct)=>query.IsValid() && (governorateId is null or >0)?Results.Ok(await service.GetAllAreasAsync(governorateId,query.ToFilter(),ct)):Invalid()).RequireAuthorization("CORE_GEOGRAPHY_READ");
    }
}


