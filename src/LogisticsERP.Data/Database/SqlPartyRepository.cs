using Microsoft.EntityFrameworkCore;
using System.Data;
using System.Net.Mail;
using System.Text.Json;
using LogisticsERP.Application.Core;
using LogisticsERP.Application.Parties;
using Microsoft.Data.SqlClient;

namespace LogisticsERP.Data.Database;

public sealed class SqlPartyRepository(string connectionString, LogisticsERP.Application.BranchAccess.BranchAccessContext? branchScope = null):IPartyRepository
{
    // Names are selected from a closed enum, never from a request string.
    static string Table(PartyKind kind)=>kind switch{PartyKind.Merchant=>"Merchant",PartyKind.Courier=>"Courier",PartyKind.Agent=>"Agent",_=>throw new ArgumentOutOfRangeException(nameof(kind))};
    static string Columns(PartyKind k)
    {
        var t=Table(k);return $"{t}ID,CompanyID,{t}Code,Name,Mobile,"+(k!=PartyKind.Courier?"Email":"CAST(NULL AS nvarchar(254))")+","+(k==PartyKind.Merchant?"Address":"CAST(NULL AS nvarchar(500))")+","+(k==PartyKind.Courier?"NationalID":"CAST(NULL AS nvarchar(30))")+","+(k==PartyKind.Agent?"CommercialRegistrationNo,TaxNo":"CAST(NULL AS nvarchar(50)),CAST(NULL AS nvarchar(50))")+","+(k==PartyKind.Courier?"BranchID":"CAST(NULL AS bigint)")+",StatusCode,IsActive";
    }
    static string? Str(SqlDataReader r,int i)=>r.IsDBNull(i)?null:r.GetString(i);
    static PartyInfo Map(SqlDataReader r)=>new(r.GetInt64(0),r.GetInt64(1),r.GetString(2),r.GetString(3),Str(r,4),Str(r,5),Str(r,6),Str(r,7),Str(r,8),Str(r,9),r.IsDBNull(10)?null:r.GetInt64(10),r.GetString(11),r.GetBoolean(12));
    static SqlCommand Cmd(SqlConnection c,SqlTransaction? tx,string sql,params (string,object?)[] values){var cmd=new SqlCommand(sql,c,tx){CommandTimeout=20};foreach(var v in values)cmd.Parameters.AddWithValue(v.Item1,v.Item2??DBNull.Value);return cmd;}
    static async Task<object?> Scalar(SqlConnection c,SqlTransaction? tx,string sql,CancellationToken ct,params (string,object?)[] v){await using var cmd=Cmd(c,tx,sql,v);return await cmd.ExecuteScalarAsync(ct);}
    static async Task<PartyInfo?> Read(SqlConnection c,SqlTransaction? tx,PartyKind kind,long company,long id,bool locked,CancellationToken ct){var t=Table(kind);await using var cmd=Cmd(c,tx,$"SELECT {Columns(kind)} FROM party.{t} {(locked?"WITH(UPDLOCK,HOLDLOCK)":"")} WHERE CompanyID=@company AND {t}ID=@id",("@company",company),("@id",id));await using var r=await cmd.ExecuteReaderAsync(ct);return await r.ReadAsync(ct)?Map(r):null;}
    static PartyResult Ok<T>(T value,int status=200)=>new(status,value,Version:CoreVersion.Tag(value));
    static PartyResult Fail(int status,string message)=>new(status,Error:message);
    static bool Text(string? v,int n)=>!string.IsNullOrWhiteSpace(v)&&v.Trim().Length<=n;
    static bool Length(string? v,int n)=>(v?.Length??0)<=n;
    static bool Valid(PartyKind k,PartyRequest r)=>Text(r.Code,30)&&Text(r.Name,200)&&Length(r.Mobile,30)&&Length(r.Email,254)&&Length(r.Address,500)&&Length(r.NationalId,30)&&Length(r.CommercialRegistrationNo,50)&&Length(r.TaxNo,50)
      && (string.IsNullOrEmpty(r.Email)||(MailAddress.TryCreate(r.Email,out var email)&&email.Address.Equals(r.Email,StringComparison.OrdinalIgnoreCase)))
      && (k==PartyKind.Merchant?(r.BranchId is null&&r.NationalId is null&&r.CommercialRegistrationNo is null&&r.TaxNo is null):k==PartyKind.Courier?(r.BranchId is >0&&r.Email is null&&r.Address is null&&r.CommercialRegistrationNo is null&&r.TaxNo is null):(r.BranchId is null&&r.Address is null&&r.NationalId is null));
    static PartyRequest Request(PartyInfo p,bool? active)=>new(p.Code,p.Name,p.Mobile,p.Email,p.Address,p.NationalId,p.CommercialRegistrationNo,p.TaxNo,p.BranchId,active??p.IsActive);
    static async Task Audit(SqlConnection c,SqlTransaction tx,long company,long actor,string entity,long id,string action,object? old,object value,CancellationToken ct){await Scalar(c,tx,"INSERT admin.AuditLog(CompanyID,UserID,EntityType,EntityID,ActionCode,OldValueJson,NewValueJson) VALUES(@company,@actor,@entity,@id,@action,@old,@new)",ct,("@company",company),("@actor",actor),("@entity",entity),("@id",id.ToString(System.Globalization.CultureInfo.InvariantCulture)),("@action",action),("@old",old is null?null:JsonSerializer.Serialize(old)),("@new",JsonSerializer.Serialize(value)));}
    static async Task<bool> LockCompany(SqlConnection c,SqlTransaction tx,long company,CancellationToken ct)=>await Scalar(c,tx,"SELECT IsActive FROM core.Company WITH(UPDLOCK,HOLDLOCK) WHERE CompanyID=@id",ct,("@id",company)) is true;
    public async Task<PartyResult> GetPartyAsync(PartyKind kind,long company,long id,CancellationToken ct){if(id<=0)return Fail(400,"Invalid ID");await using var dataContext = LogisticsErpDbContext.Create(connectionString); var c = (SqlConnection)dataContext.Database.GetDbConnection();await BranchSqlContext.Open(c,ct,branchScope);var row=await Read(c,null,kind,company,id,false,ct);return row is null?Fail(404,"Record not found"):Ok(row);}
    public async Task<PartyResult> GetAllPartiesAsync(PartyKind kind,long company,CoreListFilter filter,CancellationToken ct)
    {
        var t=Table(kind);var search=string.IsNullOrWhiteSpace(filter.Search)?null:"%"+filter.Search.Trim().Replace("~","~~").Replace("%","~%").Replace("_","~_").Replace("[","~[")+"%";
        await using var dataContext = LogisticsErpDbContext.Create(connectionString); var c = (SqlConnection)dataContext.Database.GetDbConnection();await BranchSqlContext.Open(c,ct,branchScope);var where=$"CompanyID=@company AND (@active IS NULL OR IsActive=@active) AND (@search IS NULL OR {t}Code LIKE @search ESCAPE N'~' OR Name LIKE @search ESCAPE N'~')";
        await using var cmd=Cmd(c,null,$"SELECT COUNT_BIG(*) FROM party.{t} WHERE {where}; SELECT {Columns(kind)} FROM party.{t} WHERE {where} ORDER BY {t}ID OFFSET @offset ROWS FETCH NEXT @size ROWS ONLY",("@company",company),("@offset",((long)filter.Page-1)*filter.PageSize),("@size",filter.PageSize));cmd.Parameters.Add("@active",SqlDbType.Bit).Value=(object?)filter.IsActive??DBNull.Value;cmd.Parameters.Add("@search",SqlDbType.NVarChar,402).Value=(object?)search??DBNull.Value;
        await using var r=await cmd.ExecuteReaderAsync(ct);await r.ReadAsync(ct);var total=r.GetInt64(0);await r.NextResultAsync(ct);var items=new List<PartyInfo>();while(await r.ReadAsync(ct))items.Add(Map(r));return new(200,new PageResult<PartyInfo>(items,total,filter.Page,filter.PageSize));
    }
    public async Task<PartyResult> SavePartyAsync(PartyKind kind,long company,long actor,long? id,PartyRequest? request,bool? active,string? version,CancellationToken ct)
    {
        if(id is <=0||request is not null&&!Valid(kind,request)||id is null&&request is null)return Fail(400,"Invalid party fields for this entity type");
        if(id is not null&&string.IsNullOrWhiteSpace(version))return Fail(428,"Read current ETag and send If-Match");
        try
        {
            await using var dataContext = LogisticsErpDbContext.Create(connectionString); var c = (SqlConnection)dataContext.Database.GetDbConnection();await BranchSqlContext.Open(c,ct,branchScope);await using var tx=(SqlTransaction)await c.BeginTransactionAsync(ct);var companyActive=await LockCompany(c,tx,company,ct);PartyInfo? old=null;
            if(id is not null){old=await Read(c,tx,kind,company,id.Value,true,ct);if(old is null)return Fail(404,"Record not found");if(version!=CoreVersion.Tag(old))return Fail(412,"Record changed; reload");}
            request??=Request(old!,active);if(!Valid(kind,request))return Fail(400,"Invalid party fields");if(!companyActive&&request.IsActive)return Fail(409,"Company is inactive");
            if(kind==PartyKind.Courier)
            {
                if(old is not null&&old.BranchId!=request.BranchId)return Fail(409,"Courier branch transfer is not enabled");
                var branchActive=await Scalar(c,tx,"SELECT IsActive FROM core.Branch WITH(UPDLOCK,HOLDLOCK) WHERE BranchID=@branch AND CompanyID=@company",ct,("@branch",request.BranchId),("@company",company));if(branchActive is null)return Fail(404,"Branch not found");if(request.IsActive&&branchActive is false)return Fail(409,"Branch is inactive");
            }
            var t=Table(kind);var names=$"CompanyID,{t}Code,Name,Mobile,StatusCode,IsActive";var vals="@company,@code,@name,@mobile,@status,@active";var sets=$"{t}Code=@code,Name=@name,Mobile=@mobile,StatusCode=@status,IsActive=@active";
            if(kind==PartyKind.Merchant){names+=",Email,Address";vals+=",@email,@address";sets+=",Email=@email,Address=@address";}
            if(kind==PartyKind.Courier){names+=",BranchID,NationalID";vals+=",@branch,@national";sets+=",NationalID=@national";}
            if(kind==PartyKind.Agent){names+=",Email,CommercialRegistrationNo,TaxNo";vals+=",@email,@commercial,@tax";sets+=",Email=@email,CommercialRegistrationNo=@commercial,TaxNo=@tax";}
            var sql=id is null?$"DECLARE @ids TABLE(ID bigint); INSERT party.{t}({names}) OUTPUT INSERTED.{t}ID INTO @ids VALUES({vals}); SELECT ID FROM @ids":$"UPDATE party.{t} SET {sets} WHERE {t}ID=@id AND CompanyID=@company; SELECT @id";
            var key=Convert.ToInt64(await Scalar(c,tx,sql,ct,("@company",company),("@id",id),("@code",request.Code.Trim()),("@name",request.Name.Trim()),("@mobile",request.Mobile),("@status",request.IsActive?"ACTIVE":"INACTIVE"),("@active",request.IsActive),("@email",request.Email),("@address",request.Address),("@branch",request.BranchId),("@national",request.NationalId),("@commercial",request.CommercialRegistrationNo),("@tax",request.TaxNo)));
            var value=(await Read(c,tx,kind,company,key,false,ct))!;await Audit(c,tx,company,actor,"party."+t,key,id is null?"CREATE":active is null?"UPDATE":"SET_ACTIVE",old,value,ct);await tx.CommitAsync(ct);return Ok(value,id is null?201:200);
        }
        catch(SqlException e)when(e.Number is 2601 or 2627){return Fail(409,"Code already exists in this company");}
    }
    static async Task<List<PartyBranchInfo>> ReadBranches(SqlConnection c,SqlTransaction? tx,string t,long id,CancellationToken ct){await using var cmd=Cmd(c,tx,$"SELECT {t}BranchID,BranchID,{(t=="Merchant"?"IsDefault":"CAST(0 AS bit)")},IsActive FROM party.{t}Branch WHERE {t}ID=@id ORDER BY BranchID",("@id",id));await using var r=await cmd.ExecuteReaderAsync(ct);var rows=new List<PartyBranchInfo>();while(await r.ReadAsync(ct))rows.Add(new(r.GetInt64(0),r.GetInt64(1),r.GetBoolean(2),r.GetBoolean(3)));return rows;}
    public async Task<PartyResult> ManagePartyBranchesAsync(PartyKind kind,long company,long actor,long id,PartyBranchItem[]? items,string? version,CancellationToken ct)
    {
        if(id<=0||kind==PartyKind.Courier)return Fail(400,"Invalid entity or ID");var t=Table(kind);
        if(items is not null&&(items.Length>100||items.Any(x=>x.BranchId<=0||x.IsDefault&&(!x.IsActive||kind==PartyKind.Agent))||items.Select(x=>x.BranchId).Distinct().Count()!=items.Length||items.Count(x=>x.IsDefault&&x.IsActive)>1))return Fail(400,"Invalid or duplicate branch links/defaults");
        await using var dataContext = LogisticsErpDbContext.Create(connectionString); var c = (SqlConnection)dataContext.Database.GetDbConnection();await BranchSqlContext.Open(c,ct,branchScope);await using var tx=(SqlTransaction)await c.BeginTransactionAsync(ct);
        bool companyActive=true;if(items is not null)companyActive=await LockCompany(c,tx,company,ct);
        var parent=await Read(c,tx,kind,company,id,items is not null,ct);if(parent is null)return Fail(404,"Record not found");var old=await ReadBranches(c,tx,t,id,ct);if(items is null)return Ok(old);
        if(string.IsNullOrWhiteSpace(version))return Fail(428,"Read branch-links ETag and send If-Match");if(version!=CoreVersion.Tag(old))return Fail(412,"Branch links changed; reload");
        if(items.Any(x=>x.IsActive)&&(!companyActive||!parent.IsActive))return Fail(409,"Company or party is inactive");
        foreach(var item in items){var enabled=await Scalar(c,tx,"SELECT IsActive FROM core.Branch WITH(UPDLOCK,HOLDLOCK) WHERE BranchID=@branch AND CompanyID=@company",ct,("@branch",item.BranchId),("@company",company));if(enabled is null)return Fail(404,"Branch not found");if(item.IsActive&&enabled is false)return Fail(409,"Branch is inactive");}
        await Scalar(c,tx,$"UPDATE party.{t}Branch SET IsActive=0{(kind==PartyKind.Merchant?",IsDefault=0":"")} WHERE {t}ID=@id",ct,("@id",id));
        foreach(var item in items){var defaultSet=kind==PartyKind.Merchant?",IsDefault=@default":"";var defaultCol=kind==PartyKind.Merchant?",IsDefault":"";var defaultValue=kind==PartyKind.Merchant?",@default":"";await Scalar(c,tx,$"IF EXISTS(SELECT 1 FROM party.{t}Branch WHERE {t}ID=@id AND BranchID=@branch) UPDATE party.{t}Branch SET IsActive=@active{defaultSet} WHERE {t}ID=@id AND BranchID=@branch ELSE INSERT party.{t}Branch({t}ID,BranchID,IsActive{defaultCol}) VALUES(@id,@branch,@active{defaultValue})",ct,("@id",id),("@branch",item.BranchId),("@active",item.IsActive),("@default",item.IsDefault));}
        var value=await ReadBranches(c,tx,t,id,ct);await Audit(c,tx,company,actor,"party."+t+"Branch",id,"SET_BRANCHES",old,value,ct);await tx.CommitAsync(ct);return Ok(value);
    }
    static async Task<List<PartyCoverageInfo>> ReadCoverage(SqlConnection c,SqlTransaction? tx,string t,long id,CancellationToken ct){await using var cmd=Cmd(c,tx,$"SELECT {t}CoverageID,GovernorateID,AreaID,IsActive FROM party.{t}Coverage WHERE {t}ID=@id ORDER BY GovernorateID,AreaID",("@id",id));await using var r=await cmd.ExecuteReaderAsync(ct);var rows=new List<PartyCoverageInfo>();while(await r.ReadAsync(ct))rows.Add(new(r.GetInt64(0),r.GetInt32(1),r.IsDBNull(2)?null:r.GetInt32(2),r.GetBoolean(3)));return rows;}
    public async Task<PartyResult> ManagePartyCoverageAsync(PartyKind kind,long company,long actor,long id,PartyCoverageItem[]? items,string? version,CancellationToken ct)
    {
        if(id<=0||kind==PartyKind.Merchant)return Fail(400,"Invalid entity or ID");var t=Table(kind);
        if(items is not null&&(items.Length>500||items.Any(x=>x.GovernorateId<=0||x.AreaId is <=0)||items.Select(x=>(x.GovernorateId,x.AreaId)).Distinct().Count()!=items.Length))return Fail(400,"Invalid or duplicate coverage entries");
        await using var dataContext = LogisticsErpDbContext.Create(connectionString); var c = (SqlConnection)dataContext.Database.GetDbConnection();await BranchSqlContext.Open(c,ct,branchScope);await using var tx=(SqlTransaction)await c.BeginTransactionAsync(ct);bool companyActive=true;if(items is not null)companyActive=await LockCompany(c,tx,company,ct);
        var parent=await Read(c,tx,kind,company,id,items is not null,ct);if(parent is null)return Fail(404,"Record not found");var old=await ReadCoverage(c,tx,t,id,ct);if(items is null)return Ok(old);
        if(string.IsNullOrWhiteSpace(version))return Fail(428,"Read coverage ETag and send If-Match");if(version!=CoreVersion.Tag(old))return Fail(412,"Coverage changed; reload");if(items.Any(x=>x.IsActive)&&(!companyActive||!parent.IsActive))return Fail(409,"Company or party is inactive");
        foreach(var item in items){var gov=await Scalar(c,tx,"SELECT IsActive FROM core.Governorate WITH(HOLDLOCK) WHERE GovernorateID=@id",ct,("@id",item.GovernorateId));if(gov is null)return Fail(400,"Governorate does not exist");if(item.IsActive&&gov is false)return Fail(409,"Governorate is inactive");if(item.AreaId is not null){var area=await Scalar(c,tx,"SELECT IsActive FROM core.Area WITH(HOLDLOCK) WHERE AreaID=@area AND GovernorateID=@gov",ct,("@area",item.AreaId),("@gov",item.GovernorateId));if(area is null)return Fail(400,"Area does not belong to this governorate");if(item.IsActive&&area is false)return Fail(409,"Area is inactive");}}
        await Scalar(c,tx,$"UPDATE party.{t}Coverage SET IsActive=0 WHERE {t}ID=@id",ct,("@id",id));
        foreach(var item in items)await Scalar(c,tx,$"IF EXISTS(SELECT 1 FROM party.{t}Coverage WHERE {t}ID=@id AND GovernorateID=@gov AND (AreaID=@area OR AreaID IS NULL AND @area IS NULL)) UPDATE party.{t}Coverage SET IsActive=@active WHERE {t}ID=@id AND GovernorateID=@gov AND (AreaID=@area OR AreaID IS NULL AND @area IS NULL) ELSE INSERT party.{t}Coverage({t}ID,GovernorateID,AreaID,IsActive) VALUES(@id,@gov,@area,@active)",ct,("@id",id),("@gov",item.GovernorateId),("@area",item.AreaId),("@active",item.IsActive));
        var value=await ReadCoverage(c,tx,t,id,ct);await Audit(c,tx,company,actor,"party."+t+"Coverage",id,"SET_COVERAGE",old,value,ct);await tx.CommitAsync(ct);return Ok(value);
    }
}

