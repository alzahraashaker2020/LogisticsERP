using LogisticsERP.Api.Middleware;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;
namespace LogisticsERP.Tests;
public class CorrelationIdMiddlewareTests
{
    [Fact] public async Task Accepts_Safe_Correlation_Id()
    {
        var ctx = new DefaultHttpContext();
        ctx.Request.Headers[CorrelationIdMiddleware.HeaderName] = "trace_123";
        var middleware = new CorrelationIdMiddleware(_ => Task.CompletedTask);
        await middleware.InvokeAsync(ctx, NullLogger<CorrelationIdMiddleware>.Instance);
        Assert.Equal("trace_123", ctx.TraceIdentifier);
        Assert.Equal("trace_123", ctx.Response.Headers[CorrelationIdMiddleware.HeaderName].ToString());
    }
    [Fact] public async Task Replaces_Invalid_Correlation_Id()
    {
        var ctx = new DefaultHttpContext();
        ctx.Request.Headers[CorrelationIdMiddleware.HeaderName] = "unsafe header value";
        var middleware = new CorrelationIdMiddleware(_ => Task.CompletedTask);
        await middleware.InvokeAsync(ctx, NullLogger<CorrelationIdMiddleware>.Instance);
        Assert.NotEqual("unsafe header value", ctx.TraceIdentifier);
        Assert.True(Guid.TryParseExact(ctx.TraceIdentifier, "N", out _));
    }
}
