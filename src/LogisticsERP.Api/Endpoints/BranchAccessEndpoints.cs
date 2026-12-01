using System.Security.Claims;
using LogisticsERP.Application.BranchAccess;

namespace LogisticsERP.Api.Endpoints;

public static class BranchAccessEndpoints
{
    public static readonly string[] Permissions = ["AUTH_USER_BRANCH_MANAGE", "BRANCH_ALL_ACCESS", "SYSTEM_DIAGNOSTICS_READ"];
    public static void MapBranchAccess(this WebApplication app)
    {
        var group = app.MapGroup("/api/v1/branch-access/users").WithTags("Employee branch access").RequireAuthorization("AUTH_USER_BRANCH_MANAGE");
        static IResult Reply(BranchAccessResult r, HttpContext c)
        { if (r.Tag is not null) c.Response.Headers.ETag = r.Tag; return r.Value is null ? Results.Problem(statusCode: r.Status, title: r.Error) : Results.Ok(r.Value); }
        group.MapGet("/{id:long}", async(long id, ClaimsPrincipal u, IBranchAccessService service, HttpContext c, CancellationToken ct) => Reply(await service.AdminBranchAccessAsync(long.Parse(u.FindFirstValue("company_id")!), long.Parse(u.FindFirstValue("sub")!), id, null, null, null, ct), c));
        group.MapPost("/{id:long}", async(long id, UserBranchRequest body, ClaimsPrincipal u, IBranchAccessService service, HttpContext c, CancellationToken ct) => Reply(await service.AdminBranchAccessAsync(long.Parse(u.FindFirstValue("company_id")!), long.Parse(u.FindFirstValue("sub")!), id, body.BranchId, null, c.Request.Headers.IfMatch.FirstOrDefault(), ct), c));
        group.MapPatch("/{id:long}/active", async(long id, UserBranchActiveRequest body, ClaimsPrincipal u, IBranchAccessService service, HttpContext c, CancellationToken ct) => Reply(await service.AdminBranchAccessAsync(long.Parse(u.FindFirstValue("company_id")!), long.Parse(u.FindFirstValue("sub")!), id, null, body.IsActive, c.Request.Headers.IfMatch.FirstOrDefault(), ct), c));
    }
}

