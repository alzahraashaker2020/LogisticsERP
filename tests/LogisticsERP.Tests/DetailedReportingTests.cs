using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ClosedXML.Excel;
using LogisticsERP.Application.Reporting;
using LogisticsERP.Application.Collections;
using LogisticsERP.Data.Workbooks;
using Xunit;
namespace LogisticsERP.Tests;
public sealed partial class AdvancedAuthIntegrationTests {
 static string[] DetailedReportCodes=>DetailedReportsService.Definitions.Values.Select(x=>x.Permission).Concat(["OPS_REPORTS_READ","FIN_REPORTS_READ","FIN_RECONCILIATION_READ"]).Distinct().ToArray();
 async Task<DetailedReportPage> DetailReport(string path,string token){using var r=await Send(HttpMethod.Get,"/api/v1/reports/details/"+path,token:token);Assert.Equal(HttpStatusCode.OK,r.StatusCode);return(await r.Content.ReadFromJsonAsync<DetailedReportPage>())!;}
 [AuthIntegrationFact] public async Task DetailedReporting_All_Seven_Empty_Reports_And_Exports_Are_Valid(){
  await Init();var company=await Company();var token=(await Login(await NewUser(company,DetailedReportCodes))).AccessToken;
  foreach(var name in DetailedReportsService.Definitions.Keys){var result=await DetailReport(name,token);Assert.Equal(0,result.TotalCount);Assert.Equal(0,result.TotalAmount);Assert.Empty(result.Items);
   using var r=await Send(HttpMethod.Get,"/api/v1/reports/details/"+name+"/export",token:token);Assert.Equal(HttpStatusCode.OK,r.StatusCode);Assert.Equal("no-store",r.Headers.CacheControl!.ToString());using var workbook=new XLWorkbook(new MemoryStream(await r.Content.ReadAsByteArrayAsync()));Assert.Equal(2,workbook.Worksheets.Count);Assert.Equal("الرقم",workbook.Worksheet("التقرير").Cell(1,1).GetString());}
  foreach(var name in new[]{"cash","reconciliation"}){using var export=await Send(HttpMethod.Get,"/api/v1/finance/report-exports/"+name,token:token);Assert.Equal(HttpStatusCode.OK,export.StatusCode);using var workbook=new XLWorkbook(new MemoryStream(await export.Content.ReadAsByteArrayAsync()));Assert.True(workbook.Worksheets.Count>0);}
 }
 [AuthIntegrationFact] public async Task DetailedReporting_Collection_Totals_Page_And_Confirmed_Handover_Are_Consistent(){
  var f=await CashFixture();using var c1=await CollectCash(f,CollectBody(f,80));var first=(await c1.Content.ReadFromJsonAsync<CollectionInfo>())!;
  using var c2=await CollectCash(f,CollectBody(f,120),c1.Headers.ETag!.ToString());var second=(await c2.Content.ReadFromJsonAsync<CollectionInfo>())!;
  var token=(await Login(await NewUser(f.Company,DetailedReportCodes))).AccessToken;
  var before=await DetailReport("collections?pageSize=1",token);Assert.Equal(2,before.TotalCount);Assert.Single(before.Items);Assert.Equal(200,before.TotalAmount);Assert.Equal(200,before.TotalThirdAmount);
  using var created=await CreateHandover(f,HandoverBody(f,new(first.Id,80),new(second.Id,120)));var handover=(await created.Content.ReadFromJsonAsync<HandoverDetails>())!;
  using var submitted=await SubmitHandover(handover.Handover.Id,f.Token,created.Headers.ETag!.ToString());using var confirmed=await ConfirmHandover(handover.Handover.Id,f.Token,submitted.Headers.ETag!.ToString());Assert.Equal(HttpStatusCode.OK,confirmed.StatusCode);
  var after=await DetailReport("collections",token);Assert.Equal(200,after.TotalSecondAmount);Assert.Equal(0,after.TotalThirdAmount);Assert.Equal(200,Assert.Single((await DetailReport("cash-handovers?status=CONFIRMED",token)).Items).SecondAmount);
  using var export=await Send(HttpMethod.Get,"/api/v1/reports/details/collections/export?pageSize=1",token:token);Assert.Equal(HttpStatusCode.OK,export.StatusCode);using var workbook=new XLWorkbook(new MemoryStream(await export.Content.ReadAsByteArrayAsync()));Assert.Equal(3,workbook.Worksheet("التقرير").LastRowUsed()!.RowNumber());
 }
 [AuthIntegrationFact] public async Task DetailedReporting_Foreign_Company_And_Scope_Are_Not_Disclosed(){
  var f=await CashFixture();using var collection=await CollectCash(f);Assert.Equal(HttpStatusCode.Created,collection.StatusCode);
  var other=(await Login(await NewUser(await Company(),DetailedReportCodes))).AccessToken;Assert.Empty((await DetailReport("collections",other)).Items);
  using var foreign=await Send(HttpMethod.Get,"/api/v1/reports/details/collections?branchId="+f.Branch,token:other);Assert.Equal(HttpStatusCode.NotFound,foreign.StatusCode);
  var denied=(await Login(await NewUser(f.Company,"OPS_REPORTS_READ"))).AccessToken;using var noPermission=await Send(HttpMethod.Get,"/api/v1/reports/details/collections/export",token:denied);Assert.Equal(HttpStatusCode.Forbidden,noPermission.StatusCode);
 }
 [AuthIntegrationFact] public async Task DetailedReporting_UTC_Dates_And_Invalid_Filters_Are_Handled(){
  var f=await CashFixture();using var collection=await CollectCash(f);var item=(await collection.Content.ReadFromJsonAsync<CollectionInfo>())!;var token=(await Login(await NewUser(f.Company,DetailedReportCodes))).AccessToken;
  await Scalar("UPDATE ops.CollectionTransaction SET CollectionAt='2026-01-10T23:59:59' WHERE CollectionID=@id",("@id",item.Id));
  Assert.Equal(1,(await DetailReport("collections?from=2026-01-10&to=2026-01-10",token)).TotalCount);Assert.Equal(0,(await DetailReport("collections?from=2026-01-11&to=2026-01-11",token)).TotalCount);
  Assert.Equal(0,(await DetailReport("collections?to=0001-01-01",token)).TotalCount);
  foreach(var query in new[]{"from=2026-02-01&to=2026-01-01","pageSize=101","holderId=1","from=2020-01-01&to=2026-01-01","to=9999-12-31"}){using var bad=await Send(HttpMethod.Get,"/api/v1/reports/details/collections?"+query,token:token);Assert.Equal(HttpStatusCode.BadRequest,bad.StatusCode);}
  using var unsupported=await Send(HttpMethod.Get,"/api/v1/reports/details/payments?branchId="+f.Branch,token:token);Assert.Equal(HttpStatusCode.BadRequest,unsupported.StatusCode);
 }
 [AuthIntegrationFact] public async Task DetailedReporting_Company_Financial_Reports_Deny_Branch_Staff(){
  var f=await CashFixture();var employee=await NewUser(f.Company,DetailedReportCodes);
  await Scalar("UPDATE rp SET IsActive=0 FROM sec.RolePermission rp JOIN sec.Permission p ON p.PermissionID=rp.PermissionID WHERE rp.RoleID=@r AND p.PermissionCode='BRANCH_ALL_ACCESS'",("@r",employee.Role));
  var admin=(await Login(await NewUser(f.Company,"AUTH_USER_BRANCH_MANAGE"))).AccessToken;using var bind=await Send(HttpMethod.Post,$"/api/v1/branch-access/users/{employee.Id}",new{branchId=f.Branch},admin);Assert.Equal(HttpStatusCode.OK,bind.StatusCode);
  var token=(await Login(employee)).AccessToken;Assert.Equal(0,(await DetailReport("collections",token)).TotalCount);
  foreach(var name in new[]{"settlements","payments","refunds"}){using var report=await Send(HttpMethod.Get,"/api/v1/reports/details/"+name,token:token);Assert.Equal(HttpStatusCode.Forbidden,report.StatusCode);using var export=await Send(HttpMethod.Get,"/api/v1/reports/details/"+name+"/export",token:token);Assert.Equal(HttpStatusCode.Forbidden,export.StatusCode);}
 }
}
public sealed class ReportWorkbookTests {
 [Fact] public void Report_Exports_Keep_Text_Literal_Money_Numeric_And_Require_All_Rows(){
  var writer=new ReportWorkbook();var row=new DetailedReportRow {Id=1,Reference="=WEBSERVICE(\"https://example.invalid\")",TrackingNo="00123",Amount=12.5m};var page=new DetailedReportPage([row],1,1,1,12.5m,0,0,DateTime.UtcNow);
  var bytes=writer.CreateDetailed("Test",page,new(),1,["Amount","Second","Third"],default);using var workbook=new XLWorkbook(new MemoryStream(bytes));var sheet=workbook.Worksheet("التقرير");Assert.False(sheet.Cell(2,2).HasFormula);Assert.Equal("00123",sheet.Cell(2,5).GetString());Assert.Equal(XLDataType.Number,sheet.Cell(2,15).DataType);Assert.Equal(12.5m,sheet.Cell(2,15).GetValue<decimal>());
  Assert.Throws<InvalidOperationException>(()=>writer.CreateDetailed("Test",page with{TotalCount=2},new(),1,["A","B","C"],default));
 }
}
