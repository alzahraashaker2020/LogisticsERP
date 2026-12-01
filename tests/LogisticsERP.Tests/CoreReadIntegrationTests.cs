using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using Xunit;

namespace LogisticsERP.Tests;

public sealed partial class AdvancedAuthIntegrationTests
{
    static readonly string[] CoreCodes=["CORE_COMPANY_READ","CORE_BRANCHES_READ","CORE_WAREHOUSES_READ","CORE_GEOGRAPHY_READ"];
    async Task<long> NewBranch(long company,string code,bool active=true) => Convert.ToInt64(await Scalar("INSERT core.Branch(CompanyID,BranchCode,Name,IsActive) VALUES(@company,@code,@code,@active); SELECT CAST(SCOPE_IDENTITY() AS bigint)",("@company",company),("@code",code),("@active",active)));
    async Task<long> NewWarehouse(long branch,string code) => Convert.ToInt64(await Scalar("INSERT core.Warehouse(BranchID,WarehouseCode,Name) VALUES(@branch,@code,@code); SELECT CAST(SCOPE_IDENTITY() AS bigint)",("@branch",branch),("@code",code)));
    [AuthIntegrationFact]
    public async Task Core_Reads_Require_Login_And_Separate_Permissions()
    {
        await Init(); var u=await NewUser(await Company()); var t=await Login(u);
        foreach(var path in new[]{"company","branches","warehouses","governorates","areas"})
        { using var anonymous=await Send(HttpMethod.Get,"/api/v1/core/"+path); Assert.Equal(HttpStatusCode.Unauthorized,anonymous.StatusCode); using var denied=await Send(HttpMethod.Get,"/api/v1/core/"+path,token:t.AccessToken); Assert.Equal(HttpStatusCode.Forbidden,denied.StatusCode); }
    }
    [AuthIntegrationFact]
    public async Task Core_Company_Branch_And_Warehouse_Are_Tenant_Scoped()
    {
        await Init();var company=await Company();var foreignCompany=await Company(); var u=await NewUser(company,CoreCodes); var t=await Login(u);
        var branch=await NewBranch(company,"OWN"); var foreignBranch=await NewBranch(foreignCompany,"FOREIGN");var warehouse=await NewWarehouse(branch,"OWN");var foreignWarehouse=await NewWarehouse(foreignBranch,"FOREIGN");
        using var ownCompany=await Send(HttpMethod.Get,$"/api/v1/core/company?companyId={foreignCompany}",token:t.AccessToken);Assert.Equal(HttpStatusCode.OK,ownCompany.StatusCode); Assert.Equal(company,(await ownCompany.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("companyId").GetInt64());
        foreach(var pair in new[]{("branches","branchId",branch,foreignBranch),("warehouses","warehouseId",warehouse,foreignWarehouse)})
        {
            using var list=await Send(HttpMethod.Get,$"/api/v1/core/{pair.Item1}?companyId={foreignCompany}",token:t.AccessToken); Assert.Equal(HttpStatusCode.OK,list.StatusCode);var body=await list.Content.ReadFromJsonAsync<JsonElement>();Assert.Equal(1,body.GetProperty("totalCount").GetInt64());Assert.Equal(pair.Item3,body.GetProperty("items")[0].GetProperty(pair.Item2).GetInt64());
            using var own=await Send(HttpMethod.Get,$"/api/v1/core/{pair.Item1}/{pair.Item3}",token:t.AccessToken);Assert.Equal(HttpStatusCode.OK,own.StatusCode);
            using var foreign=await Send(HttpMethod.Get,$"/api/v1/core/{pair.Item1}/{pair.Item4}",token:t.AccessToken);Assert.Equal(HttpStatusCode.NotFound,foreign.StatusCode);
        }
        using var filtered=await Send(HttpMethod.Get,$"/api/v1/core/warehouses?branchId={foreignBranch}",token:t.AccessToken);Assert.Equal(HttpStatusCode.OK,filtered.StatusCode);Assert.Equal(0,(await filtered.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("totalCount").GetInt64());
    }
    [AuthIntegrationFact]
    public async Task Core_Pagination_Active_Filter_And_Literal_Search_Work()
    {
        await Init();var company=await Company();var u=await NewUser(company,"CORE_BRANCHES_READ");var t=await Login(u);
        var first=await NewBranch(company,"A_100%");var second=await NewBranch(company,"B"); await NewBranch(company,"C",false);
        using var page=await Send(HttpMethod.Get,"/api/v1/core/branches?page=2&pageSize=1&isActive=true",token:t.AccessToken);Assert.Equal(HttpStatusCode.OK,page.StatusCode);var body=await page.Content.ReadFromJsonAsync<JsonElement>(); Assert.Equal(2,body.GetProperty("totalCount").GetInt64());Assert.Equal(second,body.GetProperty("items")[0].GetProperty("branchId").GetInt64());
        using var search=await Send(HttpMethod.Get,"/api/v1/core/branches?search="+Uri.EscapeDataString("_100%"),token:t.AccessToken);Assert.Equal(HttpStatusCode.OK,search.StatusCode);var match=await search.Content.ReadFromJsonAsync<JsonElement>();Assert.Equal(1,match.GetProperty("totalCount").GetInt64());Assert.Equal(first,match.GetProperty("items")[0].GetProperty("branchId").GetInt64());
        using var beyond=await Send(HttpMethod.Get,"/api/v1/core/branches?page=10",token:t.AccessToken);Assert.Equal(3,(await beyond.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("totalCount").GetInt64());
    }
    [AuthIntegrationFact]
    public async Task Core_Invalid_List_Filters_Return_400()
    {
        await Init();var u=await NewUser(await Company(),CoreCodes);var t=await Login(u);
        foreach(var suffix in new[]{"branches?page=0","branches?pageSize=101","branches?page=-1","branches?page=2147483647","branches?pageSize=abc","branches?isActive=invalid","branches?search="+new string('x',201),"warehouses?branchId=0","areas?governorateId=-1"})
        {using var r=await Send(HttpMethod.Get,"/api/v1/core/"+suffix,token:t.AccessToken);Assert.Equal(HttpStatusCode.BadRequest,r.StatusCode);}
    }
    [AuthIntegrationFact]
    public async Task Core_Geography_Is_Shared_And_Areas_Filter_By_Governorate()
    {
        await Init();var code="IT"+Guid.NewGuid().ToString("N")[..15];
        var governorate=Convert.ToInt32(await Scalar("INSERT core.Governorate(Code,NameEn,NameAr) VALUES(@code,N'Test governorate',N'محافظة اختبار'); SELECT SCOPE_IDENTITY()",("@code",code)));
        var area=Convert.ToInt32(await Scalar("INSERT core.Area(GovernorateID,Code,NameEn,NameAr) VALUES(@id,@code,N'Test area',N'منطقة اختبار'); SELECT SCOPE_IDENTITY()",("@id",governorate),("@code",code)));
        foreach(var company in new[]{await Company(),await Company()})
        {
            var u=await NewUser(company,"CORE_GEOGRAPHY_READ");var t=await Login(u);
            using var governors=await Send(HttpMethod.Get,"/api/v1/core/governorates?search="+code,token:t.AccessToken);Assert.Equal(HttpStatusCode.OK,governors.StatusCode);Assert.Equal(governorate,(await governors.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("items")[0].GetProperty("governorateId").GetInt32());
            using var r=await Send(HttpMethod.Get,$"/api/v1/core/areas?governorateId={governorate}",token:t.AccessToken);Assert.Equal(HttpStatusCode.OK,r.StatusCode);var body=await r.Content.ReadFromJsonAsync<JsonElement>();Assert.Equal(1,body.GetProperty("totalCount").GetInt64());Assert.Equal(area,body.GetProperty("items")[0].GetProperty("areaId").GetInt32());
        }
    }
    [AuthIntegrationFact]
    public async Task Core_Branch_Read_Does_Not_Grant_Warehouse_Read()
    {
        await Init();var u=await NewUser(await Company(),"CORE_BRANCHES_READ");var t=await Login(u);
        using var allowed=await Send(HttpMethod.Get,"/api/v1/core/branches",token:t.AccessToken);Assert.Equal(HttpStatusCode.OK,allowed.StatusCode);
        using var denied=await Send(HttpMethod.Get,"/api/v1/core/warehouses",token:t.AccessToken);Assert.Equal(HttpStatusCode.Forbidden,denied.StatusCode);
        await Scalar("UPDATE sec.RolePermission SET IsActive=0 WHERE RoleID=@id",("@id",u.Role));
        using var removed=await Send(HttpMethod.Get,"/api/v1/core/branches",token:t.AccessToken);Assert.Equal(HttpStatusCode.Forbidden,removed.StatusCode);
    }
}
