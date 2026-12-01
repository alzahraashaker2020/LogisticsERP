
namespace LogisticsERP.Application.OperationsReporting;
public interface IOperationsReportingService {
 Task<OperationsReportResult> GetOperationsReportingAsync(long company, string report, OperationsReportQuery query, CancellationToken ct, bool export = false);
}
public sealed class OperationsReportingService(IOperationsReportingRepository repository):IOperationsReportingService {
 public Task<OperationsReportResult> GetOperationsReportingAsync(long company, string report, OperationsReportQuery query, CancellationToken ct, bool export = false)=>repository.GetOperationsReportingAsync(company,report,query,ct,export);
}


