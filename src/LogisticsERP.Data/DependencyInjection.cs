using LogisticsERP.Application.Abstractions;
using LogisticsERP.Data.Database;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore;
using LogisticsERP.Application.Security;
using LogisticsERP.Data.Security;
namespace LogisticsERP.Data;
public static class DependencyInjection
{
    public static IServiceCollection AddData(this IServiceCollection services, string connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new InvalidOperationException("ConnectionStrings:LogisticsERP must be configured through user-secrets or environment variables.");
        services.AddScoped<LogisticsERP.Application.Tenancy.IPlatformTenantAdministrationRepository,Repositories.EfPlatformTenantAdministrationRepository>();
        services.AddScoped<LogisticsERP.Application.Tenancy.ITenantRepository,Repositories.EfTenantRepository>();
        services.AddScoped<LogisticsERP.Application.Tenancy.IPlatformRepository,Repositories.EfPlatformRepository>();
        services.AddScoped<LogisticsERP.Application.Tracking.ITrackingRepository,Repositories.EfTrackingRepository>();
        services.AddSingleton<IDatabaseProbe>(new SqlServerDatabaseProbe(connectionString));
        services.AddDbContextFactory<LogisticsErpDbContext>(options=>options.UseSqlServer(connectionString));
        services.AddScoped<IAuthenticationRepository,AuthenticationRepository>();
        services.AddScoped<ISecurityRepository,SecurityRepository>();
        services.AddScoped<IUserAdministrationRepository,UserAdministrationRepository>();
        services.AddScoped<LogisticsERP.Application.Core.ICoreReadRepository,Repositories.EfCoreReadRepository>();
        services.AddSingleton<LogisticsERP.Application.Core.IGeographyWorkbookWriter,Workbooks.GeographyWorkbookWriter>();
        services.AddDataProtection();
        services.AddScoped<LogisticsERP.Application.Shipments.IActionExcelRepository,Repositories.EfActionExcelRepository>();
        services.AddScoped<LogisticsERP.Application.Shipments.IActionExcelWorkbook,Workbooks.ActionExcelWorkbook>();
        services.AddScoped<LogisticsERP.Application.Shipments.IShipmentExcelRepository,Repositories.EfShipmentExcelRepository>();
        services.AddScoped<LogisticsERP.Application.Pricing.IPricingImportRepository,Repositories.EfPricingImportRepository>();
        services.AddScoped<LogisticsERP.Application.MasterData.IMasterRepository,Repositories.EfMasterDataRepository>();
        services.AddScoped<LogisticsERP.Application.Reporting.IDetailedReportsRepository,Repositories.EfDetailedReportsRepository>();
        services.AddSingleton<LogisticsERP.Application.Reporting.IReportWorkbook,Workbooks.ReportWorkbook>();
        services.AddSingleton<LogisticsERP.Application.MasterData.IMasterWorkbook,Workbooks.MasterWorkbook>();
        services.AddSingleton<LogisticsERP.Application.MasterData.IMasterTokenProtector>(sp=>new Workbooks.MasterTokenProtector(sp.GetRequiredService<Microsoft.AspNetCore.DataProtection.IDataProtectionProvider>(),connectionString));
        services.AddScoped<LogisticsERP.Application.Core.ICoreWriteRepository>(sp => new SqlCoreWriteRepository(connectionString,sp.GetRequiredService<LogisticsERP.Application.BranchAccess.BranchAccessContext>()));
        services.AddScoped<LogisticsERP.Application.Parties.IPartyRepository>(sp => new SqlPartyRepository(connectionString,sp.GetRequiredService<LogisticsERP.Application.BranchAccess.BranchAccessContext>()));
        services.AddScoped<LogisticsERP.Application.Pricing.IPricingRepository>(sp => new SqlPricingRepository(connectionString,sp.GetRequiredService<LogisticsERP.Application.BranchAccess.BranchAccessContext>()));
        services.AddScoped<LogisticsERP.Application.Shipments.IShipmentRepository>(sp => new SqlShipmentRepository(connectionString,sp.GetRequiredService<LogisticsERP.Application.BranchAccess.BranchAccessContext>()));
        services.AddScoped<LogisticsERP.Application.Sorting.ISortingRepository>(sp => new SqlSortingRepository(connectionString,sp.GetRequiredService<LogisticsERP.Application.BranchAccess.BranchAccessContext>()));
        services.AddScoped<LogisticsERP.Application.Assignments.IAssignmentRepository>(sp => new SqlAssignmentRepository(connectionString,sp.GetRequiredService<LogisticsERP.Application.BranchAccess.BranchAccessContext>()));
        services.AddScoped<LogisticsERP.Application.Delivery.IDeliveryRepository>(sp => new SqlDeliveryRepository(connectionString,sp.GetRequiredService<LogisticsERP.Application.BranchAccess.BranchAccessContext>()));
        services.AddScoped<LogisticsERP.Application.Collections.ICashRepository>(sp => new SqlCashRepository(connectionString,sp.GetRequiredService<LogisticsERP.Application.BranchAccess.BranchAccessContext>()));
        services.AddScoped<LogisticsERP.Application.Returns.IReturnRepository>(sp => new SqlReturnRepository(connectionString,sp.GetRequiredService<LogisticsERP.Application.BranchAccess.BranchAccessContext>()));
        services.AddScoped<LogisticsERP.Application.ShippingFees.IShippingFeeRepository>(sp => new SqlShippingFeeRepository(connectionString,sp.GetRequiredService<LogisticsERP.Application.BranchAccess.BranchAccessContext>()));
        services.AddScoped<LogisticsERP.Application.Finance.IFinanceRepository>(sp => new SqlFinanceRepository(connectionString,sp.GetRequiredService<LogisticsERP.Application.BranchAccess.BranchAccessContext>()));
        services.AddScoped<LogisticsERP.Application.Reporting.IReportingRepository>(sp => new SqlReportingRepository(connectionString,sp.GetRequiredService<LogisticsERP.Application.BranchAccess.BranchAccessContext>()));
        services.AddScoped<LogisticsERP.Application.PostDeliveryReturns.IPostReturnRepository>(sp => new SqlPostReturnRepository(connectionString,sp.GetRequiredService<LogisticsERP.Application.BranchAccess.BranchAccessContext>()));
        services.AddScoped<LogisticsERP.Application.ShipmentOperations.IShipmentOperationsRepository>(sp => new SqlShipmentOperationsRepository(connectionString,sp.GetRequiredService<LogisticsERP.Application.BranchAccess.BranchAccessContext>()));
        services.AddScoped<LogisticsERP.Application.PartyAccess.IPartyAccessRepository>(sp => new SqlPartyAccessRepository(connectionString,sp.GetRequiredService<LogisticsERP.Application.BranchAccess.BranchAccessContext>()));
        services.AddScoped<LogisticsERP.Application.OperationsReporting.IOperationsReportingRepository>(sp => new SqlOperationsReportingRepository(connectionString,sp.GetRequiredService<LogisticsERP.Application.BranchAccess.BranchAccessContext>()));
        services.AddScoped<LogisticsERP.Application.BranchAccess.BranchAccessContext>();
        services.AddScoped<LogisticsERP.Application.BranchAccess.IBranchAccessRepository>(sp => new SqlBranchAccessRepository(connectionString));
        return services;
    }
}



















