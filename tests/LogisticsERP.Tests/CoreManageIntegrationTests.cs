using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using LogisticsERP.Application.Core;
using Xunit;

namespace LogisticsERP.Tests;
public sealed partial class AdvancedAuthIntegrationTests
{
    static string[] ManageCodes=>[..CoreCodes,"CORE_BRANCHES_MANAGE","CORE_WAREHOUSES_MANAGE"];
    async Task<(long Id,string Tag)> CreateBranch(string token,string code="B")
    {using var r=await Send(HttpMethod.Post,"/api/v1/core/branches",new{branchCode=code,name="Test branch",address="Address"},token);Assert.Equal(HttpStatusCode.Created,r.StatusCode);return((await r.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("branchId").GetInt64(),r.Headers.ETag!.ToString());}
    async Task<(long Id,string Tag)> CreateWarehouse(string token,long branch,string code,bool isDefault=false)
    {using var r=await Send(HttpMethod.Post,$"/api/v1/core/branches/{branch}/warehouses",new{warehouseCode=code,name="Test warehouse",isDefault},token);Assert.Equal(HttpStatusCode.Created,r.StatusCode);return((await r.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("warehouseId").GetInt64(),r.Headers.ETag!.ToString());}
    [AuthIntegrationFact]
    public async Task Core_Swagger_Lists_Management_And_Required_IfMatch_Header()
    {
        await Init();using var r=await Send(HttpMethod.Get,"/swagger/v1/swagger.json");Assert.Equal(HttpStatusCode.OK,r.StatusCode);
        var paths=(await r.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("paths");
        Assert.True(paths.GetProperty("/api/v1/core/branches").TryGetProperty("post",out _));
        Assert.True(paths.GetProperty("/api/v1/core/branches/{branchId}/warehouses").TryGetProperty("post",out _));
        var parameters=paths.GetProperty("/api/v1/core/warehouses/{id}").GetProperty("put").GetProperty("parameters");
        var header=parameters.EnumerateArray().Single(p=>p.GetProperty("name").GetString()=="If-Match");Assert.True(header.GetProperty("required").GetBoolean());Assert.Equal("header",header.GetProperty("in").GetString());
    }
    [AuthIntegrationFact]
    public async Task Core_Create_Update_Activate_Branch_And_Audit_Are_Persisted()
    {
        await Init();var company=await Company();var u=await NewUser(company,ManageCodes);var t=await Login(u);var b=await CreateBranch(t.AccessToken);
        using var read=await Send(HttpMethod.Get,$"/api/v1/core/branches/{b.Id}",token:t.AccessToken);Assert.Equal(b.Tag,read.Headers.ETag!.ToString());
        using var update=await Send(HttpMethod.Put,$"/api/v1/core/branches/{b.Id}",new{branchCode="EDIT",name="Edited",address="New address",isActive=true},t.AccessToken,b.Tag);Assert.Equal(HttpStatusCode.OK,update.StatusCode);
        using var deactivate=await Send(HttpMethod.Patch,$"/api/v1/core/branches/{b.Id}/active",new{isActive=false},t.AccessToken,update.Headers.ETag!.ToString());Assert.Equal(HttpStatusCode.OK,deactivate.StatusCode);
        Assert.False((bool)(await Scalar("SELECT IsActive FROM core.Branch WHERE BranchID=@id",("@id",b.Id)))!);
        using var reactivate=await Send(HttpMethod.Patch,$"/api/v1/core/branches/{b.Id}/active",new{isActive=true},t.AccessToken,deactivate.Headers.ETag!.ToString());Assert.Equal(HttpStatusCode.OK,reactivate.StatusCode);
        Assert.Equal(4L,Convert.ToInt64(await Scalar("SELECT COUNT_BIG(*) FROM admin.AuditLog WHERE CompanyID=@company AND UserID=@user AND EntityType=N'core.Branch' AND EntityID=@id AND ISJSON(NewValueJson)=1",("@company",company),("@user",u.Id),("@id",b.Id.ToString()))));
    }
    [AuthIntegrationFact]
    public async Task Core_Duplicate_Codes_Are_Scoped_And_Default_Switch_Rolls_Back_On_Conflict()
    {
        await Init();var company=await Company();var u=await NewUser(company,ManageCodes);var t=await Login(u);var b=await CreateBranch(t.AccessToken);
        using var duplicate=await Send(HttpMethod.Post,"/api/v1/core/branches",new{branchCode="B",name="Duplicate"},t.AccessToken);Assert.Equal(HttpStatusCode.Conflict,duplicate.StatusCode);
        var other=await NewUser(await Company(),ManageCodes);var foreign=await Login(other);await CreateBranch(foreign.AccessToken);
        var w=await CreateWarehouse(t.AccessToken,b.Id,"W",true);
        using var duplicateWarehouse=await Send(HttpMethod.Post,$"/api/v1/core/branches/{b.Id}/warehouses",new{warehouseCode="W",name="Duplicate",isDefault=true},t.AccessToken);Assert.Equal(HttpStatusCode.Conflict,duplicateWarehouse.StatusCode);
        Assert.True((bool)(await Scalar("SELECT IsDefault FROM core.Warehouse WHERE WarehouseID=@id",("@id",w.Id)))!);
        var second=await CreateBranch(t.AccessToken,"SECOND");await CreateWarehouse(t.AccessToken,second.Id,"W",true);
    }
    [AuthIntegrationFact]
    public async Task Core_Default_Moves_Atomically_And_Cannot_Be_Disabled_Without_Replacement()
    {
        await Init();var u=await NewUser(await Company(),ManageCodes);var t=await Login(u);var b=await CreateBranch(t.AccessToken);var first=await CreateWarehouse(t.AccessToken,b.Id,"FIRST",true);
        using var reject=await Send(HttpMethod.Patch,$"/api/v1/core/warehouses/{first.Id}/active",new{isActive=false},t.AccessToken,first.Tag);Assert.Equal(HttpStatusCode.Conflict,reject.StatusCode);
        var next=await CreateWarehouse(t.AccessToken,b.Id,"NEXT",true);
        using var old=await Send(HttpMethod.Get,$"/api/v1/core/warehouses/{first.Id}",token:t.AccessToken);Assert.False((await old.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("isDefault").GetBoolean());
        using var disabled=await Send(HttpMethod.Patch,$"/api/v1/core/warehouses/{first.Id}/active",new{isActive=false},t.AccessToken,old.Headers.ETag!.ToString());Assert.Equal(HttpStatusCode.OK,disabled.StatusCode);
        using var edited=await Send(HttpMethod.Put,$"/api/v1/core/warehouses/{next.Id}",new{warehouseCode="NEXT_EDIT",name="Edited default",isDefault=true,isActive=true},t.AccessToken,next.Tag);Assert.Equal(HttpStatusCode.OK,edited.StatusCode);
        Assert.Equal(next.Id,Convert.ToInt64(await Scalar("SELECT WarehouseID FROM core.Warehouse WHERE BranchID=@id AND IsDefault=1 AND IsActive=1",("@id",b.Id))));
        Assert.Equal(1L,Convert.ToInt64(await Scalar("SELECT COUNT_BIG(*) FROM admin.AuditLog WHERE EntityType=N'core.Warehouse' AND EntityID=@id AND ActionCode=N'DEFAULT_REPLACED'",("@id",first.Id.ToString()))));
    }
    [AuthIntegrationFact]
    public async Task Core_Mutations_Require_Manage_Permissions_And_Tenant_Ownership()
    {
        await Init();var company=await Company();var reader=await NewUser(company,CoreCodes);var denied=await Login(reader);
        using var noAuth=await Send(HttpMethod.Post,"/api/v1/core/branches",new{branchCode="X",name="X"});Assert.Equal(HttpStatusCode.Unauthorized,noAuth.StatusCode);
        using var noGrant=await Send(HttpMethod.Post,"/api/v1/core/branches",new{branchCode="X",name="X"},denied.AccessToken);Assert.Equal(HttpStatusCode.Forbidden,noGrant.StatusCode);
        var admin=await NewUser(company,ManageCodes);var actor=await Login(admin);var foreign=await NewBranch(await Company(),"F");var foreignWarehouse=await NewWarehouse(foreign,"F");
        using var create=await Send(HttpMethod.Post,$"/api/v1/core/branches/{foreign}/warehouses",new{warehouseCode="X",name="X"},actor.AccessToken);Assert.Equal(HttpStatusCode.NotFound,create.StatusCode);
        using var edit=await Send(HttpMethod.Put,$"/api/v1/core/branches/{foreign}",new{branchCode="X",name="X"},actor.AccessToken,"\"fake\"");Assert.Equal(HttpStatusCode.NotFound,edit.StatusCode);
        using var editWarehouse=await Send(HttpMethod.Put,$"/api/v1/core/warehouses/{foreignWarehouse}",new{warehouseCode="X",name="X"},actor.AccessToken,"\"fake\"");Assert.Equal(HttpStatusCode.NotFound,editWarehouse.StatusCode);
        Assert.Equal("F",(string)(await Scalar("SELECT WarehouseCode FROM core.Warehouse WHERE WarehouseID=@id",("@id",foreignWarehouse)))!);
    }
    [AuthIntegrationFact]
    public async Task Core_Stale_And_Missing_IfMatch_Cannot_Overwrite_Updates()
    {
        await Init();var u=await NewUser(await Company(),ManageCodes);var t=await Login(u);var b=await CreateBranch(t.AccessToken);
        using var missing=await Send(HttpMethod.Put,$"/api/v1/core/branches/{b.Id}",new{branchCode="B",name="Update"},t.AccessToken);Assert.Equal((HttpStatusCode)428,missing.StatusCode);
        var responses=await Task.WhenAll(Send(HttpMethod.Put,$"/api/v1/core/branches/{b.Id}",new{branchCode="B",name="One"},t.AccessToken,b.Tag),Send(HttpMethod.Put,$"/api/v1/core/branches/{b.Id}",new{branchCode="B",name="Two"},t.AccessToken,b.Tag));
        try{Assert.Single(responses,r=>r.StatusCode==HttpStatusCode.OK);Assert.Single(responses,r=>r.StatusCode==HttpStatusCode.PreconditionFailed);}finally{foreach(var r in responses)r.Dispose();}
        var w=await CreateWarehouse(t.AccessToken,b.Id,"W");using var change=await Send(HttpMethod.Put,$"/api/v1/core/warehouses/{w.Id}",new{warehouseCode="W",name="Changed"},t.AccessToken,w.Tag);Assert.Equal(HttpStatusCode.OK,change.StatusCode);
        using var stale=await Send(HttpMethod.Patch,$"/api/v1/core/warehouses/{w.Id}/active",new{isActive=false},t.AccessToken,w.Tag);Assert.Equal(HttpStatusCode.PreconditionFailed,stale.StatusCode);
    }
    [AuthIntegrationFact]
    public async Task Core_Concurrent_Default_Selections_Leave_Exactly_One_Default()
    {
        await Init();var u=await NewUser(await Company(),ManageCodes);var t=await Login(u);var b=await CreateBranch(t.AccessToken);
        var responses=await Task.WhenAll(Send(HttpMethod.Post,$"/api/v1/core/branches/{b.Id}/warehouses",new{warehouseCode="ONE",name="One",isDefault=true},t.AccessToken),Send(HttpMethod.Post,$"/api/v1/core/branches/{b.Id}/warehouses",new{warehouseCode="TWO",name="Two",isDefault=true},t.AccessToken));
        try{Assert.All(responses,r=>Assert.Equal(HttpStatusCode.Created,r.StatusCode));Assert.Equal(1L,Convert.ToInt64(await Scalar("SELECT COUNT_BIG(*) FROM core.Warehouse WHERE BranchID=@id AND IsDefault=1 AND IsActive=1",("@id",b.Id))));}finally{foreach(var r in responses)r.Dispose();}
    }
    [AuthIntegrationFact]
    public async Task Core_Write_Validation_And_Inactive_Parents_Are_Enforced()
    {
        await Init();var u=await NewUser(await Company(),ManageCodes);var t=await Login(u);
        foreach(var body in new[]{new{branchCode="",name="Valid"},new{branchCode=new string('x',31),name="Valid"},new{branchCode="X",name=""}}){using var r=await Send(HttpMethod.Post,"/api/v1/core/branches",body,t.AccessToken);Assert.Equal(HttpStatusCode.BadRequest,r.StatusCode);}
        var b=await CreateBranch(t.AccessToken);
        using var bad=await Send(HttpMethod.Post,$"/api/v1/core/branches/{b.Id}/warehouses",new{warehouseCode="X",name="X",isDefault=true,isActive=false},t.AccessToken);Assert.Equal(HttpStatusCode.BadRequest,bad.StatusCode);
        using var absent=await Send(HttpMethod.Patch,$"/api/v1/core/branches/{b.Id}/active",new{},t.AccessToken,b.Tag);Assert.Equal(HttpStatusCode.BadRequest,absent.StatusCode);
        using var disabled=await Send(HttpMethod.Patch,$"/api/v1/core/branches/{b.Id}/active",new{isActive=false},t.AccessToken,b.Tag);Assert.Equal(HttpStatusCode.OK,disabled.StatusCode);
        using var parent=await Send(HttpMethod.Post,$"/api/v1/core/branches/{b.Id}/warehouses",new{warehouseCode="X",name="X"},t.AccessToken);Assert.Equal(HttpStatusCode.Conflict,parent.StatusCode);
    }
    [AuthIntegrationFact]
    public async Task Core_Audit_Failure_Rolls_Back_Warehouse_And_Default_Transfer()
    {
        await Init();var company=await Company();var u=await NewUser(company,ManageCodes);var t=await Login(u);var b=await CreateBranch(t.AccessToken);var w=await CreateWarehouse(t.AccessToken,b.Id,"FIRST",true);var trigger="IT_FailCoreAudit_"+Guid.NewGuid().ToString("N");
        try
        {
            await Scalar($"CREATE TRIGGER admin.[{trigger}] ON admin.AuditLog AFTER INSERT AS BEGIN IF EXISTS(SELECT 1 FROM inserted WHERE CompanyID={company}) THROW 59301,'Injected core audit failure',1; END");
            using var r=await Send(HttpMethod.Post,$"/api/v1/core/branches/{b.Id}/warehouses",new{warehouseCode="NEXT",name="Next",isDefault=true},t.AccessToken);Assert.Equal(HttpStatusCode.InternalServerError,r.StatusCode);
            Assert.True((bool)(await Scalar("SELECT IsDefault FROM core.Warehouse WHERE WarehouseID=@id",("@id",w.Id)))!);Assert.Equal(1L,Convert.ToInt64(await Scalar("SELECT COUNT_BIG(*) FROM core.Warehouse WHERE BranchID=@id",("@id",b.Id))));
        }
        finally{await Scalar($"DROP TRIGGER IF EXISTS admin.[{trigger}]");}
    }
}
