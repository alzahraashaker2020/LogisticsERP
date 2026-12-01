namespace LogisticsERP.Api.Middleware;
public sealed class CorrelationIdMiddleware(RequestDelegate next)
{
    public const string HeaderName = "X-Correlation-ID";
    public async Task InvokeAsync(HttpContext context, ILogger<CorrelationIdMiddleware> logger)
    {
        var candidate = context.Request.Headers[HeaderName].ToString();
        var id = candidate.Length is > 0 and <= 100 && candidate.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_')
            ? candidate : Guid.NewGuid().ToString("N");
        context.TraceIdentifier = id;
        context.Response.Headers[HeaderName] = id;
        using (logger.BeginScope(new Dictionary<string, object> { ["CorrelationId"] = id }))
            await next(context);
    }
}

