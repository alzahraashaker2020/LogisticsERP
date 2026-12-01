using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using LogisticsERP.Application.Shipments;
using Xunit;
namespace LogisticsERP.Tests;
public sealed partial class AdvancedAuthIntegrationTests
{
    async Task<(long Company,long A,long B,long SA,long SB,User Employee,string Staff,string Supervisor,string Admin)> BranchFixture()
    {
        var f=await ShipmentFixture(); var b=await NewBranch(f.Company,"OTHER");
        await Scalar("INSERT party.MerchantBranch(MerchantID,BranchID,IsDefault,IsActive) VALUES(@m,@b,0,1)",("@m",f.Body.MerchantId),("@b",b));
        using var ra=await Send(HttpMethod.Post,"/api/v1/shipments",f.Body,f.Token);
        using var rb=await Send(HttpMethod.Post,"/api/v1/shipments",f.Body with {BranchId=b,MerchantOrderNo="OTHER"},f.Token);
        Assert.Equal(HttpStatusCode.Created,ra.StatusCode); Assert.Equal(HttpStatusCode.Created,rb.StatusCode);
        var sa=(await ra.Content.ReadFromJsonAsync<ShipmentCreated>())!.Shipment.Id;
        var sb=(await rb.Content.ReadFromJsonAsync<ShipmentCreated>())!.Shipment.Id;
        string[] codes=["OPS_SHIPMENTS_READ","OPS_SHIPMENTS_CREATE","CORE_BRANCHES_READ","CORE_WAREHOUSES_READ","FIN_REPORTS_READ","OPS_REPORTS_READ","AUTH_USERS_READ"];
        var employee=await NewUser(f.Company,codes);
        await Scalar("UPDATE rp SET IsActive=0 FROM sec.RolePermission rp JOIN sec.Permission p ON p.PermissionID=rp.PermissionID WHERE rp.RoleID=@r AND p.PermissionCode='BRANCH_ALL_ACCESS'",("@r",employee.Role));
        var admin=(await Login(await NewUser(f.Company,"AUTH_USER_BRANCH_MANAGE"))).AccessToken;
        using var bind=await Send(HttpMethod.Post,$"/api/v1/branch-access/users/{employee.Id}",new{branchId=f.Body.BranchId},admin);
        Assert.Equal(HttpStatusCode.OK,bind.StatusCode);
        var staff=(await Login(employee)).AccessToken;
        var supervisor=(await Login(await NewUser(f.Company,codes))).AccessToken;
        return(f.Company,f.Body.BranchId,b,sa,sb,employee,staff,supervisor,admin);
    }
    [AuthIntegrationFact] public async Task Branch_Reads_Hide_Foreign_Shipment_And_History()
    {var f=await BranchFixture();foreach(var suffix in new[]{"","/history","/custody"}){using var r=await Send(HttpMethod.Get,$"/api/v1/shipments/{f.SB}{suffix}",token:f.Staff);Assert.Equal(HttpStatusCode.NotFound,r.StatusCode);}using var own=await Send(HttpMethod.Get,$"/api/v1/shipments/{f.SA}",token:f.Staff);Assert.Equal(HttpStatusCode.OK,own.StatusCode);}
    [AuthIntegrationFact] public async Task Branch_List_And_Count_Contain_Only_Own_Branch()
    {var f=await BranchFixture();using var r=await Send(HttpMethod.Get,"/api/v1/shipments",token:f.Staff);Assert.Equal(HttpStatusCode.OK,r.StatusCode);var j=await r.Content.ReadFromJsonAsync<JsonElement>();Assert.Equal(1,j.GetProperty("totalCount").GetInt32());Assert.Single(j.GetProperty("items").EnumerateArray());Assert.Equal(f.A,j.GetProperty("items")[0].GetProperty("branchId").GetInt64());}
    [AuthIntegrationFact] public async Task Branch_Master_Lookup_Hides_Foreign_Branch()
    {var f=await BranchFixture();using var r=await Send(HttpMethod.Get,$"/api/v1/core/branches/{f.B}",token:f.Staff);Assert.Equal(HttpStatusCode.NotFound,r.StatusCode);using var own=await Send(HttpMethod.Get,$"/api/v1/core/branches/{f.A}",token:f.Staff);Assert.Equal(HttpStatusCode.OK,own.StatusCode);}
    [AuthIntegrationFact] public async Task Branch_Supervisor_Has_All_Branches_But_Needs_Resource_Permission()
    {var f=await BranchFixture();using var r=await Send(HttpMethod.Get,$"/api/v1/shipments/{f.SB}",token:f.Supervisor);Assert.Equal(HttpStatusCode.OK,r.StatusCode);var token=(await Login(await NewUser(f.Company,"BRANCH_ALL_ACCESS"))).AccessToken;using var denied=await Send(HttpMethod.Get,$"/api/v1/shipments/{f.SB}",token:token);Assert.Equal(HttpStatusCode.Forbidden,denied.StatusCode);}
    [AuthIntegrationFact] public async Task Branch_Employee_Cannot_Use_Company_Security_Administration()
    {var f=await BranchFixture();using var r=await Send(HttpMethod.Get,"/api/v1/security/users",token:f.Staff);Assert.Equal(HttpStatusCode.Forbidden,r.StatusCode);}
    [AuthIntegrationFact] public async Task Branch_Unassigned_Employee_Fails_Closed()
    {await Init();var u=await NewUser(await Company(),"OPS_SHIPMENTS_READ");await Scalar("UPDATE rp SET IsActive=0 FROM sec.RolePermission rp JOIN sec.Permission p ON p.PermissionID=rp.PermissionID WHERE rp.RoleID=@r AND p.PermissionCode='BRANCH_ALL_ACCESS'",("@r",u.Role));var t=await Login(u);using var r=await Send(HttpMethod.Get,"/api/v1/shipments",token:t.AccessToken);Assert.Equal(HttpStatusCode.Forbidden,r.StatusCode);using var me=await Send(HttpMethod.Get,"/api/v1/auth/me",token:t.AccessToken);Assert.Equal(HttpStatusCode.OK,me.StatusCode);}
    [AuthIntegrationFact] public async Task Branch_Changing_Assignment_Revokes_Old_Session_And_Switches_Access()
    {var f=await BranchFixture();using var current=await Send(HttpMethod.Get,$"/api/v1/branch-access/users/{f.Employee.Id}",token:f.Admin);using var change=await Send(HttpMethod.Post,$"/api/v1/branch-access/users/{f.Employee.Id}",new{branchId=f.B},f.Admin,current.Headers.ETag!.ToString());Assert.Equal(HttpStatusCode.OK,change.StatusCode);using var old=await Send(HttpMethod.Get,"/api/v1/auth/me",token:f.Staff);Assert.Equal(HttpStatusCode.Unauthorized,old.StatusCode);var t=await Login(f.Employee);using var now=await Send(HttpMethod.Get,$"/api/v1/shipments/{f.SB}",token:t.AccessToken);Assert.Equal(HttpStatusCode.OK,now.StatusCode);using var previous=await Send(HttpMethod.Get,$"/api/v1/shipments/{f.SA}",token:t.AccessToken);Assert.Equal(HttpStatusCode.NotFound,previous.StatusCode);}
    [AuthIntegrationFact] public async Task Branch_Financial_Company_Report_Denied_Even_With_Permission()
    {var f=await BranchFixture();using var r=await Send(HttpMethod.Get,"/api/v1/finance/cash-summary",token:f.Staff);Assert.Equal(HttpStatusCode.Forbidden,r.StatusCode);}
    [AuthIntegrationFact] public async Task Branch_Operations_Report_Filters_Foreign_Branch()
    {var f=await BranchFixture();using var r=await Send(HttpMethod.Get,"/api/v1/reports/operations/shipments",token:f.Staff);Assert.Equal(HttpStatusCode.OK,r.StatusCode);var j=await r.Content.ReadFromJsonAsync<JsonElement>();var text=j.ToString();Assert.Contains("\"branchId\":"+f.A,text.Replace(" ",""));Assert.DoesNotContain("\"branchId\":"+f.B+",",text.Replace(" ",""));using var foreign=await Send(HttpMethod.Get,$"/api/v1/reports/operations/shipments?branchId={f.B}",token:f.Staff);Assert.Equal(HttpStatusCode.NotFound,foreign.StatusCode);}
    [AuthIntegrationFact] public async Task Branch_Inactive_Assignment_Fails_Closed_After_New_Login()
    {var f=await BranchFixture();using var get=await Send(HttpMethod.Get,$"/api/v1/branch-access/users/{f.Employee.Id}",token:f.Admin);using var disable=await Send(HttpMethod.Patch,$"/api/v1/branch-access/users/{f.Employee.Id}/active",new{isActive=false},f.Admin,get.Headers.ETag!.ToString());Assert.Equal(HttpStatusCode.OK,disable.StatusCode);var t=await Login(f.Employee);using var r=await Send(HttpMethod.Get,"/api/v1/shipments",token:t.AccessToken);Assert.Equal(HttpStatusCode.Forbidden,r.StatusCode);}
    [AuthIntegrationFact] public async Task Branch_Admin_Requires_Version_And_Rejects_Stale_Change()
    {var f=await BranchFixture();using var get=await Send(HttpMethod.Get,$"/api/v1/branch-access/users/{f.Employee.Id}",token:f.Admin);var tag=get.Headers.ETag!.ToString();using var missing=await Send(HttpMethod.Post,$"/api/v1/branch-access/users/{f.Employee.Id}",new{branchId=f.B},f.Admin);Assert.Equal((HttpStatusCode)428,missing.StatusCode);using var ok=await Send(HttpMethod.Post,$"/api/v1/branch-access/users/{f.Employee.Id}",new{branchId=f.B},f.Admin,tag);Assert.Equal(HttpStatusCode.OK,ok.StatusCode);using var stale=await Send(HttpMethod.Post,$"/api/v1/branch-access/users/{f.Employee.Id}",new{branchId=f.A},f.Admin,tag);Assert.Equal(HttpStatusCode.PreconditionFailed,stale.StatusCode);}
    [AuthIntegrationFact] public async Task Branch_Admin_Cannot_Bind_Foreign_Company_Branch()
    {var f=await BranchFixture();var foreign=await NewBranch(await Company(),"FOREIGN");using var get=await Send(HttpMethod.Get,$"/api/v1/branch-access/users/{f.Employee.Id}",token:f.Admin);using var r=await Send(HttpMethod.Post,$"/api/v1/branch-access/users/{f.Employee.Id}",new{branchId=foreign},f.Admin,get.Headers.ETag!.ToString());Assert.Equal(HttpStatusCode.NotFound,r.StatusCode);using var still=await Send(HttpMethod.Get,$"/api/v1/shipments/{f.SA}",token:f.Staff);Assert.Equal(HttpStatusCode.OK,still.StatusCode);}
    [AuthIntegrationFact] public async Task Branch_Profile_Exposes_Actual_Branch_Without_Supervision()
    {var f=await BranchFixture();using var me=await Send(HttpMethod.Get,"/api/v1/auth/me",token:f.Staff);var j=await me.Content.ReadFromJsonAsync<JsonElement>();Assert.Equal(f.A,j.GetProperty("branchAccess").GetProperty("branchId").GetInt64());Assert.False(j.GetProperty("branchAccess").GetProperty("allBranches").GetBoolean());}
    [AuthIntegrationFact] public async Task Branch_Create_Cannot_Write_To_Foreign_Branch()
    {var f=await BranchFixture();using var get=await Send(HttpMethod.Get,$"/api/v1/shipments/{f.SA}",token:f.Staff);var s=(await get.Content.ReadFromJsonAsync<ShipmentInfo>())!;var body=new ShipmentRequest(s.MerchantId,f.B,s.GovernorateId,s.AreaId,"Customer","01000000000","Address",200,1,"DENIED-CROSS");using var denied=await Send(HttpMethod.Post,"/api/v1/shipments",body,f.Staff);Assert.Equal(HttpStatusCode.NotFound,denied.StatusCode);Assert.Equal(0L,Convert.ToInt64(await Scalar("SELECT COUNT_BIG(*) FROM ops.Shipment WHERE CompanyID=@c AND MerchantOrderNo='DENIED-CROSS'",("@c",f.Company))));using var own=await Send(HttpMethod.Post,"/api/v1/shipments",body with{BranchId=f.A,MerchantOrderNo="OWN"},f.Staff);Assert.Equal(HttpStatusCode.Created,own.StatusCode);}
    [AuthIntegrationFact] public async Task Branch_Inactive_Branch_Denies_Operational_Access()
    {var f=await BranchFixture();await Scalar("UPDATE core.Branch SET IsActive=0 WHERE BranchID=@b",("@b",f.A));using var r=await Send(HttpMethod.Get,"/api/v1/shipments",token:f.Staff);Assert.Equal(HttpStatusCode.Forbidden,r.StatusCode);}
    [AuthIntegrationFact] public async Task Branch_Admin_Cannot_Inspect_Foreign_Company_User()
    {var f=await BranchFixture();var u=await NewUser(await Company());using var r=await Send(HttpMethod.Get,$"/api/v1/branch-access/users/{u.Id}",token:f.Admin);Assert.Equal(HttpStatusCode.NotFound,r.StatusCode);}
    [AuthIntegrationFact] public async Task Branch_Operations_Summary_Count_Is_Scoped()
    {var f=await BranchFixture();using var r=await Send(HttpMethod.Get,"/api/v1/reports/operations/summary",token:f.Staff);Assert.Equal(HttpStatusCode.OK,r.StatusCode);var j=await r.Content.ReadFromJsonAsync<JsonElement>();Assert.Equal(1L,j.GetProperty("shipmentsCreated").GetInt64());}
    [AuthIntegrationFact] public async Task Branch_Empty_Active_Request_Cannot_Disable_Employee()
    {var f=await BranchFixture();using var get=await Send(HttpMethod.Get,$"/api/v1/branch-access/users/{f.Employee.Id}",token:f.Admin);using var r=await Send(HttpMethod.Patch,$"/api/v1/branch-access/users/{f.Employee.Id}/active",new{},f.Admin,get.Headers.ETag!.ToString());Assert.Equal(HttpStatusCode.BadRequest,r.StatusCode);using var me=await Send(HttpMethod.Get,"/api/v1/shipments",token:f.Staff);Assert.Equal(HttpStatusCode.OK,me.StatusCode);}
    [AuthIntegrationFact] public async Task Branch_Employee_Cannot_Also_Be_Bound_As_Party()
    {var f=await BranchFixture();var creator=(await Login(await NewUser(f.Company,PartyCodes))).AccessToken;var courier=await CreateParty("couriers",creator,"DUAL",f.A);var admin=await BindingAdmin(f.Company);using var r=await Bind(f.Employee,"COURIER",courier.Value.Id,admin);Assert.Equal(HttpStatusCode.Conflict,r.StatusCode);}
    [AuthIntegrationFact] public async Task Branch_Party_Account_Cannot_Also_Be_Bound_As_Employee()
    {var f=await AssignmentFixture();var linked=await Linked(f.Company,"COURIER",f.Courier);var admin=(await Login(await NewUser(f.Company,"AUTH_USER_BRANCH_MANAGE"))).AccessToken;using var r=await Send(HttpMethod.Post,$"/api/v1/branch-access/users/{linked.User.Id}",new{branchId=f.First.BranchId},admin);Assert.Equal(HttpStatusCode.Conflict,r.StatusCode);}
    [AuthIntegrationFact] public async Task Branch_Pooled_Connections_Do_Not_Leak_Supervisor_Access()
    {var f=await BranchFixture();for(var i=0;i<12;i++){var responses=await Task.WhenAll(Send(HttpMethod.Get,$"/api/v1/shipments/{f.SB}",token:f.Supervisor),Send(HttpMethod.Get,$"/api/v1/shipments/{f.SB}",token:f.Staff));try{Assert.Equal(HttpStatusCode.OK,responses[0].StatusCode);Assert.Equal(HttpStatusCode.NotFound,responses[1].StatusCode);}finally{foreach(var r in responses)r.Dispose();}}}
}
