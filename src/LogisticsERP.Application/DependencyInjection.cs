using Microsoft.Extensions.DependencyInjection;
namespace LogisticsERP.Application;
public static class DependencyInjection {
 public static IServiceCollection AddApplication(this IServiceCollection services) {
 services.AddScoped<Security.AdministrationActorContext>();
 services.AddScoped<Tenancy.PlatformTenantAdministrationService>();
 services.AddScoped<Tenancy.TenantService>();
 services.AddScoped<Tenancy.PlatformService>();
 services.AddScoped<Tracking.TrackingService>();
 services.AddScoped<Reporting.DetailedReportsService>();
 services.AddScoped<Security.UserAdministrationService>();
 services.AddScoped<Reporting.FinancialReportExportService>();
 services.AddScoped<LogisticsERP.Application.Core.GeographyExportService>();
 services.AddScoped<LogisticsERP.Application.MasterData.MasterDataService>();
 services.AddScoped<LogisticsERP.Application.Assignments.IAssignmentService,LogisticsERP.Application.Assignments.AssignmentService>();
 services.AddScoped<LogisticsERP.Application.BranchAccess.IBranchAccessService,LogisticsERP.Application.BranchAccess.BranchAccessService>();
 services.AddScoped<LogisticsERP.Application.Collections.ICashService,LogisticsERP.Application.Collections.CashService>();
 services.AddScoped<LogisticsERP.Application.Core.ICoreReadService,LogisticsERP.Application.Core.CoreReadService>();
 services.AddScoped<LogisticsERP.Application.Core.ICoreWriteService,LogisticsERP.Application.Core.CoreWriteService>();
 services.AddScoped<LogisticsERP.Application.Delivery.IDeliveryService,LogisticsERP.Application.Delivery.DeliveryService>();
 services.AddScoped<LogisticsERP.Application.Finance.IFinanceService,LogisticsERP.Application.Finance.FinanceService>();
 services.AddScoped<LogisticsERP.Application.OperationsReporting.IOperationsReportingService,LogisticsERP.Application.OperationsReporting.OperationsReportingService>();
 services.AddScoped<LogisticsERP.Application.Parties.IPartyService,LogisticsERP.Application.Parties.PartyService>();
 services.AddScoped<LogisticsERP.Application.PartyAccess.IPartyAccessService,LogisticsERP.Application.PartyAccess.PartyAccessService>();
 services.AddScoped<LogisticsERP.Application.PostDeliveryReturns.IPostReturnService,LogisticsERP.Application.PostDeliveryReturns.PostReturnService>();
 services.AddScoped<LogisticsERP.Application.Pricing.IPricingService,LogisticsERP.Application.Pricing.PricingService>();
 services.AddScoped<LogisticsERP.Application.Reporting.IReportingService,LogisticsERP.Application.Reporting.ReportingService>();
 services.AddScoped<LogisticsERP.Application.Returns.IReturnService,LogisticsERP.Application.Returns.ReturnService>();
 services.AddScoped<LogisticsERP.Application.ShipmentOperations.IShipmentOperationsService,LogisticsERP.Application.ShipmentOperations.ShipmentOperationsService>();
 services.AddScoped<LogisticsERP.Application.Shipments.IShipmentService,LogisticsERP.Application.Shipments.ShipmentService>();
 services.AddScoped<LogisticsERP.Application.ShippingFees.IShippingFeeService,LogisticsERP.Application.ShippingFees.ShippingFeeService>();
 services.AddScoped<LogisticsERP.Application.Sorting.ISortingService,LogisticsERP.Application.Sorting.SortingService>();
 services.AddScoped<LogisticsERP.Application.Pricing.PricingImportService>(); services.AddScoped<LogisticsERP.Application.Shipments.ShipmentExcelService>(); services.AddScoped<LogisticsERP.Application.Shipments.ShipmentExcelAccess>(); services.AddScoped<LogisticsERP.Application.Shipments.ActionExcelService>(); services.AddScoped<Security.AuthService>(); services.AddScoped<Security.SecurityService>(); services.AddSingleton<Security.JwtService>();return services;
 }
}





