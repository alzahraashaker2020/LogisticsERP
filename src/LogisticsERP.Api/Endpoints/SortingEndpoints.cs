using System.Security.Claims;
using LogisticsERP.Application.Sorting;
namespace LogisticsERP.Api.Endpoints;
public static class SortingEndpoints {
 public static readonly string[] Permissions=["OPS_SORTING_READ","OPS_SORTING_CREATE"];
 static long Company(ClaimsPrincipal p)=>long.Parse(p.FindFirstValue("company_id")!);
 static IResult Reply(SortingResult r){if(r.Value is null)return Results.Problem(statusCode:r.Status,title:r.Error);return r.Status==201?Results.Created("/api/v1/sorting/batches/"+((SortingOutcome)r.Value).Batch!.Id,r.Value):Results.Ok(r.Value);}
 public static void MapSorting(this WebApplication app){var g=app.MapGroup("/api/v1/sorting/batches").WithTags("Sorting").RequireAuthorization();
  g.MapGet("",async(int? page,int? pageSize,ClaimsPrincipal u,ISortingService service,CancellationToken ct)=>Reply(await service.GetSortingAsync(Company(u),null,page??1,pageSize??20,ct))).RequireAuthorization("OPS_SORTING_READ");
  g.MapGet("/{id:long}",async(long id,ClaimsPrincipal u,ISortingService service,CancellationToken ct)=>Reply(await service.GetSortingAsync(Company(u),id,1,20,ct))).RequireAuthorization("OPS_SORTING_READ");
  g.MapPost("",async(SortingRequest req,ClaimsPrincipal u,ISortingService service,CancellationToken ct)=>Reply(await service.CreateSortingAsync(Company(u),long.Parse(u.FindFirstValue("sub")!),req,ct))).RequireAuthorization("OPS_SORTING_CREATE");
 }
}


