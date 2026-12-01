using LogisticsERP.Application.Security;
using LogisticsERP.Api.Endpoints;
using LogisticsERP.Api.Security;
using LogisticsERP.Application;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using System.Security.Claims;
using System.IdentityModel.Tokens.Jwt;
using LogisticsERP.Api.Middleware;
using LogisticsERP.Application.Abstractions;
using LogisticsERP.Data;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Diagnostics.HealthChecks;

var builder = WebApplication.CreateBuilder(args);
builder.Logging.AddFilter("Microsoft.EntityFrameworkCore.Database.Command",LogLevel.Warning);
var cs = builder.Configuration.GetConnectionString("LogisticsERP")
    ?? throw new InvalidOperationException("Missing ConnectionStrings:LogisticsERP. Use user-secrets or ConnectionStrings__LogisticsERP.");
builder.Services.AddData(cs);
builder.Services.AddApplication();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<IAuthorizationHandler,PermissionHandler>();
var jwtConfiguration=new JwtService(builder.Configuration);
_ = jwtConfiguration.Key; // fail fast if missing or weak
builder.Services.AddSingleton<PlatformTokens>();
builder.Services.AddRateLimiter(o=>o.AddPolicy("platform-login",c=>System.Threading.RateLimiting.RateLimitPartition.GetFixedWindowLimiter(c.Connection.RemoteIpAddress?.ToString()??"unknown",_=>new(){PermitLimit=10,Window=TimeSpan.FromMinutes(1),QueueLimit=0})));
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(options=>
{
 options.MapInboundClaims=false;
 options.TokenValidationParameters=new TokenValidationParameters
 {
  ValidateIssuer=true,ValidIssuer=jwtConfiguration.Issuer,
  ValidateAudience=true,ValidAudience=jwtConfiguration.Audience,
  ValidateIssuerSigningKey=true,IssuerSigningKey=jwtConfiguration.Key,
  ValidateLifetime=true,ClockSkew=TimeSpan.FromSeconds(30),NameClaimType="username"
 };
 options.Events=new JwtBearerEvents
 {
  OnMessageReceived=c=>{if(c.Request.Path.StartsWithSegments("/api/v1/platform"))c.NoResult();return Task.CompletedTask;},
  OnTokenValidated=async context=>
  {
   var user=context.Principal;
   if(user is null||!long.TryParse(user.FindFirstValue(JwtRegisteredClaimNames.Sub),out var id)||!long.TryParse(user.FindFirstValue("company_id"),out var company)||!Guid.TryParse(user.FindFirstValue("session_id"),out var family)||family==Guid.Empty) {context.Fail("Invalid identity");return;}
   var auth=context.HttpContext.RequestServices.GetRequiredService<AuthService>();
   if(!await auth.ValidateStamp(id,company,user.FindFirstValue("security_stamp")??"",family,context.HttpContext.RequestAborted))context.Fail("Account or session revoked");
  }
 };
});
builder.Services.AddAuthentication().AddJwtBearer("Platform",options=>{
 options.MapInboundClaims=false;
 options.TokenValidationParameters=new TokenValidationParameters{ValidateIssuer=true,ValidIssuer=jwtConfiguration.Issuer,ValidateAudience=true,ValidAudience=PlatformTokens.Audience,ValidateIssuerSigningKey=true,IssuerSigningKey=new PlatformTokens(jwtConfiguration).Key,ValidateLifetime=true,ClockSkew=TimeSpan.FromSeconds(30)};
 options.Events=new JwtBearerEvents{OnTokenValidated=async c=>{if(!long.TryParse(c.Principal?.FindFirstValue("platform_sub"),out var id)||!Guid.TryParse(c.Principal?.FindFirstValue("platform_stamp"),out var stamp)||!await c.HttpContext.RequestServices.GetRequiredService<LogisticsERP.Application.Tenancy.PlatformService>().ValidateAsync(id,stamp,c.HttpContext.RequestAborted))c.Fail("Platform session revoked");}};
});
builder.Services.AddAuthorization(options=>
{
 options.AddPolicy("PLATFORM_ADMIN",p=>p.AddAuthenticationSchemes("Platform").RequireAuthenticatedUser().RequireClaim("platform_admin","true"));
 foreach(var code in new[]{"AUTH_USERS_READ","AUTH_USERS_MANAGE","AUTH_ROLES_READ","AUTH_ROLES_MANAGE","AUTH_USER_ROLES_MANAGE","AUTH_AUDIT_READ"}.Concat(CoreEndpoints.Permissions).Concat(CoreManagementEndpoints.Permissions).Concat(PartyEndpoints.Permissions).Concat(PricingEndpoints.Permissions).Concat(ShipmentEndpoints.Permissions).Concat(SortingEndpoints.Permissions).Concat(AssignmentEndpoints.Permissions).Concat(DeliveryEndpoints.Permissions).Concat(CashEndpoints.Permissions).Concat(ReturnEndpoints.Permissions).Concat(ShippingFeeEndpoints.Permissions).Concat(FinanceEndpoints.Permissions).Concat(ReportingEndpoints.Permissions).Concat(PostReturnEndpoints.Permissions).Concat(ShipmentOperationEndpoints.Permissions).Concat(PartyAccessEndpoints.Permissions).Concat(OperationsReportingEndpoints.Permissions).Concat(BranchAccessEndpoints.Permissions).Concat(TrackingEndpoints.Permissions).Concat(TenantEndpoints.Permissions).Concat(ScreenActions.Added.Select(p=>p.Code)))
  options.AddPolicy(code,policy=>policy.RequireAuthenticatedUser().AddRequirements(new PermissionRequirement(code)));
});
builder.Services.AddProblemDetails();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options=>
{
 options.OperationFilter<CoreConcurrencyOperationFilter>();
 options.OperationFilter<ApiResponseOperationFilter>();
 options.AddSecurityDefinition("Bearer",new OpenApiSecurityScheme {Name="Authorization",Type=SecuritySchemeType.Http,Scheme="bearer",BearerFormat="JWT",In=ParameterLocation.Header});
 options.AddSecurityRequirement(new OpenApiSecurityRequirement { {new OpenApiSecurityScheme {Reference=new OpenApiReference {Type=ReferenceType.SecurityScheme,Id="Bearer"}},Array.Empty<string>()} });
});
builder.Services.AddHealthChecks().AddCheck<SqlServerHealthCheck>("sqlserver", tags: ["ready"]);

