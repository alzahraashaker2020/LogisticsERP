using LogisticsERP.Application.Finance;
namespace LogisticsERP.Application.Reporting;
public interface IReportingService {
 Task<FinanceResult> GetReportingAsync(long company,string report,long? account,DateOnly? from,DateOnly? to,int page,int pageSize,CancellationToken ct);
}
public sealed class ReportingService(IReportingRepository repository):IReportingService {
 public Task<FinanceResult> GetReportingAsync(long company,string report,long? account,DateOnly? from,DateOnly? to,int page,int pageSize,CancellationToken ct)=>repository.GetReportingAsync(company,report,account,from,to,page,pageSize,ct);
}


