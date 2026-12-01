using Microsoft.EntityFrameworkCore;
using System.Data;
using System.Text.Json;
using LogisticsERP.Application.Core;
using Microsoft.Data.SqlClient;

namespace LogisticsERP.Data.Database;

public sealed class SqlCoreWriteRepository(string connectionString, LogisticsERP.Application.BranchAccess.BranchAccessContext? branchScope = null):ICoreWriteRepository
{
    static SqlCommand Cmd(SqlConnection c,SqlTransaction tx,string sql,params (string Name,object? Value)[] values)
    {
        var cmd=new SqlCommand(sql,c,tx){CommandTimeout=20};foreach(var v in values)cmd.Parameters.AddWithValue(v.Name,v.Value??DBNull.Value);return cmd;
    }
    static async Task<object?> Scalar(SqlConnection c,SqlTransaction tx,string sql,CancellationToken ct,params (string Name,object? Value)[] values)
    {await using var cmd=Cmd(c,tx,sql,values);return await cmd.ExecuteScalarAsync(ct);}
    static async Task<BranchInfo?> ReadBranch(SqlConnection c,SqlTransaction tx,long company,long id,CancellationToken ct)
    {
        await using var cmd=Cmd(c,tx,"SELECT BranchID,CompanyID,BranchCode,Name,Address,IsActive FROM core.Branch WITH(UPDLOCK,HOLDLOCK) WHERE CompanyID=@company AND BranchID=@id",("@company",company),("@id",id));await using var r=await cmd.ExecuteReaderAsync(ct);
        return await r.ReadAsync(ct)?new(r.GetInt64(0),r.GetInt64(1),r.GetString(2),r.GetString(3),r.IsDBNull(4)?null:r.GetString(4),r.GetBoolean(5)):null;
    }
    static async Task<WarehouseInfo?> ReadWarehouse(SqlConnection c,SqlTransaction tx,long id,CancellationToken ct)
    {
        await using var cmd=Cmd(c,tx,"SELECT WarehouseID,BranchID,WarehouseCode,Name,IsDefault,IsActive FROM core.Warehouse WITH(UPDLOCK,HOLDLOCK) WHERE WarehouseID=@id",("@id",id));await using var r=await cmd.ExecuteReaderAsync(ct);
        return await r.ReadAsync(ct)?new(r.GetInt64(0),r.GetInt64(1),r.GetString(2),r.GetString(3),r.GetBoolean(4),r.GetBoolean(5)):null;
    }
    static async Task Audit(SqlConnection c,SqlTransaction tx,long company,long actor,long branch,string entity,long id,string action,object? oldValue,object newValue,CancellationToken ct)
    {
        await Scalar(c,tx,"INSERT admin.AuditLog(CompanyID,UserID,BranchID,EntityType,EntityID,ActionCode,OldValueJson,NewValueJson) VALUES(@company,@actor,@branch,@entity,@id,@action,@old,@new)",ct,("@company",company),("@actor",actor),("@branch",branch),("@entity",entity),("@id",id.ToString(System.Globalization.CultureInfo.InvariantCulture)),("@action",action),("@old",oldValue is null?null:JsonSerializer.Serialize(oldValue)),("@new",JsonSerializer.Serialize(newValue)));
    }
    static bool Text(string? value,int max)=>!string.IsNullOrWhiteSpace(value)&&value.Trim().Length<=max;
    static CoreWriteResult Invalid()=>new(400,Error:"Invalid code, name, address, or active/default status");
    static CoreWriteResult Conflict(string text)=>new(409,Error:text);
    public async Task<CoreWriteResult> SaveBranchAsync(long company,long actor,long? id,BranchWriteRequest? request,bool? active,string? version,CancellationToken ct)
    {
        if(id is <=0)return Invalid();
        if(request is not null && (!Text(request.BranchCode,30)||!Text(request.Name,200)||(request.Address?.Length??0)>500))return Invalid();
        if(id is null && request is null)return Invalid();
        if(id is not null && string.IsNullOrWhiteSpace(version))return new(428,Error:"Read the current record and send its ETag in If-Match");
        try
        {
            await using var dataContext = LogisticsErpDbContext.Create(connectionString); var c = (SqlConnection)dataContext.Database.GetDbConnection();await BranchSqlContext.Open(c,ct,branchScope);await using var tx=(SqlTransaction)await c.BeginTransactionAsync(ct);
            var companyActive=await Scalar(c,tx,"SELECT IsActive FROM core.Company WITH(UPDLOCK,HOLDLOCK) WHERE CompanyID=@id",ct,("@id",company));
            if(companyActive is not bool available)return new(404);
            BranchInfo? old=null;
            if(id is not null){old=await ReadBranch(c,tx,company,id.Value,ct);if(old is null)return new(404);if(version!=CoreVersion.Tag(old))return new(412,Error:"Record changed; reload before saving");}
            request ??= new(old!.BranchCode,old.Name,old.Address,active??old.IsActive);
            if(!available && (id is null || request.IsActive))return Conflict("Company is inactive");
            var code=request.BranchCode.Trim();var name=request.Name.Trim();long key;
            if(id is null)key=Convert.ToInt64(await Scalar(c,tx,"DECLARE @ids TABLE(ID bigint); INSERT core.Branch(CompanyID,BranchCode,Name,Address,IsActive) OUTPUT INSERTED.BranchID INTO @ids VALUES(@company,@code,@name,@address,@active); SELECT ID FROM @ids",ct,("@company",company),("@code",code),("@name",name),("@address",request.Address),("@active",request.IsActive)));
            else{key=id.Value;await Scalar(c,tx,"UPDATE core.Branch SET BranchCode=@code,Name=@name,Address=@address,IsActive=@active WHERE BranchID=@id AND CompanyID=@company",ct,("@id",key),("@company",company),("@code",code),("@name",name),("@address",request.Address),("@active",request.IsActive));}
            var value=new BranchInfo(key,company,code,name,request.Address,request.IsActive);
            await Audit(c,tx,company,actor,key,"core.Branch",key,id is null?"CREATE":active is null?"UPDATE":"SET_ACTIVE",old,value,ct);await tx.CommitAsync(ct);return new(id is null?201:200,value);
        }
        catch(SqlException ex)when(ex.Number is 2601 or 2627){return Conflict("Branch code already exists in this company");}
    }
    public async Task<CoreWriteResult> SaveWarehouseAsync(long company,long actor,long? id,long? branchId,WarehouseWriteRequest? request,bool? active,string? version,CancellationToken ct)
    {
        if(id is <=0 || branchId is <=0)return Invalid();
        if(request is not null&&(!Text(request.WarehouseCode,30)||!Text(request.Name,200)||request.IsDefault&&!request.IsActive))return Invalid();
        if(id is null&&(request is null||branchId is null))return Invalid();
        if(id is not null&&string.IsNullOrWhiteSpace(version))return new(428,Error:"Read the current record and send its ETag in If-Match");
        try
        {
            await using var dataContext = LogisticsErpDbContext.Create(connectionString); var c = (SqlConnection)dataContext.Database.GetDbConnection();await BranchSqlContext.Open(c,ct,branchScope);await using var tx=(SqlTransaction)await c.BeginTransactionAsync(ct);
            // Lock the company then parent branch before any warehouse. This serializes default switches.
            var companyActive=await Scalar(c,tx,"SELECT IsActive FROM core.Company WITH(UPDLOCK,HOLDLOCK) WHERE CompanyID=@company",ct,("@company",company));if(companyActive is not bool companyAvailable)return new(404);
            if(id is not null){var parent=await Scalar(c,tx,"SELECT w.BranchID FROM core.Warehouse w JOIN core.Branch b ON b.BranchID=w.BranchID WHERE w.WarehouseID=@id AND b.CompanyID=@company",ct,("@id",id.Value),("@company",company));if(parent is null)return new(404);branchId=Convert.ToInt64(parent);}
            var branch=await ReadBranch(c,tx,company,branchId!.Value,ct);if(branch is null)return new(404);
            WarehouseInfo? old=null;if(id is not null){old=await ReadWarehouse(c,tx,id.Value,ct);if(old is null)return new(404);if(version!=CoreVersion.Tag(old))return new(412,Error:"Record changed; reload before saving");}
            request??=new(old!.WarehouseCode,old.Name,old.IsDefault,active??old.IsActive);
            if(old?.IsDefault==true&&old.IsActive&&(!request.IsActive||!request.IsDefault))return Conflict("Choose another active default warehouse before disabling this one");
            if(request.IsDefault&&!request.IsActive)return Invalid();
            if((!branch.IsActive||!companyAvailable)&&request.IsActive)return Conflict("Company or branch is inactive");
            if(request.IsDefault)
            {
                var previousId=await Scalar(c,tx,"SELECT WarehouseID FROM core.Warehouse WITH(UPDLOCK,HOLDLOCK) WHERE BranchID=@branch AND IsDefault=1 AND IsActive=1 AND (@id IS NULL OR WarehouseID<>@id)",ct,("@branch",branchId.Value),("@id",id));
                if(previousId is not null){var previous=await ReadWarehouse(c,tx,Convert.ToInt64(previousId),ct);await Scalar(c,tx,"UPDATE core.Warehouse SET IsDefault=0 WHERE WarehouseID=@id",ct,("@id",previous!.WarehouseId));await Audit(c,tx,company,actor,branchId.Value,"core.Warehouse",previous.WarehouseId,"DEFAULT_REPLACED",previous,previous with{IsDefault=false},ct);}
            }
            var code=request.WarehouseCode.Trim();var name=request.Name.Trim();long key;
            if(id is null)key=Convert.ToInt64(await Scalar(c,tx,"DECLARE @ids TABLE(ID bigint); INSERT core.Warehouse(BranchID,WarehouseCode,Name,IsDefault,IsActive) OUTPUT INSERTED.WarehouseID INTO @ids VALUES(@branch,@code,@name,@default,@active); SELECT ID FROM @ids",ct,("@branch",branchId.Value),("@code",code),("@name",name),("@default",request.IsDefault),("@active",request.IsActive)));
            else{key=id.Value;await Scalar(c,tx,"UPDATE core.Warehouse SET WarehouseCode=@code,Name=@name,IsDefault=@default,IsActive=@active WHERE WarehouseID=@id",ct,("@id",key),("@code",code),("@name",name),("@default",request.IsDefault),("@active",request.IsActive));}
            var value=new WarehouseInfo(key,branchId.Value,code,name,request.IsDefault,request.IsActive);await Audit(c,tx,company,actor,branchId.Value,"core.Warehouse",key,id is null?"CREATE":active is null?"UPDATE":"SET_ACTIVE",old,value,ct);await tx.CommitAsync(ct);return new(id is null?201:200,value);
        }
        catch(SqlException ex)when(ex.Number is 2601 or 2627){return Conflict("Warehouse code already exists in this branch, or default status conflicts");}
    }
}

