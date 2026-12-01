using Microsoft.EntityFrameworkCore;
using System.Data;
using System.Text.Json;
using LogisticsERP.Application.Core;
using LogisticsERP.Application.Sorting;
using Microsoft.Data.SqlClient;
namespace LogisticsERP.Data.Database;
public sealed class SqlSortingRepository(string connectionString, LogisticsERP.Application.BranchAccess.BranchAccessContext? branchScope = null):ISortingRepository {
 const string Columns="SortingBatchID,CompanyID,BranchID,WarehouseID,BatchNo,CreatedByUserID,CreatedAt";
 static SqlCommand Cmd(SqlConnection c,string sql,params (string,object?)[] values){var q=new SqlCommand(sql,c){CommandTimeout=30};foreach(var v in values)q.Parameters.AddWithValue(v.Item1,v.Item2??DBNull.Value);return q;}
 static SortingBatchInfo Map(SqlDataReader r)=>new(r.GetInt64(0),r.GetInt64(1),r.GetInt64(2),r.GetInt64(3),r.GetString(4),r.GetInt64(5),new DateTimeOffset(DateTime.SpecifyKind(r.GetDateTime(6),DateTimeKind.Utc)));
 public async Task<SortingResult> GetSortingAsync(long company,long? id,int page,int size,CancellationToken ct){if(id is <=0||page<1||page>1000000||size<1||size>100)return new(400,Error:"Invalid sorting query");await using var dataContext = LogisticsErpDbContext.Create(connectionString); var c = (SqlConnection)dataContext.Database.GetDbConnection();await BranchSqlContext.Open(c,ct,branchScope);
  if(id is not null){await using var q=Cmd(c,$"SELECT {Columns} FROM ops.SortingBatch WHERE CompanyID=@company AND SortingBatchID=@id;SELECT bs.ShipmentID FROM ops.SortingBatchShipment bs JOIN ops.SortingBatch b ON b.SortingBatchID=bs.SortingBatchID WHERE b.CompanyID=@company AND b.SortingBatchID=@id ORDER BY bs.ShipmentID",("@company",company),("@id",id));await using var r=await q.ExecuteReaderAsync(ct);if(!await r.ReadAsync(ct))return new(404,Error:"Sorting batch not found");var batch=Map(r);await r.NextResultAsync(ct);var ids=new List<long>();while(await r.ReadAsync(ct))ids.Add(r.GetInt64(0));return new(200,new SortingBatchDetails(batch,ids));}
  await using var list=Cmd(c,$"SELECT COUNT_BIG(*) FROM ops.SortingBatch WHERE CompanyID=@company;SELECT {Columns} FROM ops.SortingBatch WHERE CompanyID=@company ORDER BY SortingBatchID DESC OFFSET @offset ROWS FETCH NEXT @size ROWS ONLY",("@company",company),("@offset",((long)page-1)*size),("@size",size));await using var reader=await list.ExecuteReaderAsync(ct);await reader.ReadAsync(ct);var total=reader.GetInt64(0);await reader.NextResultAsync(ct);var rows=new List<SortingBatchInfo>();while(await reader.ReadAsync(ct))rows.Add(Map(reader));return new(200,new PageResult<SortingBatchInfo>(rows,total,page,size));
 }
 public async Task<SortingResult> CreateSortingAsync(long company,long actor,SortingRequest req,CancellationToken ct){
  if(req.WarehouseId<=0||req.Items is null||req.Items.Length<1||req.Items.Length>100||req.Items.Any(x=>x is null||x.ShipmentId<=0)||req.Items.Select(x=>x.ShipmentId).Distinct().Count()!=req.Items.Length)return new(400,Error:"Specify 1 to 100 distinct shipments with their current ETags");
  try{await using var dataContext = LogisticsErpDbContext.Create(connectionString); var c = (SqlConnection)dataContext.Database.GetDbConnection();await BranchSqlContext.Open(c,ct,branchScope);await using var q=Cmd(c,"ops.usp_ApiSorting_Create",("@CompanyID",company),("@ActorID",actor),("@WarehouseID",req.WarehouseId),("@BatchNo","SORT-"+Guid.NewGuid().ToString("N")),("@Items",JsonSerializer.Serialize(req.Items.Select(x=>new{Id=x.ShipmentId,Version=NormalizeTag(x.ETag)}))));q.CommandType=CommandType.StoredProcedure;long? id;var accepted=new List<long>();var rejected=new List<SortingRejection>();
await using(var reader=await q.ExecuteReaderAsync(ct)){await reader.ReadAsync(ct);id=reader.IsDBNull(0)?null:reader.GetInt64(0);await reader.NextResultAsync(ct);while(await reader.ReadAsync(ct))accepted.Add(reader.GetInt64(0));await reader.NextResultAsync(ct);while(await reader.ReadAsync(ct)){var reason=reader.GetString(1);rejected.Add(new(reader.GetInt64(0),"NOT_SORTED",reason,Message(reason)));}}
SortingBatchInfo? batch=null;if(id is not null){var details=(SortingBatchDetails)(await GetSortingAsync(company,id,1,20,ct)).Value!;batch=details.Batch;}
return new(id is null?200:201,new SortingOutcome(batch,accepted,rejected));}
  catch(SqlException e)when(e.Number is >=59600 and <=59603){return new(e.Number==59600?404:e.Number==59601?400:e.Number==59603?412:409,Error:e.Message);}
 }
 static string? NormalizeTag(string? tag)=>tag is not null&&System.Text.RegularExpressions.Regex.IsMatch(tag,"^\"[0-9a-fA-F]{16}\"$")?tag[1..^1]:null;
 static string Message(string reason)=>reason switch {
 "NOT_FOUND"=>"Shipment not found or unavailable to this company.",
 "INVALID_VERSION"=>"Read shipment detail and send its quoted ETag.",
 "STALE_VERSION"=>"Shipment changed; reload its detail and review before retrying.",
 "ALREADY_SORTED"=>"Shipment has already been sorted.",
 "NOT_RECEIVED"=>"Receive this shipment into the warehouse before sorting.",
 "INVALID_STATE"=>"Shipment is not in a state eligible for sorting.",
 "WRONG_WAREHOUSE"=>"Shipment belongs to another receiving warehouse or branch.",
 "INCONSISTENT_CUSTODY"=>"Current custody does not match the selected warehouse; reconcile custody first.",
 _=>"Shipment could not be sorted."
 };}


