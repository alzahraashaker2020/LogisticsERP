using System.Security.Claims;
using LogisticsERP.Application.OperationsReporting;
using LogisticsERP.Api.Reporting;

namespace LogisticsERP.Api.Endpoints;

public static class OperationsReportingEndpoints
{
    public static readonly string[] Permissions = ["OPS_REPORTS_READ"];

    public static void MapOperationsReporting(this WebApplication app)
    {
        var group = app.MapGroup("/api/v1/reports/operations")
            .WithTags("Operations reports").RequireAuthorization("OPS_REPORTS_READ");
        foreach (var name in new[] { "summary", "shipments", "custody", "delivery-attempts", "returns", "waiting" })
        {
            var report = name;
            group.MapGet("/" + report, async ([AsParameters] OperationsReportQuery query,
                ClaimsPrincipal user, IOperationsReportingService service, CancellationToken ct) =>
            {
                var company = long.Parse(user.FindFirstValue("company_id")!);
                var result = await service.GetOperationsReportingAsync(company, report, query, ct);
                return result.Value is null
                    ? Results.Problem(statusCode: result.Status, title: result.Error)
                    : Results.Ok(result.Value);
            });
            group.MapGet("/" + report + "/export", async ([AsParameters] OperationsReportQuery query,
                ClaimsPrincipal user, IOperationsReportingService service, HttpContext context, CancellationToken ct) =>
            {
                var company = long.Parse(user.FindFirstValue("company_id")!);
                var result = await service.GetOperationsReportingAsync(company, report, query, ct, export: true);
                if (result.Value is null)
                    return Results.Problem(statusCode: result.Status, title: result.Error);
                ct.ThrowIfCancellationRequested();
                var file = OperationsWorkbook.Create(report, (System.Text.Json.JsonElement)result.Value, query, company, ct);
                context.Response.Headers.CacheControl = "no-store";
                context.Response.Headers["X-Content-Type-Options"] = "nosniff";
                return Results.File(file, OperationsWorkbook.ContentType,
                    $"operations-{report}-{DateTime.UtcNow:yyyyMMdd-HHmmss}.xlsx");
            }).Produces(200, contentType: OperationsWorkbook.ContentType)
                .ProducesProblem(400).ProducesProblem(403).ProducesProblem(404).ProducesProblem(413);
        }
    }
}

