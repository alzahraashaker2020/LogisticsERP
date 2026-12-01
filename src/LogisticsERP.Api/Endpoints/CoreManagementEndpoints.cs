using System.Security.Claims;
using LogisticsERP.Application.Core;

namespace LogisticsERP.Api.Endpoints;

public static class CoreManagementEndpoints
{
    public static readonly string[] Permissions=["CORE_BRANCHES_MANAGE","CORE_WAREHOUSES_MANAGE"];
    static long Company(ClaimsPrincipal p)=>long.Parse(p.FindFirstValue("company_id")!);
    static long Actor(ClaimsPrincipal p)=>long.Parse(p.FindFirstValue("sub")!);
    static string? Version(HttpContext ctx)=>ctx.Request.Headers.IfMatch.ToString();
    static IResult Reply(CoreWriteResult result,HttpContext ctx,string entity)
    {
        if(result.Value is not null)
        {
            var id=result.Value is BranchInfo b?b.BranchId:((WarehouseInfo)result.Value).WarehouseId;
            ctx.Response.Headers.ETag=result.Value is BranchInfo branch?CoreVersion.Tag(branch):CoreVersion.Tag((WarehouseInfo)result.Value);
            return result.Status==201?Results.Created($"/api/v1/core/{entity}/{id}",result.Value):Results.Ok(result.Value);
        }
        return Results.Problem(statusCode:result.Status,title:result.Error??"Record not found");
    }
    public static void MapCoreManagement(this WebApplication app)
    {
        var group=app.MapGroup("/api/v1/core").WithTags("Core management").RequireAuthorization();
        group.MapPost("/branches",async(BranchWriteRequest req,ClaimsPrincipal user,ICoreWriteService service,HttpContext ctx,CancellationToken ct)=>Reply(await service.SaveBranchAsync(Company(user),Actor(user),null,req,null,null,ct),ctx,"branches")).RequireAuthorization("CORE_BRANCHES_MANAGE");
        group.MapPut("/branches/{id:long}",async(long id,BranchWriteRequest req,ClaimsPrincipal user,ICoreWriteService service,HttpContext ctx,CancellationToken ct)=>Reply(await service.SaveBranchAsync(Company(user),Actor(user),id,req,null,Version(ctx),ct),ctx,"branches")).RequireAuthorization("CORE_BRANCHES_MANAGE");
        group.MapPatch("/branches/{id:long}/active",async(long id,ActiveRequest req,ClaimsPrincipal user,ICoreWriteService service,HttpContext ctx,CancellationToken ct)=>req.IsActive is null?Results.Problem(statusCode:400,title:"isActive is required"):Reply(await service.SaveBranchAsync(Company(user),Actor(user),id,null,req.IsActive,Version(ctx),ct),ctx,"branches")).RequireAuthorization("CORE_BRANCHES_MANAGE");
        group.MapPost("/branches/{branchId:long}/warehouses",async(long branchId,WarehouseWriteRequest req,ClaimsPrincipal user,ICoreWriteService service,HttpContext ctx,CancellationToken ct)=>Reply(await service.SaveWarehouseAsync(Company(user),Actor(user),null,branchId,req,null,null,ct),ctx,"warehouses")).RequireAuthorization("CORE_WAREHOUSES_MANAGE");
        group.MapPut("/warehouses/{id:long}",async(long id,WarehouseWriteRequest req,ClaimsPrincipal user,ICoreWriteService service,HttpContext ctx,CancellationToken ct)=>Reply(await service.SaveWarehouseAsync(Company(user),Actor(user),id,null,req,null,Version(ctx),ct),ctx,"warehouses")).RequireAuthorization("CORE_WAREHOUSES_MANAGE");
        group.MapPatch("/warehouses/{id:long}/active",async(long id,ActiveRequest req,ClaimsPrincipal user,ICoreWriteService service,HttpContext ctx,CancellationToken ct)=>req.IsActive is null?Results.Problem(statusCode:400,title:"isActive is required"):Reply(await service.SaveWarehouseAsync(Company(user),Actor(user),id,null,null,req.IsActive,Version(ctx),ct),ctx,"warehouses")).RequireAuthorization("CORE_WAREHOUSES_MANAGE");
    }
}

