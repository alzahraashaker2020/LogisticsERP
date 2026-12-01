using ClosedXML.Excel;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using LogisticsERP.Application.MasterData;
using Xunit;
namespace LogisticsERP.Tests;
public sealed partial class AdvancedAuthIntegrationTests
{
    static readonly string[] MasterCodes=["CORE_BRANCHES_READ","CORE_BRANCHES_MANAGE","CORE_WAREHOUSES_READ","CORE_WAREHOUSES_MANAGE","CORE_GEOGRAPHY_READ","PARTY_MERCHANTS_READ","PARTY_MERCHANTS_MANAGE","PARTY_COURIERS_READ","PARTY_COURIERS_MANAGE","PARTY_AGENTS_READ","PARTY_AGENTS_MANAGE"];
    async Task<MasterRowResult> MasterSave(string kind,string token,Dictionary<string,string> values,long? id=null,string? version=null,Guid? request=null,HttpStatusCode expected=HttpStatusCode.OK)
    {using var response=await Send(HttpMethod.Post,"/api/v1/master-data/"+kind+"/save",new MasterManualRequest(values,request??Guid.NewGuid(),id,version),token);Assert.Equal(expected,response.StatusCode);return (await response.Content.ReadFromJsonAsync<MasterRowResult>())!;}
    async Task<MasterSnapshot> MasterRead(string kind,string token)
    {using var response=await Send(HttpMethod.Get,"/api/v1/master-data/"+kind,token:token);Assert.Equal(HttpStatusCode.OK,response.StatusCode);return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("snapshot").Deserialize<MasterSnapshot>(new JsonSerializerOptions(JsonSerializerDefaults.Web))!;}
    async Task<byte[]> MasterTemplate(string kind,string token)
    {using var response=await Send(HttpMethod.Get,"/api/v1/master-data/"+kind+"/template",token:token);Assert.Equal(HttpStatusCode.OK,response.StatusCode);return await response.Content.ReadAsByteArrayAsync();}
    static byte[] MasterFile(string kind,byte[] template,params Dictionary<string,string>[] rows)
    {
        using var wb=new XLWorkbook(new MemoryStream(template));var sheet=wb.Worksheet("البيانات");sheet.Rows(2,2001).Clear(XLClearOptions.Contents);var d=MasterDefinitions.Get(kind);
        for(var n=0;n<rows.Length;n++)for(var i=0;i<d.Fields.Length;i++)sheet.Cell(n+2,i+3).Value=rows[n].GetValueOrDefault(d.Fields[i].Key,"");
        using var output=new MemoryStream();wb.SaveAs(output);return output.ToArray();
    }
    async Task<MasterPreview> MasterVerify(string kind,string token,byte[] bytes)
    {
        using var request=new HttpRequestMessage(HttpMethod.Post,"/api/v1/master-data/"+kind+"/verify");request.Headers.Authorization=new AuthenticationHeaderValue("Bearer",token);using var form=new MultipartFormDataContent();form.Add(new ByteArrayContent(bytes),"file","import.xlsx");request.Content=form;using var response=await http.SendAsync(request);Assert.Equal(HttpStatusCode.OK,response.StatusCode);return (await response.Content.ReadFromJsonAsync<MasterPreview>())!;
    }
    async Task<MasterOutcome> MasterImport(string kind,string token,string preview)
    {using var response=await Send(HttpMethod.Post,"/api/v1/master-data/"+kind+"/import",new{token=preview},token);Assert.Equal(HttpStatusCode.OK,response.StatusCode);return (await response.Content.ReadFromJsonAsync<MasterOutcome>())!;}
    static Dictionary<string,string> MasterValues(string code,string name,params (string Key,string Value)[] fields)
    {var result=new Dictionary<string,string>{{"code",code},{"name",name},{"isActive","true"}};foreach(var f in fields)result[f.Key]=f.Value;return result;}
    [AuthIntegrationFact]public async Task Master_All_Five_Resources_Manual_Create_Update_No_Duplicates_And_Immutable_Codes()
    {
        await Init();var company=await Company();var token=(await Login(await NewUser(company,MasterCodes))).AccessToken;await NewBranch(company,"B");
        foreach(var kind in MasterDefinitions.All.Select(x=>x.Kind))
        {
            var fields=MasterValues("001","Original",("isActive","false"));if(kind is "warehouses" or "couriers")fields["branchCode"]="B";
            var created=await MasterSave(kind,token,fields);Assert.Equal("CREATED",created.Status);
            var original=Assert.Single((await MasterRead(kind,token)).Records,x=>x.Values["code"]=="001");Assert.Equal("false",original.Values["isActive"]);
            var repeat=await MasterSave(kind,token,fields);Assert.Equal("UNCHANGED",repeat.Status);
            fields["name"]="Updated";var updated=await MasterSave(kind,token,fields,original.Id,original.Version);Assert.Equal("UPDATED",updated.Status);
            var current=Assert.Single((await MasterRead(kind,token)).Records,x=>x.Values["code"]=="001");Assert.Equal("Updated",current.Values["name"]);
            fields["code"]="002";var illegal=await MasterSave(kind,token,fields,current.Id,current.Version,expected:HttpStatusCode.Conflict);Assert.Equal("ERROR",illegal.Status);
            Assert.Equal(1L,Convert.ToInt64(await Scalar(kind switch{"branches"=>"SELECT COUNT_BIG(*) FROM core.Branch WHERE CompanyID=@c AND BranchCode=N'001'","warehouses"=>"SELECT COUNT_BIG(*) FROM core.Warehouse w JOIN core.Branch b ON b.BranchID=w.BranchID WHERE b.CompanyID=@c AND w.WarehouseCode=N'001'","merchants"=>"SELECT COUNT_BIG(*) FROM party.Merchant WHERE CompanyID=@c AND MerchantCode=N'001'","couriers"=>"SELECT COUNT_BIG(*) FROM party.Courier WHERE CompanyID=@c AND CourierCode=N'001'",_=>"SELECT COUNT_BIG(*) FROM party.Agent WHERE CompanyID=@c AND AgentCode=N'001'"},("@c",company))));
        }
    }
    [AuthIntegrationFact]public async Task Master_Excel_Partial_Save_Failed_File_Correction_And_Idempotent_Replay()
    {
        await Init();var company=await Company();var token=(await Login(await NewUser(company,MasterCodes))).AccessToken;
        var file=MasterFile("branches",await MasterTemplate("branches",token),MasterValues("001","Good"),MasterValues("002",""),MasterValues("001","Good"));
        var preview=await MasterVerify("branches",token,file);Assert.Equal(["NEW","ERROR","DUPLICATE"],preview.Rows.Select(x=>x.Status).ToArray());
        Assert.Equal(0L,Convert.ToInt64(await Scalar("SELECT COUNT_BIG(*) FROM core.Branch WHERE CompanyID=@c",("@c",company))));
        var result=await MasterImport("branches",token,preview.Token);Assert.Equal(["CREATED","ERROR","DUPLICATE"],result.Rows.Select(x=>x.Status).ToArray());Assert.NotNull(result.ErrorsToken);
        var again=await MasterImport("branches",token,preview.Token);Assert.Equal(result.Rows[0],again.Rows[0]);
        using var response=await Send(HttpMethod.Post,"/api/v1/master-data/branches/errors",new{token=result.ErrorsToken},token);Assert.Equal(HttpStatusCode.OK,response.StatusCode);
        using var wb=new XLWorkbook(new MemoryStream(await response.Content.ReadAsByteArrayAsync()));var data=wb.Worksheet("البيانات");Assert.Equal(2,data.LastRowUsed(XLCellsUsedOptions.Contents)!.RowNumber());Assert.Equal("002",data.Cell(2,3).GetString());data.Cell(2,4).Value="Corrected";using var output=new MemoryStream();wb.SaveAs(output);
        var fixedPreview=await MasterVerify("branches",token,output.ToArray());var fixedResult=await MasterImport("branches",token,fixedPreview.Token);Assert.Equal("CREATED",Assert.Single(fixedResult.Rows).Status);
        Assert.Equal(2,(await MasterRead("branches",token)).Records.Length);
    }
    [AuthIntegrationFact]public async Task Master_Conflicting_Duplicates_Rejected_And_Changed_Row_Updated_Without_Reinsertion()
    {
        await Init();var company=await Company();var token=(await Login(await NewUser(company,MasterCodes))).AccessToken;
        await MasterSave("branches",token,MasterValues("A","Old",("address","Keep")));
        var preview=await MasterVerify("branches",token,MasterFile("branches",await MasterTemplate("branches",token),MasterValues("A","New"),MasterValues("B","One"),MasterValues("B","Two"),MasterValues("C",""),MasterValues("C","Valid name")));
        Assert.Equal(["UPDATE","ERROR","ERROR","ERROR","ERROR"],preview.Rows.Select(x=>x.Status).ToArray());var outcome=await MasterImport("branches",token,preview.Token);Assert.Equal("UPDATED",outcome.Rows[0].Status);
        var row=Assert.Single((await MasterRead("branches",token)).Records);Assert.Equal("Keep",row.Values["address"]);Assert.Equal("New",row.Values["name"]);
        var clear=await MasterVerify("branches",token,MasterFile("branches",await MasterTemplate("branches",token),MasterValues("A","New",("address","[مسح]"))));await MasterImport("branches",token,clear.Token);Assert.Equal("",Assert.Single((await MasterRead("branches",token)).Records).Values["address"]);
    }
    [AuthIntegrationFact]public async Task Master_Stale_Preview_Is_Rejected_Without_Overwriting_External_Changes()
    {
        await Init();var company=await Company();var token=(await Login(await NewUser(company,MasterCodes))).AccessToken;await MasterSave("branches",token,MasterValues("A","Original"));
        var preview=await MasterVerify("branches",token,MasterFile("branches",await MasterTemplate("branches",token),MasterValues("A","Imported")));
        await Scalar("UPDATE core.Branch SET Name=N'External' WHERE CompanyID=@c",("@c",company));
        Assert.Equal("ERROR",Assert.Single((await MasterImport("branches",token,preview.Token)).Rows).Status);
        Assert.Equal("External",Assert.Single((await MasterRead("branches",token)).Records).Values["name"]);
    }
    [AuthIntegrationFact]public async Task Master_Party_Links_And_Default_Warehouse_Rules_Are_Atomic()
    {
        await Init();var company=await Company();var token=(await Login(await NewUser(company,MasterCodes))).AccessToken;var branch=await NewBranch(company,"B");await NewBranch(company,"C");
        var govCode="M"+Guid.NewGuid().ToString("N")[..16];var gov=Convert.ToInt32(await Scalar("INSERT core.Governorate(Code,NameEn) VALUES(@code,N'Master'); SELECT SCOPE_IDENTITY()",("@code",govCode)));
        await Scalar("INSERT core.Area(GovernorateID,Code,NameEn) VALUES(@g,N'A',N'Area')",("@g",gov));
        await MasterSave("merchants",token,MasterValues("M","Merchant",("branchCodes","B;C"),("defaultBranchCode","B")));
        var merchant=Assert.Single((await MasterRead("merchants",token)).Records);Assert.Equal("B;C",merchant.Values["branchCodes"]);Assert.Equal("B",merchant.Values["defaultBranchCode"]);
        await Scalar("UPDATE core.Branch SET Name=N'Branch; One' WHERE BranchID=@b",("@b",branch));
        await MasterSave("merchants",token,MasterValues("M2","Dropdown label",("branchCodes","B — Branch; One"),("defaultBranchCode","B — Branch; One")));
        Assert.Equal("B",(await MasterRead("merchants",token)).Records.Single(x=>x.Values["code"]=="M2").Values["branchCodes"]);
        await MasterSave("agents",token,MasterValues("A","Agent",("branchCodes","B;C"),("coverageCodes",govCode+"/A")));
        await MasterSave("couriers",token,MasterValues("C","Courier",("branchCode","B"),("coverageCodes",govCode+"/*")));
        var courier=Assert.Single((await MasterRead("couriers",token)).Records);var transfer=new Dictionary<string,string>(courier.Values){["branchCode"]="C"};Assert.Equal("ERROR",(await MasterSave("couriers",token,transfer,courier.Id,courier.Version,expected:HttpStatusCode.Conflict)).Status);
        await MasterSave("warehouses",token,MasterValues("W1","Default",("branchCode","B"),("isDefault","true")));
        await MasterSave("warehouses",token,MasterValues("W2","New default",("branchCode","B"),("isDefault","true")));
        var warehouses=await MasterRead("warehouses",token);Assert.Equal(1,warehouses.Records.Count(x=>x.Values["isDefault"]=="true"));var last=warehouses.Records.Single(x=>x.Values["code"]=="W2");var disabled=new Dictionary<string,string>(last.Values){["isActive"]="false",["isDefault"]="false"};Assert.Equal("ERROR",(await MasterSave("warehouses",token,disabled,last.Id,last.Version,expected:HttpStatusCode.Conflict)).Status);
        Assert.Equal(1L,Convert.ToInt64(await Scalar("SELECT COUNT_BIG(*) FROM core.Warehouse WHERE BranchID=@b AND IsDefault=1 AND IsActive=1",("@b",branch))));
    }
    [AuthIntegrationFact]public async Task Master_Rollback_Leaves_No_Party_Or_Links_When_Audit_Fails()
    {
        await Init();var company=await Company();var token=(await Login(await NewUser(company,MasterCodes))).AccessToken;await NewBranch(company,"B");await MasterSave("warehouses",token,MasterValues("W0","Original default",("branchCode","B"),("isDefault","true")));var trigger="IT_MASTER_"+Guid.NewGuid().ToString("N");
        await Scalar($"CREATE TRIGGER admin.[{trigger}] ON admin.AuditLog AFTER INSERT AS BEGIN IF EXISTS(SELECT 1 FROM inserted WHERE CompanyID={company} AND EntityType IN(N'party.Merchant',N'core.Warehouse')) THROW 59901,'Injected audit failure',1; END");
        try {var result=await MasterSave("merchants",token,MasterValues("FAIL","Merchant",("branchCodes","B")),expected:HttpStatusCode.Conflict);Assert.Equal("ERROR",result.Status);Assert.Equal(0L,Convert.ToInt64(await Scalar("SELECT COUNT_BIG(*) FROM party.Merchant WHERE CompanyID=@c",("@c",company))));Assert.Equal(0L,Convert.ToInt64(await Scalar("SELECT COUNT_BIG(*) FROM admin.IdempotencyRecord WHERE CompanyID=@c AND OperationCode=N'MASTER_DATA_merchants'",("@c",company))));await MasterSave("warehouses",token,MasterValues("W1","Failed default",("branchCode","B"),("isDefault","true")),expected:HttpStatusCode.Conflict);var warehouse=Assert.Single((await MasterRead("warehouses",token)).Records);Assert.Equal("W0",warehouse.Values["code"]);Assert.Equal("true",warehouse.Values["isDefault"]);}
        finally {await Scalar($"DROP TRIGGER admin.[{trigger}]");}
    }
    [AuthIntegrationFact]public async Task Master_Manual_Replay_And_Permissions_Are_Rechecked()
    {
        await Init();var company=await Company();var user=await NewUser(company,MasterCodes);var token=(await Login(user)).AccessToken;var key=Guid.NewGuid();var values=MasterValues("A","Name");
        var result=await MasterSave("branches",token,values,request:key);var replay=await MasterSave("branches",token,values,request:key);Assert.Equal(result,replay);
        var deniedToken=(await Login(await NewUser(company,"CORE_BRANCHES_READ"))).AccessToken;
        using(var denied=await Send(HttpMethod.Post,"/api/v1/master-data/branches/save",new MasterManualRequest(values,Guid.NewGuid()),deniedToken))Assert.Equal(HttpStatusCode.Forbidden,denied.StatusCode);
        var preview=await MasterVerify("branches",token,MasterFile("branches",await MasterTemplate("branches",token),MasterValues("B","New")));
        await Scalar("UPDATE sec.RolePermission SET IsActive=0 WHERE RoleID=@role AND PermissionID=(SELECT PermissionID FROM sec.Permission WHERE PermissionCode=N'CORE_BRANCHES_IMPORT')",("@role",user.Role));
        using var revoked=await Send(HttpMethod.Post,"/api/v1/master-data/branches/import",new{token=preview.Token},token);Assert.Equal(HttpStatusCode.Forbidden,revoked.StatusCode);
        Assert.Single((await MasterRead("branches",token)).Records);
    }
    [AuthIntegrationFact]public async Task Master_Verification_Belongs_To_Actor_Company_And_Resource()
    {
        await Init();var company=await Company();var owner=(await Login(await NewUser(company,MasterCodes))).AccessToken;var other=(await Login(await NewUser(company,MasterCodes))).AccessToken;var foreign=(await Login(await NewUser(await Company(),MasterCodes))).AccessToken;
        var preview=await MasterVerify("branches",owner,MasterFile("branches",await MasterTemplate("branches",owner),MasterValues("A","Name")));
        foreach(var pair in new[]{("branches",other),("branches",foreign),("merchants",owner)}){using var denied=await Send(HttpMethod.Post,"/api/v1/master-data/"+pair.Item1+"/import",new{token=preview.Token},pair.Item2);Assert.Equal(HttpStatusCode.BadRequest,denied.StatusCode);}
        Assert.Empty((await MasterRead("branches",owner)).Records);
    }
    [AuthIntegrationFact]public async Task Master_Branch_Employee_Warehouse_Operations_Stay_Within_Own_Branch()
    {
        await Init();var company=await Company();var a=await NewBranch(company,"A");var b=await NewBranch(company,"B");var own=await NewWarehouse(a,"OWN");await NewWarehouse(b,"OTHER");var employee=await NewUser(company,MasterCodes);
        await Scalar("UPDATE rp SET IsActive=0 FROM sec.RolePermission rp JOIN sec.Permission p ON p.PermissionID=rp.PermissionID WHERE rp.RoleID=@r AND p.PermissionCode=N'BRANCH_ALL_ACCESS'",("@r",employee.Role));
        var admin=(await Login(await NewUser(company,"AUTH_USER_BRANCH_MANAGE"))).AccessToken;using var bind=await Send(HttpMethod.Post,$"/api/v1/branch-access/users/{employee.Id}",new{branchId=a},admin);Assert.Equal(HttpStatusCode.OK,bind.StatusCode);var staff=(await Login(employee)).AccessToken;
        var snapshot=await MasterRead("warehouses",staff);Assert.Equal(own,Assert.Single(snapshot.Records).Id);Assert.Equal("A",Assert.Single(snapshot.Branches).Value);
        await MasterSave("warehouses",staff,MasterValues("NEW","Own",("branchCode","A")));
        var denied=await MasterSave("warehouses",staff,MasterValues("FOREIGN","Not allowed",("branchCode","B")),expected:HttpStatusCode.Conflict);Assert.Equal("ERROR",denied.Status);
        using var companyWide=await Send(HttpMethod.Get,"/api/v1/master-data/merchants",token:staff);Assert.Equal(HttpStatusCode.Forbidden,companyWide.StatusCode);
    }
    [AuthIntegrationFact]public async Task Master_Bulk_100_Rows_Save_Once_And_Reupload_Without_Changes()
    {
        await Init();var company=await Company();var token=(await Login(await NewUser(company,MasterCodes))).AccessToken;
        var file=MasterFile("branches",await MasterTemplate("branches",token),Enumerable.Range(1,100).Select(i=>MasterValues(i.ToString("D4"),"Branch "+i)).ToArray());
        var preview=await MasterVerify("branches",token,file);Assert.Equal(100,preview.Rows.Length);var result=await MasterImport("branches",token,preview.Token);Assert.All(result.Rows,r=>Assert.Equal("CREATED",r.Status));
        var second=await MasterVerify("branches",token,file);Assert.All(second.Rows,r=>Assert.Equal("UNCHANGED",r.Status));var repeated=await MasterImport("branches",token,second.Token);Assert.All(repeated.Rows,r=>Assert.Equal("UNCHANGED",r.Status));
        Assert.Equal(100,(await MasterRead("branches",token)).Records.Length);
    }
}
