using Microsoft.EntityFrameworkCore;
using System.Data;
using System.Text.Json;
using LogisticsERP.Application.Finance;
using LogisticsERP.Application.Reporting;
using Microsoft.Data.SqlClient;
namespace LogisticsERP.Data.Database;
public sealed class SqlReportingRepository(string connectionString, LogisticsERP.Application.BranchAccess.BranchAccessContext? branchScope = null):IReportingRepository {
 public async Task<FinanceResult> GetReportingAsync(long company,string report,long? account,DateOnly? from,DateOnly? to,int page,int pageSize,CancellationToken ct,bool export=false){
 if(account<=0||page<1||page>1000000||pageSize<1||pageSize>100)return new(400,Error:"Invalid ID or paging");
 if(export){page=1;pageSize=10001;}
 var end=to??DateOnly.FromDateTime(DateTime.UtcNow);var start=from??end.AddDays(end.DayNumber>=29?-29:0);
 if(start>end||end.Year>=9999)return new(400,Error:"Invalid date range");
 await using var dataContext = LogisticsErpDbContext.Create(connectionString); var c = (SqlConnection)dataContext.Database.GetDbConnection();await BranchSqlContext.Open(c,ct,branchScope);
 await using var q=new SqlCommand("ops.usp_ApiFinancialReport",c){CommandType=CommandType.StoredProcedure,CommandTimeout=60};
 q.Parameters.AddWithValue("@CompanyID",company);q.Parameters.AddWithValue("@Report",report);q.Parameters.AddWithValue("@AccountID",(object?)account??DBNull.Value);q.Parameters.AddWithValue("@Page",page);q.Parameters.AddWithValue("@PageSize",pageSize);
 q.Parameters.Add("@From",SqlDbType.Date).Value=start.ToDateTime(TimeOnly.MinValue);q.Parameters.Add("@To",SqlDbType.Date).Value=end.ToDateTime(TimeOnly.MinValue);
 await using var r=await q.ExecuteReaderAsync(ct);if(!await r.ReadAsync(ct))return new(404,Error:"Account not found");var result=JsonSerializer.Deserialize<JsonElement>(r.GetString(0));if(export&&result.TryGetProperty("totalCount",out var count)&&count.GetInt64()>10000)return new(413,Error:"Narrow filters to at most 10000 rows");return new(200,result);
 }
}

