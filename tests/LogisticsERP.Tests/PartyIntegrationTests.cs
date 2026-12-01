using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using LogisticsERP.Application.Parties;
using Xunit;

namespace LogisticsERP.Tests;
public sealed partial class AdvancedAuthIntegrationTests
{
    static string[] PartyCodes=>["PARTY_MERCHANTS_READ","PARTY_MERCHANTS_MANAGE","PARTY_COURIERS_READ","PARTY_COURIERS_MANAGE","PARTY_AGENTS_READ","PARTY_AGENTS_MANAGE"];
    static PartyRequest PartyBody(string route,string code,long branch)=>route switch{"couriers"=>new(code,"Test courier",Mobile:"01000000000",NationalId:"TEST",BranchId:branch),"agents"=>new(code,"Test agent",Email:"test@example.test",CommercialRegistrationNo:"REG",TaxNo:"TAX"),_=>new(code,"Test merchant",Email:"test@example.test",Address:"Test address")};
    async Task<(PartyInfo Value,string Tag)> CreateParty(string route,string token,string code,long branch)
    {using var r=await Send(HttpMethod.Post,"/api/v1/parties/"+route,PartyBody(route,code,branch),token);Assert.Equal(HttpStatusCode.Created,r.StatusCode);return((await r.Content.ReadFromJsonAsync<PartyInfo>())!,r.Headers.ETag!.ToString());}
    [AuthIntegrationFact]
    public async Task Parties_Create_Edit_Activate_And_Audit_All_Three_Entities()
    {
        await Init();var company=await Company();var user=await NewUser(company,PartyCodes);var token=await Login(user);var branch=await NewBranch(company,"P");
        foreach(var route in new[]{"merchants","couriers","agents"})
        {
            var p=await CreateParty(route,token.AccessToken,"CODE",branch);Assert.Equal(company,p.Value.CompanyId);
            using var detail=await Send(HttpMethod.Get,$"/api/v1/parties/{route}/{p.Value.Id}",token:token.AccessToken);Assert.Equal(p.Tag,detail.Headers.ETag!.ToString());
            using var update=await Send(HttpMethod.Put,$"/api/v1/parties/{route}/{p.Value.Id}",PartyBody(route,"EDIT",branch) with{Name="Edited"},token.AccessToken,p.Tag);Assert.Equal(HttpStatusCode.OK,update.StatusCode);
            using var disable=await Send(HttpMethod.Patch,$"/api/v1/parties/{route}/{p.Value.Id}/active",new{isActive=false},token.AccessToken,update.Headers.ETag!.ToString());Assert.Equal(HttpStatusCode.OK,disable.StatusCode);var disabled=(await disable.Content.ReadFromJsonAsync<PartyInfo>())!;Assert.False(disabled.IsActive);Assert.Equal("INACTIVE",disabled.StatusCode);
            using var enable=await Send(HttpMethod.Patch,$"/api/v1/parties/{route}/{p.Value.Id}/active",new{isActive=true},token.AccessToken,disable.Headers.ETag!.ToString());Assert.Equal(HttpStatusCode.OK,enable.StatusCode);
        }
        Assert.Equal(12L,Convert.ToInt64(await Scalar("SELECT COUNT_BIG(*) FROM admin.AuditLog WHERE CompanyID=@company AND UserID=@user AND EntityType IN(N'party.Merchant',N'party.Courier',N'party.Agent') AND ISJSON(NewValueJson)=1",("@company",company),("@user",user.Id))));
    }
    [AuthIntegrationFact]
    public async Task Parties_All_Six_Policies_Enforce_Read_And_Write_Separation()
    {
        await Init();var company=await Company();var user=await NewUser(company);var token=await Login(user);
        foreach(var route in new[]{"merchants","couriers","agents"})
        {using var anonymous=await Send(HttpMethod.Get,"/api/v1/parties/"+route);Assert.Equal(HttpStatusCode.Unauthorized,anonymous.StatusCode);using var denied=await Send(HttpMethod.Get,"/api/v1/parties/"+route,token:token.AccessToken);Assert.Equal(HttpStatusCode.Forbidden,denied.StatusCode);using var write=await Send(HttpMethod.Post,"/api/v1/parties/"+route,PartyBody(route,"X",1),token.AccessToken);Assert.Equal(HttpStatusCode.Forbidden,write.StatusCode);}
        var reader=await NewUser(company,"PARTY_MERCHANTS_READ");var r=await Login(reader);using var allowed=await Send(HttpMethod.Get,"/api/v1/parties/merchants",token:r.AccessToken);Assert.Equal(HttpStatusCode.OK,allowed.StatusCode);using var noWrite=await Send(HttpMethod.Post,"/api/v1/parties/merchants",PartyBody("merchants","X",1),r.AccessToken);Assert.Equal(HttpStatusCode.Forbidden,noWrite.StatusCode);using var noAgents=await Send(HttpMethod.Get,"/api/v1/parties/agents",token:r.AccessToken);Assert.Equal(HttpStatusCode.Forbidden,noAgents.StatusCode);
    }
    [AuthIntegrationFact]
    public async Task Parties_List_Detail_Writes_And_Codes_Are_Company_Scoped()
    {
        await Init();var own=await Company();var foreign=await Company();var a=await Login(await NewUser(own,PartyCodes));var b=await Login(await NewUser(foreign,PartyCodes));var ownBranch=await NewBranch(own,"P");var foreignBranch=await NewBranch(foreign,"P");
        foreach(var route in new[]{"merchants","couriers","agents"})
        {
            var p=await CreateParty(route,a.AccessToken,"SAME",ownBranch);var q=await CreateParty(route,b.AccessToken,"SAME",foreignBranch);
            using var list=await Send(HttpMethod.Get,$"/api/v1/parties/{route}?companyId={foreign}&pageSize=1&search=SAME",token:a.AccessToken);Assert.Equal(HttpStatusCode.OK,list.StatusCode);var body=await list.Content.ReadFromJsonAsync<JsonElement>();Assert.Equal(1,body.GetProperty("totalCount").GetInt64());Assert.Equal(p.Value.Id,body.GetProperty("items")[0].GetProperty("id").GetInt64());
            using var detail=await Send(HttpMethod.Get,$"/api/v1/parties/{route}/{q.Value.Id}",token:a.AccessToken);Assert.Equal(HttpStatusCode.NotFound,detail.StatusCode);
            using var edit=await Send(HttpMethod.Put,$"/api/v1/parties/{route}/{q.Value.Id}",PartyBody(route,"CHANGED",foreignBranch),a.AccessToken,q.Tag);Assert.Equal(HttpStatusCode.NotFound,edit.StatusCode);
            using var duplicate=await Send(HttpMethod.Post,"/api/v1/parties/"+route,PartyBody(route,"SAME",ownBranch),a.AccessToken);Assert.Equal(HttpStatusCode.Conflict,duplicate.StatusCode);
        }
    }
    [AuthIntegrationFact]
    public async Task Parties_Reject_Invalid_Fields_And_Courier_Transfers()
    {
        await Init();var company=await Company();var t=await Login(await NewUser(company,PartyCodes));var branch=await NewBranch(company,"P");var second=await NewBranch(company,"SECOND");var foreign=await NewBranch(await Company(),"F");
        foreach(var body in new[]{new PartyRequest("","Bad"),new PartyRequest(new string('x',31),"Bad"),new PartyRequest("X","",Email:"invalid"),new PartyRequest("X","Bad",Email:"invalid"),new PartyRequest("X","Bad",Mobile:new string('x',31)),new PartyRequest("X","Bad",BranchId:branch)}){using var r=await Send(HttpMethod.Post,"/api/v1/parties/merchants",body,t.AccessToken);Assert.Equal(HttpStatusCode.BadRequest,r.StatusCode);}
        using var foreignCourier=await Send(HttpMethod.Post,"/api/v1/parties/couriers",PartyBody("couriers","F",foreign),t.AccessToken);Assert.Equal(HttpStatusCode.NotFound,foreignCourier.StatusCode);
        var p=await CreateParty("couriers",t.AccessToken,"OWN",branch);using var transfer=await Send(HttpMethod.Put,$"/api/v1/parties/couriers/{p.Value.Id}",PartyBody("couriers","OWN",second),t.AccessToken,p.Tag);Assert.Equal(HttpStatusCode.Conflict,transfer.StatusCode);
        Assert.Equal(branch,Convert.ToInt64(await Scalar("SELECT BranchID FROM party.Courier WHERE CourierID=@id",("@id",p.Value.Id))));
    }
    [AuthIntegrationFact]
    public async Task Parties_Merchant_And_Agent_Branch_Links_Upsert_SoftDisable_And_Block_Foreign()
    {
        await Init();var company=await Company();var t=await Login(await NewUser(company,PartyCodes));var first=await NewBranch(company,"FIRST");var second=await NewBranch(company,"SECOND");var foreign=await NewBranch(await Company(),"FOREIGN");
        foreach(var route in new[]{"merchants","agents"})
        {
            var p=await CreateParty(route,t.AccessToken,"P",first);var path=$"/api/v1/parties/{route}/{p.Value.Id}/branches";
            using var empty=await Send(HttpMethod.Get,path,token:t.AccessToken);Assert.Equal(HttpStatusCode.OK,empty.StatusCode);
            using var links=await Send(HttpMethod.Put,path,new{items=new[]{new PartyBranchItem(first,route=="merchants"),new PartyBranchItem(second)}},t.AccessToken,empty.Headers.ETag!.ToString());Assert.Equal(HttpStatusCode.OK,links.StatusCode);
            using var blocked=await Send(HttpMethod.Put,path,new{items=new[]{new PartyBranchItem(foreign)}},t.AccessToken,links.Headers.ETag!.ToString());Assert.Equal(HttpStatusCode.NotFound,blocked.StatusCode);
            using var duplicate=await Send(HttpMethod.Put,path,new{items=new[]{new PartyBranchItem(first),new PartyBranchItem(first)}},t.AccessToken,links.Headers.ETag!.ToString());Assert.Equal(HttpStatusCode.BadRequest,duplicate.StatusCode);
            using var replaced=await Send(HttpMethod.Put,path,new{items=new[]{new PartyBranchItem(second,route=="merchants")}},t.AccessToken,links.Headers.ETag!.ToString());Assert.Equal(HttpStatusCode.OK,replaced.StatusCode);var rows=(await replaced.Content.ReadFromJsonAsync<PartyBranchInfo[]>())!;Assert.Equal(2,rows.Length);Assert.False(rows.Single(x=>x.BranchId==first).IsActive);Assert.True(rows.Single(x=>x.BranchId==second).IsActive);
            using var stale=await Send(HttpMethod.Put,path,new{items=Array.Empty<PartyBranchItem>()},t.AccessToken,links.Headers.ETag!.ToString());Assert.Equal(HttpStatusCode.PreconditionFailed,stale.StatusCode);
        }
    }
    async Task<(int Gov,int Other,int Area)> GeographyFixture()
    {
        var code="IT"+Guid.NewGuid().ToString("N")[..15];var gov=Convert.ToInt32(await Scalar("INSERT core.Governorate(Code,NameEn) VALUES(@code,N'Test'); SELECT SCOPE_IDENTITY()",("@code",code)));var other=Convert.ToInt32(await Scalar("INSERT core.Governorate(Code,NameEn) VALUES(@code,N'Test'); SELECT SCOPE_IDENTITY()",("@code",code+"B")));var area=Convert.ToInt32(await Scalar("INSERT core.Area(GovernorateID,Code,NameEn) VALUES(@gov,@code,N'Test'); SELECT SCOPE_IDENTITY()",("@gov",gov),("@code",code)));return(gov,other,area);
    }
    [AuthIntegrationFact]
    public async Task Parties_Courier_And_Agent_Coverage_Validate_Area_And_Preserve_History()
    {
        await Init();var company=await Company();var t=await Login(await NewUser(company,PartyCodes));var branch=await NewBranch(company,"P");var g=await GeographyFixture();
        foreach(var route in new[]{"couriers","agents"})
        {
            var p=await CreateParty(route,t.AccessToken,"P",branch);var path=$"/api/v1/parties/{route}/{p.Value.Id}/coverage";using var empty=await Send(HttpMethod.Get,path,token:t.AccessToken);
            using var mismatch=await Send(HttpMethod.Put,path,new{items=new[]{new PartyCoverageItem(g.Other,g.Area)}},t.AccessToken,empty.Headers.ETag!.ToString());Assert.Equal(HttpStatusCode.BadRequest,mismatch.StatusCode);
            using var saved=await Send(HttpMethod.Put,path,new{items=new[]{new PartyCoverageItem(g.Gov),new PartyCoverageItem(g.Gov,g.Area)}},t.AccessToken,empty.Headers.ETag!.ToString());Assert.Equal(HttpStatusCode.OK,saved.StatusCode);Assert.Equal(2,(await saved.Content.ReadFromJsonAsync<PartyCoverageInfo[]>())!.Length);
            using var removed=await Send(HttpMethod.Put,path,new{items=Array.Empty<PartyCoverageItem>()},t.AccessToken,saved.Headers.ETag!.ToString());Assert.Equal(HttpStatusCode.OK,removed.StatusCode);Assert.All((await removed.Content.ReadFromJsonAsync<PartyCoverageInfo[]>())!,x=>Assert.False(x.IsActive));
            using var readded=await Send(HttpMethod.Put,path,new{items=new[]{new PartyCoverageItem(g.Gov,g.Area)}},t.AccessToken,removed.Headers.ETag!.ToString());Assert.Equal(HttpStatusCode.OK,readded.StatusCode);Assert.Equal(2,(await readded.Content.ReadFromJsonAsync<PartyCoverageInfo[]>())!.Length);
        }
    }
    [AuthIntegrationFact]
    public async Task Parties_Inactive_Parents_And_Duplicate_Defaults_Are_Rejected()
    {
        await Init();var company=await Company();var t=await Login(await NewUser(company,PartyCodes));var first=await NewBranch(company,"FIRST");var second=await NewBranch(company,"SECOND");var p=await CreateParty("merchants",t.AccessToken,"P",first);var path=$"/api/v1/parties/merchants/{p.Value.Id}/branches";using var empty=await Send(HttpMethod.Get,path,token:t.AccessToken);
        using var defaults=await Send(HttpMethod.Put,path,new{items=new[]{new PartyBranchItem(first,true),new PartyBranchItem(second,true)}},t.AccessToken,empty.Headers.ETag!.ToString());Assert.Equal(HttpStatusCode.BadRequest,defaults.StatusCode);
        using var disabled=await Send(HttpMethod.Patch,$"/api/v1/parties/merchants/{p.Value.Id}/active",new{isActive=false},t.AccessToken,p.Tag);Assert.Equal(HttpStatusCode.OK,disabled.StatusCode);
        using var links=await Send(HttpMethod.Put,path,new{items=new[]{new PartyBranchItem(first,true)}},t.AccessToken,empty.Headers.ETag!.ToString());Assert.Equal(HttpStatusCode.Conflict,links.StatusCode);
    }
    [AuthIntegrationFact]
    public async Task Parties_Concurrent_Edit_Has_One_Winner_And_Missing_Version_Is_Rejected()
    {
        await Init();var company=await Company();var t=await Login(await NewUser(company,PartyCodes));var p=await CreateParty("agents",t.AccessToken,"P",1);var path=$"/api/v1/parties/agents/{p.Value.Id}";
        using var missing=await Send(HttpMethod.Put,path,PartyBody("agents","P",1),t.AccessToken);Assert.Equal((HttpStatusCode)428,missing.StatusCode);
        var responses=await Task.WhenAll(Send(HttpMethod.Put,path,PartyBody("agents","P",1) with{Name="One"},t.AccessToken,p.Tag),Send(HttpMethod.Put,path,PartyBody("agents","P",1) with{Name="Two"},t.AccessToken,p.Tag));try{Assert.Single(responses,r=>r.StatusCode==HttpStatusCode.OK);Assert.Single(responses,r=>r.StatusCode==HttpStatusCode.PreconditionFailed);}finally{foreach(var r in responses)r.Dispose();}
    }
    [AuthIntegrationFact]
    public async Task Parties_Audit_Failure_Rolls_Back_Party_Edit()
    {
        await Init();var company=await Company();var t=await Login(await NewUser(company,PartyCodes));var p=await CreateParty("merchants",t.AccessToken,"P",1);var trigger="IT_FailPartyAudit_"+Guid.NewGuid().ToString("N");try
        {
            await Scalar($"CREATE TRIGGER admin.[{trigger}] ON admin.AuditLog AFTER INSERT AS BEGIN IF EXISTS(SELECT 1 FROM inserted WHERE CompanyID={company}) THROW 59401,'Injected party audit failure',1; END");
            using var r=await Send(HttpMethod.Put,$"/api/v1/parties/merchants/{p.Value.Id}",PartyBody("merchants","P",1) with{Name="Changed"},t.AccessToken,p.Tag);Assert.Equal(HttpStatusCode.InternalServerError,r.StatusCode);Assert.Equal(p.Value.Name,(string)(await Scalar("SELECT Name FROM party.Merchant WHERE MerchantID=@id",("@id",p.Value.Id)))!);
        }
        finally{await Scalar($"DROP TRIGGER IF EXISTS admin.[{trigger}]");}
    }
    [AuthIntegrationFact]
    public async Task Parties_Swagger_Exposes_All_Entities_And_Link_IfMatch()
    {
        await Init();using var r=await Send(HttpMethod.Get,"/swagger/v1/swagger.json");Assert.Equal(HttpStatusCode.OK,r.StatusCode);var paths=(await r.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("paths");foreach(var route in new[]{"merchants","couriers","agents"})Assert.True(paths.GetProperty("/api/v1/parties/"+route).TryGetProperty("post",out _));
        var parameters=paths.GetProperty("/api/v1/parties/agents/{id}/coverage").GetProperty("put").GetProperty("parameters");Assert.True(parameters.EnumerateArray().Single(p=>p.GetProperty("name").GetString()=="If-Match").GetProperty("required").GetBoolean());
    }
}
