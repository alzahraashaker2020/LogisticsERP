using Microsoft.EntityFrameworkCore;
using System.Data;
using System.Text.Json;
using LogisticsERP.Application.ShipmentOperations;
using Microsoft.Data.SqlClient;
namespace LogisticsERP.Data.Database;
public sealed class SqlShipmentOperationsRepository(string connectionString, LogisticsERP.Application.BranchAccess.BranchAccessContext? branchScope = null):IShipmentOperationsRepository {
 static SqlCommand Cmd(SqlConnection c,string name,params(string,object?)[] args){var q=new SqlCommand(name,c){CommandType=CommandType.StoredProcedure,CommandTimeout=30};foreach(var a in args){if(a.Item2 is DateTime date){var p=q.Parameters.Add(a.Item1,SqlDbType.DateTime2);p.Scale=7;p.Value=date;}else q.Parameters.AddWithValue(a.Item1,a.Item2??DBNull.Value);}return q;}
 static bool Valid(string? text,int length)=>!string.IsNullOrWhiteSpace(text)&&text.Trim().Length<=length;
 public async Task<ShipmentOperationResult> MutateShipmentOperationsAsync(long company,long actor,long shipment,ShipmentCancelRequest? cancel,ShipmentContactRequest? contact,string? tag,CancellationToken ct){
 if(shipment<=0||(cancel is null)==(contact is null)||!Valid(cancel?.Reason??contact?.Reason,1000)||contact is not null&&(!Valid(contact.CustomerName,200)||!Valid(contact.CustomerMobile,30)||!Valid(contact.CustomerAddress,500)))return new(400,Error:"Valid fields and change reason are required");
 if(string.IsNullOrWhiteSpace(tag))return new(428,Error:"Shipment If-Match required");if(!System.Text.RegularExpressions.Regex.IsMatch(tag,"^\"[0-9a-fA-F]{16}\"$"))return new(400,Error:"Invalid shipment ETag");
 try{await using var dataContext = LogisticsErpDbContext.Create(connectionString); var c = (SqlConnection)dataContext.Database.GetDbConnection();await BranchSqlContext.Open(c,ct,branchScope);await using var q=Cmd(c,"ops.usp_ApiShipment_Operation",("@CompanyID",company),("@ActorID",actor),("@ShipmentID",shipment),("@ExpectedVersion",Convert.FromHexString(tag[1..^1])),("@Action",cancel is not null?"CANCEL":"CONTACT"),("@Reason",(cancel?.Reason??contact!.Reason).Trim()),("@CustomerName",contact?.CustomerName.Trim()),("@CustomerMobile",contact?.CustomerMobile.Trim()),("@CustomerAddress",contact?.CustomerAddress.Trim()));await using var r=await q.ExecuteReaderAsync(ct);await r.ReadAsync(ct);return new(200,JsonSerializer.Deserialize<JsonElement>(r.GetString(0)),Tag:"\""+Convert.ToHexString((byte[])r[1])+"\"");}catch(SqlException e)when(e.Number is >=60500 and <=60503){return new((e.Number%10) switch{0=>404,1=>400,3=>412,_=>409},Error:e.Message);}
 }
 public async Task<ShipmentOperationResult> ScheduleShipmentOperationsAsync(long company,int page,int pageSize,DateTimeOffset? dueBefore,CancellationToken ct){if(page<1||pageSize is <1 or >100)return new(400,Error:"Invalid paging");await using var dataContext = LogisticsErpDbContext.Create(connectionString); var c = (SqlConnection)dataContext.Database.GetDbConnection();await BranchSqlContext.Open(c,ct,branchScope);await using var q=Cmd(c,"ops.usp_ApiDeliverySchedule_Read",("@CompanyID",company),("@Page",page),("@PageSize",pageSize),("@DueBefore",dueBefore?.UtcDateTime));await using var r=await q.ExecuteReaderAsync(ct);await r.ReadAsync(ct);return new(200,JsonSerializer.Deserialize<JsonElement>(r.GetString(0)));}
}


