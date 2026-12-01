using System.Security.Claims;
using LogisticsERP.Application.BranchAccess;
using LogisticsERP.Application.PartyAccess;

namespace LogisticsERP.Api.Middleware;

public sealed class BranchAccessMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext c, IBranchAccessService service, BranchAccessContext context)
    {
        if (c.User.Identity?.IsAuthenticated != true) { await next(c); return; }
        var company = long.Parse(c.User.FindFirstValue("company_id")!); var user = long.Parse(c.User.FindFirstValue("sub")!);
        var scope = await service.ScopeBranchAccessAsync(company, user, c.RequestAborted); context.Scope = scope;
        var path = c.Request.Path.Value?.TrimEnd('/') ?? "";
        if (!path.StartsWith("/api/v1/", StringComparison.OrdinalIgnoreCase) || path.StartsWith("/api/v1/auth/", StringComparison.OrdinalIgnoreCase) || path.StartsWith("/api/v1/system/", StringComparison.OrdinalIgnoreCase)) { await next(c); return; }
        // Party accounts retain their separate, ownership-checked portal.
        if (c.Items.ContainsKey(typeof(PartyAccessScope))) { await next(c); return; }
        var administration = path.StartsWith("/api/v1/security/", StringComparison.OrdinalIgnoreCase) || path.StartsWith("/api/v1/branch-access/", StringComparison.OrdinalIgnoreCase) || path.StartsWith("/api/v1/party-access/", StringComparison.OrdinalIgnoreCase);
        var geography = HttpMethods.IsGet(c.Request.Method) && (path.StartsWith("/api/v1/core/governorates", StringComparison.OrdinalIgnoreCase) || path.StartsWith("/api/v1/core/areas", StringComparison.OrdinalIgnoreCase) || path.Equals("/api/v1/core/company", StringComparison.OrdinalIgnoreCase));
        if (scope is null || scope.Assigned && (!scope.IsActive || !scope.BranchActive) || !scope.AllBranches && (scope.Assigned ? IsCompanyWide(path, c.Request.Method) : !administration && !geography))
        { await Results.Problem(statusCode: 403, title: "Active branch assignment or all-branches supervision permission required").ExecuteAsync(c); return; }
        await next(c);
    }
    static bool IsCompanyWide(string path, string method) =>
        path.StartsWith("/api/v1/security/", StringComparison.OrdinalIgnoreCase) || path.StartsWith("/api/v1/branch-access/", StringComparison.OrdinalIgnoreCase) || path.StartsWith("/api/v1/party-access/", StringComparison.OrdinalIgnoreCase) ||
        path.StartsWith("/api/v1/company/", StringComparison.OrdinalIgnoreCase) && !HttpMethods.IsGet(method) ||
        path.StartsWith("/api/v1/finance/", StringComparison.OrdinalIgnoreCase) || path.StartsWith("/api/v1/pricing/", StringComparison.OrdinalIgnoreCase) ||
        path.StartsWith("/api/v1/parties/", StringComparison.OrdinalIgnoreCase) && !HttpMethods.IsGet(method) ||
        path.StartsWith("/api/v1/core/", StringComparison.OrdinalIgnoreCase) && !HttpMethods.IsGet(method) && !(path.StartsWith("/api/v1/core/warehouses/", StringComparison.OrdinalIgnoreCase) || path.StartsWith("/api/v1/core/branches/", StringComparison.OrdinalIgnoreCase));
}

