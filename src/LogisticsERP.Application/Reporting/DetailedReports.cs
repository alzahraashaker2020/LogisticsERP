namespace LogisticsERP.Application.Reporting;

public sealed record DetailedReportQuery(DateOnly? From=null, DateOnly? To=null, long? BranchId=null,
    long? MerchantId=null,int? GovernorateId=null,int? AreaId=null,string? HolderType=null,long? HolderId=null,
    long? AccountId=null,string? Status=null,int Page=1,int PageSize=25);
public sealed class DetailedReportRow {
    public long Id {get;init;} public string? Reference {get;init;} public DateTime? AtUtc {get;init;}
    public long? ShipmentId {get;init;} public string? TrackingNo {get;init;}
    public long? BranchId {get;init;} public long? MerchantId {get;init;}
    public int? GovernorateId {get;init;} public int? AreaId {get;init;}
    public long? AccountId {get;init;} public string? HolderType {get;init;} public long? HolderId {get;init;}
    public string? Status {get;init;} public string? Method {get;init;}
    public decimal Amount {get;init;} public decimal SecondAmount {get;init;} public decimal ThirdAmount {get;init;}
}
public sealed record DetailedReportPage(IReadOnlyList<DetailedReportRow> Items,long TotalCount,int Page,int PageSize,
    decimal TotalAmount,decimal TotalSecondAmount,decimal TotalThirdAmount,DateTime GeneratedAtUtc);
public sealed record DetailedReportResult(int Status,DetailedReportPage? Value=null,string? Error=null);
public interface IDetailedReportsRepository {
    Task<DetailedReportResult> GetDetailedReportAsync(long company,string report,DetailedReportQuery query,CancellationToken ct,bool export=false);
}
public interface IReportWorkbook {
    byte[] CreateDetailed(string title,DetailedReportPage data,DetailedReportQuery query,long company,string[] amountLabels,CancellationToken ct);
    byte[] CreateFinancial(string title,System.Text.Json.JsonElement data,long company,CancellationToken ct);
}
public sealed class FinancialReportExportService(IReportingRepository repository,IReportWorkbook workbook) {
 public async Task<(int Status,byte[]? File,string? Error)> ExportAsync(long company,string kind,long? account,DateOnly? from,DateOnly? to,CancellationToken ct){
  if(kind is not("cash" or "statement" or "reconciliation") || kind=="statement" && account is null || kind!="statement" && account is not null || kind=="reconciliation"&&(from is not null||to is not null))return(400,null,"Invalid financial export filters");
  var result=await repository.GetReportingAsync(company,kind,account,from,to,1,25,ct,true);
  if(result.Value is not System.Text.Json.JsonElement value)return(result.Status,null,result.Error);
  return(200,workbook.CreateFinancial(kind=="cash"?"ملخص النقدية":kind=="statement"?"كشف الحساب":"المطابقة المالية",value,company,ct),null);
 }
}
public sealed class DetailedReportsService(IDetailedReportsRepository repository,IReportWorkbook workbook) {
    public static readonly IReadOnlyDictionary<string,(string Title,string Permission,string[] Amounts)> Definitions =
      new Dictionary<string,(string,string,string[])> {
        ["collections"]=("تحصيل قيمة البضاعة","OPS_COLLECTIONS_READ",["المبلغ المسجل","المسلّم والمؤكد حاليًا","المتبقي للتسليم حاليًا"]),
        ["shipping-fees"]=("تحصيل رسوم الشحن","OPS_SHIPPING_FEES_READ",["الرسوم المحصلة","المسلّم والمؤكد حاليًا","المتبقي للتسليم حاليًا"]),
        ["cash-handovers"]=("العهد النقدية","OPS_CASH_HANDOVERS_READ",["المبلغ المتوقع","المبلغ المؤكد","المبلغ المقدم"]),
        ["settlements"]=("التسويات","FIN_SETTLEMENTS_READ",["الإجمالي","التعديلات","الصافي"]),
        ["payments"]=("المدفوعات","FIN_PAYMENTS_READ",["قيمة العملية","غير مستخدم","غير مستخدم"]),
        ["refunds"]=("رد مبالغ العملاء","OPS_POST_RETURNS_READ",["المبلغ المردود","غير مستخدم","غير مستخدم"]),
        ["shipping-charges"]=("توزيع رسوم الشحن","OPS_SHIPPING_FEES_READ",["الرسوم المستحقة","مستحق المندوب أو الوكيل","نصيب الشركة من الشحن"])
      };
    public Task<DetailedReportResult> GetDetailedReportAsync(long company,string report,DetailedReportQuery q,CancellationToken ct,bool export=false) {
        if(!Definitions.ContainsKey(report) || q.Page is <1 or >1000000 || q.PageSize is <1 or >100 ||
          q.BranchId is <=0 || q.MerchantId is <=0 || q.GovernorateId is <=0 || q.AreaId is <=0 || q.AccountId is <=0 || q.HolderId is <=0 ||
          q.Status is {Length:>40} || q.HolderType is not(null or "COURIER" or "AGENT" or "MERCHANT") || q.HolderId is not null && q.HolderType is null)
          return Task.FromResult(new DetailedReportResult(400,Error:"Invalid report filters"));
        var to=q.To??DateOnly.FromDateTime(DateTime.UtcNow);var from=q.From??(to.DayNumber>=29?to.AddDays(-29):DateOnly.MinValue);
        if(from>to || to.Year>=9999 || to.DayNumber-from.DayNumber>365)
          return Task.FromResult(new DetailedReportResult(400,Error:"Use a date range of at most 366 days"));
        if(report is "settlements" or "payments" && (q.BranchId is not null || q.GovernorateId is not null || q.AreaId is not null) ||
           report=="cash-handovers" && (q.MerchantId is not null || q.GovernorateId is not null || q.AreaId is not null || q.AccountId is not null) ||
           report is "collections" or "shipping-fees" or "shipping-charges" && q.AccountId is not null)
          return Task.FromResult(new DetailedReportResult(400,Error:"These filters are not applicable to this report"));
        return repository.GetDetailedReportAsync(company,report,q with {From=from,To=to},ct,export);
    }
    public byte[] CreateWorkbook(string report,DetailedReportPage data,DetailedReportQuery query,long company,CancellationToken ct) =>
        workbook.CreateDetailed(Definitions[report].Title,data,query,company,Definitions[report].Amounts,ct);
}