var app = builder.Build();
if(args.Contains("--bootstrap-platform-admin",StringComparer.Ordinal)){
 await using var scope=app.Services.CreateAsyncScope();
 await scope.ServiceProvider.GetRequiredService<LogisticsERP.Application.Tenancy.PlatformService>().BootstrapAsync(builder.Configuration["PlatformBootstrap:Username"]??"",builder.Configuration["PlatformBootstrap:Password"]??"",CancellationToken.None);
 return;
}
if(args.Contains("--bootstrap-admin",StringComparer.Ordinal))
{
 if(!app.Environment.IsDevelopment())throw new InvalidOperationException("Bootstrap only permitted in Development");
 await AdminBootstrap.RunAsync(app.Services);
 return;
}
app.UseMiddleware<CorrelationIdMiddleware>();
app.UseMiddleware<ApiResponseMiddleware>();
app.UseExceptionHandler(errorApp => errorApp.Run(async context =>
{
    var logger = context.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("UnhandledException");
    var error = context.Features.Get<IExceptionHandlerFeature>()?.Error;
    if (error is BadHttpRequestException badRequest)
    {
        context.Response.StatusCode = badRequest.StatusCode;
        await Results.Problem(statusCode: badRequest.StatusCode, title: "Invalid request", extensions:
            new Dictionary<string, object?> { ["correlationId"] = context.TraceIdentifier }).ExecuteAsync(context);
        return;
    }
    logger.LogError(error, "Unhandled request error, correlation={CorrelationId}", context.TraceIdentifier);
    context.Response.StatusCode = StatusCodes.Status500InternalServerError;
    await Results.Problem(statusCode: 500, title: "Unexpected server error", extensions:
        new Dictionary<string, object?> { ["correlationId"] = context.TraceIdentifier }).ExecuteAsync(context);
}));
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}
app.UseRateLimiter();
app.UseAuthentication();
app.UseMiddleware<PartyAccessMiddleware>();
app.UseMiddleware<BranchAccessMiddleware>();
app.UseAuthorization();
app.UseMiddleware<ScreenActionMiddleware>();
app.MapAuth();
app.MapUserAdministration();
app.MapCore();
app.MapCoreManagement();
app.MapMasterData();
app.MapParties();
app.MapPricing();
app.MapPricingImport();
app.MapShipmentExcel();
app.MapActionExcel();
app.MapShipments();
app.MapSorting();
app.MapAssignments();
app.MapDelivery();
app.MapCash();
app.MapReturns();
app.MapShippingFees();
app.MapFinance();
app.MapReporting();
app.MapDetailedReports();
app.MapOperationsReporting();
app.MapPostReturns();
app.MapShipmentOperations();
app.MapPartyAccess();
app.MapTracking();
app.MapTenants();
app.MapPlatformTenantAdministration();
app.MapGet("/", () => Results.Redirect("/health/live")).ExcludeFromDescription();
app.MapGet("/api/v1/system/info", (IHostEnvironment env) => Results.Ok(new
{
    name = "Logistics ERP API", version = "2.0.0-auth", environment = env.EnvironmentName
})).WithName("SystemInfo").WithTags("System");
app.MapGet("/api/v1/system/database-readiness", async (IDatabaseProbe probe, CancellationToken ct) =>
{
    try
    {
        var result = await probe.CheckReadinessAsync(ct);
        return result.Ready ? Results.Ok(result) : Results.Json(result, statusCode: 503);
    }
    catch (Exception ex) when (ex is Microsoft.Data.SqlClient.SqlException or InvalidOperationException)
    {
        return Results.Problem(statusCode: 503, title: "Database unavailable");
    }
}).WithName("DatabaseReadiness").WithTags("System").RequireAuthorization("SYSTEM_DIAGNOSTICS_READ");
app.MapHealthChecks("/health/live", new() { Predicate = _ => false });
app.MapHealthChecks("/health/ready", new() { Predicate = registration => registration.Tags.Contains("ready") });
app.MapBranchAccess();
app.Run();
public partial class Program { }

internal sealed class SqlServerHealthCheck(IDatabaseProbe probe) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
        => await probe.CanConnectAsync(cancellationToken)
            ? HealthCheckResult.Healthy("SQL Server reachable")
            : HealthCheckResult.Unhealthy("SQL Server unavailable");
}





















