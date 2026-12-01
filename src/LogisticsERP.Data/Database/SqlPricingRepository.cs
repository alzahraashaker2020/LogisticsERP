using Microsoft.EntityFrameworkCore;
using System.Data;
using System.Text.Json;
using LogisticsERP.Application.Core;
using LogisticsERP.Application.Pricing;
using Microsoft.Data.SqlClient;
namespace LogisticsERP.Data.Database;
public sealed class SqlPricingRepository(string connectionString, LogisticsERP.Application.BranchAccess.BranchAccessContext? branchScope = null):IPricingRepository {
 static string Name(PriceKind k)=>k switch {PriceKind.Merchant=>"Merchant",PriceKind.Agent=>"Agent",PriceKind.Courier=>"Courier",_=>throw new ArgumentOutOfRangeException(nameof(k))};
 static string Owner(PriceKind k)=>k==PriceKind.Courier?"CompanyID":Name(k)+"ID";
 static string Fee(PriceKind k)=>k switch{PriceKind.Merchant=>"ShippingFee",PriceKind.Agent=>"AgentFee",_=>"CourierFee"};
 static SqlCommand Cmd(SqlConnection c,SqlTransaction? t,string sql,params (string,object?)[] args){var q=new SqlCommand(sql,c,t){CommandTimeout=20};foreach(var a in args)q.Parameters.AddWithValue(a.Item1,a.Item2??DBNull.Value);return q;}
 static async Task<object?> Scalar(SqlConnection c,SqlTransaction? t,string sql,CancellationToken ct,params (string,object?)[] a){await using var q=Cmd(c,t,sql,a);return await q.ExecuteScalarAsync(ct);}
 static PriceResult Fail(int s,string e)=>new(s,Error:e);
 static string Tag(PriceInfo p)=>"\""+p.RowVersion+"\"";
 static DateTime Utc(DateTimeOffset v){var d=v.UtcDateTime;return new DateTime(d.Ticks-d.Ticks%TimeSpan.TicksPerSecond,DateTimeKind.Utc);}
 static string Cols(PriceKind k)=>$"{Name(k)}PriceID,{Owner(k)},GovernorateID,AreaID,{Fee(k)},EffectiveFrom,EffectiveTo,VersionNo,IsActive,RowVersion";
 static PriceInfo Map(SqlDataReader r)=>new(r.GetInt64(0),r.GetInt64(1),r.GetInt32(2),r.GetInt32(3),r.GetDecimal(4),new DateTimeOffset(DateTime.SpecifyKind(r.GetDateTime(5),DateTimeKind.Utc)),r.IsDBNull(6)?null:new DateTimeOffset(DateTime.SpecifyKind(r.GetDateTime(6),DateTimeKind.Utc)),r.GetInt32(7),r.GetBoolean(8),Convert.ToHexString((byte[])r[9]));
 static async Task<PriceInfo?> Row(SqlConnection c,SqlTransaction? tx,PriceKind k,long owner,long id,CancellationToken ct){await using var q=Cmd(c,tx,$"SELECT {Cols(k)} FROM price.{Name(k)}Price WHERE {Owner(k)}=@owner AND {Name(k)}PriceID=@id",("@owner",owner),("@id",id));await using var r=await q.ExecuteReaderAsync(ct);return await r.ReadAsync(ct)?Map(r):null;}
 static async Task<object?> Owned(SqlConnection c,SqlTransaction? tx,PriceKind k,long company,long owner,CancellationToken ct)=>await Scalar(c,tx,k==PriceKind.Courier?"SELECT IsActive FROM core.Company WHERE CompanyID=@company AND CompanyID=@owner":$"SELECT IsActive FROM party.{Name(k)} WHERE CompanyID=@company AND {Owner(k)}=@owner",ct,("@company",company),("@owner",owner));
 static async Task Audit(SqlConnection c,SqlTransaction tx,long company,long actor,PriceKind k,PriceInfo? old,PriceInfo value,string action,CancellationToken ct)=>await Scalar(c,tx,"INSERT admin.AuditLog(CompanyID,UserID,EntityType,EntityID,ActionCode,OldValueJson,NewValueJson) VALUES(@company,@actor,@entity,@id,@action,@old,@new)",ct,("@company",company),("@actor",actor),("@entity","price."+Name(k)+"Price"),("@id",value.Id.ToString(System.Globalization.CultureInfo.InvariantCulture)),("@action",action),("@old",old is null?null:JsonSerializer.Serialize(old)),("@new",JsonSerializer.Serialize(value)));
 public async Task<PriceResult> GetPricingAsync(PriceKind k,long company,long owner,long? id,int page,int size,int? area,DateTimeOffset? at,CancellationToken ct){
  if(owner<=0||id is <=0||page<1||page>1000000||size<1||size>100||area is <=0||(at is not null&&area is null))return Fail(400,"Invalid pricing query");
  await using var dataContext = LogisticsErpDbContext.Create(connectionString); var c = (SqlConnection)dataContext.Database.GetDbConnection();await BranchSqlContext.Open(c,ct,branchScope);if(await Owned(c,null,k,company,owner,ct) is null)return Fail(404,"Owner not found");
  if(id is not null){var v=await Row(c,null,k,owner,id.Value,ct);return v is null?Fail(404,"Price not found"):new(200,v,Tag:Tag(v));}
  var where=$"{Owner(k)}=@owner AND (@area IS NULL OR AreaID=@area)";
  if(at is not null){where+=" AND IsActive=1 AND EffectiveFrom<=@at AND (EffectiveTo IS NULL OR @at<EffectiveTo)";await using var q=Cmd(c,null,$"SELECT {Cols(k)} FROM price.{Name(k)}Price WHERE {where} ORDER BY VersionNo DESC",("@owner",owner),("@area",area),("@at",Utc(at.Value)));await using var r=await q.ExecuteReaderAsync(ct);if(!await r.ReadAsync(ct))return Fail(404,"No applicable price");var p=Map(r);if(await r.ReadAsync(ct))return Fail(409,"Ambiguous legacy price periods");return new(200,p,Tag:Tag(p));}
  await using var query=Cmd(c,null,$"SELECT COUNT_BIG(*) FROM price.{Name(k)}Price WHERE {where};SELECT {Cols(k)} FROM price.{Name(k)}Price WHERE {where} ORDER BY {Name(k)}PriceID DESC OFFSET @offset ROWS FETCH NEXT @size ROWS ONLY",("@owner",owner),("@area",area),("@offset",((long)page-1)*size),("@size",size));await using var reader=await query.ExecuteReaderAsync(ct);await reader.ReadAsync(ct);var total=reader.GetInt64(0);await reader.NextResultAsync(ct);var list=new List<PriceInfo>();while(await reader.ReadAsync(ct))list.Add(Map(reader));return new(200,new PageResult<PriceInfo>(list,total,page,size));
 }
 public async Task<PriceResult> CreatePricingAsync(PriceKind k,long company,long actor,long owner,PriceRequest req,CancellationToken ct){
  var from=Utc(req.EffectiveFrom);DateTime? to=req.EffectiveTo is null?null:Utc(req.EffectiveTo.Value);
  if(owner<=0||req.GovernorateId<=0||req.AreaId<=0||req.Fee<0||req.Fee>9999999999999999.99m||decimal.Round(req.Fee,2)!=req.Fee||to<=from)return Fail(400,"Invalid fee, area or period");
  await using var dataContext = LogisticsErpDbContext.Create(connectionString); var c = (SqlConnection)dataContext.Database.GetDbConnection();await BranchSqlContext.Open(c,ct,branchScope);await using var tx=(SqlTransaction)await c.BeginTransactionAsync(ct);
  var enabled=await Scalar(c,tx,"SELECT IsActive FROM core.Company WITH(UPDLOCK,HOLDLOCK) WHERE CompanyID=@company",ct,("@company",company));var parent=await Owned(c,tx,k,company,owner,ct);if(parent is null)return Fail(404,"Owner not found");if(enabled is not true||parent is not true)return Fail(409,"Company or owner is inactive");
  var geo=await Scalar(c,tx,"SELECT CAST(CASE WHEN a.IsActive=1 AND g.IsActive=1 THEN 1 ELSE 0 END AS bit) FROM core.Area a JOIN core.Governorate g ON g.GovernorateID=a.GovernorateID WHERE a.AreaID=@area AND a.GovernorateID=@gov",ct,("@area",req.AreaId),("@gov",req.GovernorateId));if(geo is null)return Fail(400,"Area/governorate mismatch");if(geo is not true)return Fail(409,"Geography is inactive");
  var table="price."+Name(k)+"Price";
  if(req.ReplacePriceId is not null){
   if(string.IsNullOrWhiteSpace(req.ReplaceETag))return Fail(428,"Replacement requires predecessor ETag");var previous=await Row(c,tx,k,owner,req.ReplacePriceId.Value,ct);if(previous is null)return Fail(404,"Previous price not found");if(Tag(previous)!=req.ReplaceETag)return Fail(412,"Previous price changed; reload");
   if(previous.AreaId!=req.AreaId||previous.GovernorateId!=req.GovernorateId||!previous.IsActive||previous.EffectiveTo is not null)return Fail(409,"Replacement requires an active open-ended price in the same area");if(from<=previous.EffectiveFrom.UtcDateTime||from<DateTime.UtcNow)return Fail(400,"Replacement cannot close a past period");
   await using var close=Cmd(c,tx,$"UPDATE {table} SET EffectiveTo=@end WHERE {Name(k)}PriceID=@id AND RowVersion=@version",("@end",from),("@id",previous.Id),("@version",Convert.FromHexString(previous.RowVersion)));if(await close.ExecuteNonQueryAsync(ct)!=1)return Fail(412,"Previous price changed; reload");var closed=(await Row(c,tx,k,owner,previous.Id,ct))!;await Audit(c,tx,company,actor,k,previous,closed,"CLOSE_FOR_REPLACEMENT",ct);
  }
  var overlap=await Scalar(c,tx,$"SELECT COUNT_BIG(*) FROM {table} WITH(UPDLOCK,HOLDLOCK) WHERE {Owner(k)}=@owner AND AreaID=@area AND GovernorateID=@gov AND IsActive=1 AND (@end IS NULL OR EffectiveFrom<@end) AND (EffectiveTo IS NULL OR EffectiveTo>@start)",ct,("@owner",owner),("@area",req.AreaId),("@gov",req.GovernorateId),("@start",from),("@end",to));if(Convert.ToInt64(overlap)>0)return Fail(409,"Active price periods overlap");
  var id=Convert.ToInt64(await Scalar(c,tx,$"DECLARE @v int=(SELECT ISNULL(MAX(VersionNo),0)+1 FROM {table} WHERE {Owner(k)}=@owner AND AreaID=@area AND GovernorateID=@gov); DECLARE @ids TABLE(ID bigint);INSERT {table}({Owner(k)},GovernorateID,AreaID,{Fee(k)},EffectiveFrom,EffectiveTo,VersionNo) OUTPUT INSERTED.{Name(k)}PriceID INTO @ids VALUES(@owner,@gov,@area,@fee,@start,@end,@v);SELECT ID FROM @ids",ct,("@owner",owner),("@gov",req.GovernorateId),("@area",req.AreaId),("@fee",req.Fee),("@start",from),("@end",to)));
  var value=(await Row(c,tx,k,owner,id,ct))!;await Audit(c,tx,company,actor,k,null,value,"CREATE_VERSION",ct);await tx.CommitAsync(ct);return new(201,value,Tag:Tag(value));
 }
 public async Task<PriceResult> ClosePricingAsync(PriceKind k,long company,long actor,long owner,long id,PriceCloseRequest req,string? tag,CancellationToken ct){
  if(string.IsNullOrWhiteSpace(tag))return Fail(428,"If-Match is required");if(id<=0||owner<=0)return Fail(400,"Invalid ID");
  await using var dataContext = LogisticsErpDbContext.Create(connectionString); var c = (SqlConnection)dataContext.Database.GetDbConnection();await BranchSqlContext.Open(c,ct,branchScope);await using var tx=(SqlTransaction)await c.BeginTransactionAsync(ct);await Scalar(c,tx,"SELECT CompanyID FROM core.Company WITH(UPDLOCK,HOLDLOCK) WHERE CompanyID=@company",ct,("@company",company));if(await Owned(c,tx,k,company,owner,ct) is null)return Fail(404,"Owner not found");var old=await Row(c,tx,k,owner,id,ct);if(old is null)return Fail(404,"Price not found");if(Tag(old)!=tag)return Fail(412,"Price changed; reload");var end=Utc(req.EffectiveTo);
  if(end<=old.EffectiveFrom.UtcDateTime||end<DateTime.UtcNow)return Fail(400,"Closure must be after start and cannot be retroactive");if(old.EffectiveTo is not null&&end>old.EffectiveTo.Value.UtcDateTime)return Fail(409,"Closure cannot extend a period");
  await using var q=Cmd(c,tx,$"UPDATE price.{Name(k)}Price SET EffectiveTo=@end WHERE {Name(k)}PriceID=@id AND {Owner(k)}=@owner AND RowVersion=@version",("@end",end),("@id",id),("@owner",owner),("@version",Convert.FromHexString(old.RowVersion)));if(await q.ExecuteNonQueryAsync(ct)!=1)return Fail(412,"Price changed; reload");var value=(await Row(c,tx,k,owner,id,ct))!;await Audit(c,tx,company,actor,k,old,value,"CLOSE_PERIOD",ct);await tx.CommitAsync(ct);return new(200,value,Tag:Tag(value));
 }
}



