using LogisticsERP.Application.Finance;
namespace LogisticsERP.Application.Reporting;
public interface IReportingRepository {
 Task<FinanceResult> GetReportingAsync(long company,string report,long? account,DateOnly? from,DateOnly? to,int page,int pageSize,CancellationToken ct,bool export=false);
}

