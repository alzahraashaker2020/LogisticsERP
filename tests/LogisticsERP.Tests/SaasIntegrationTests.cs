using System.Net;using System.Net.Http.Json;using System.Text.Json;using LogisticsERP.Application.Tenancy;using LogisticsERP.Application.Security;using Xunit;
namespace LogisticsERP.Tests;
public sealed partial class AdvancedAuthIntegrationTests {
 [AuthIntegrationFact]public async Task Saas_Login_Cannot_Issue_A_Session_After_The_Read_Identity_Was_Revoked(){
  await Init();var company=await Company();var user=await NewUser(company,"AUTH_USERS_READ");
  var options=new Microsoft.EntityFrameworkCore.DbContextOptionsBuilder<LogisticsERP.Data.LogisticsErpDbContext>();Microsoft.EntityFrameworkCore.SqlServerDbContextOptionsExtensions.UseSqlServer(options,connection);
  var factory=new Microsoft.EntityFrameworkCore.Infrastructure.PooledDbContextFactory<LogisticsERP.Data.LogisticsErpDbContext>(options.Options);
  var repository=new LogisticsERP.Data.Security.AuthenticationRepository(factory);var identity=(await repository.GetIdentityAsync(company,user.Name,default))!;
  await Scalar("UPDATE sec.AuthCredential SET SecurityStamp=NEWID() WHERE UserID=@id",("@id",user.Id));
  Assert.False(await repository.AddRefreshTokenAsync(user.Id,company,identity.SecurityStamp!.Value,Guid.NewGuid(),System.Security.Cryptography.RandomNumberGenerator.GetBytes(32),default));
  Assert.Equal(0,Convert.ToInt32(await Scalar("SELECT COUNT(*) FROM sec.AuthRefreshToken WHERE UserID=@id",("@id",user.Id))));
 }
 async Task<(string Token,long Id)> PlatformLogin(){await Init();var name="saas_"+Guid.NewGuid().ToString("N");var password="TestPlatformPassword12!";var id=Convert.ToInt64(await Scalar("INSERT sec.PlatformAdmin(Username,PasswordHash,SecurityStamp,IsActive) VALUES(@name,@hash,NEWID(),1); SELECT CAST(SCOPE_IDENTITY() AS bigint)",("@name",name),("@hash",PasswordService.Hash(password))));using var login=await Send(HttpMethod.Post,"/api/v1/platform/login",new{username=name,password});Assert.Equal(HttpStatusCode.OK,login.StatusCode);return((await login.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("accessToken").GetString()!,id);}
 [AuthIntegrationFact]public async Task Saas_Platform_Provisioning_Suspension_And_Token_Boundaries(){
  var platform=await PlatformLogin();var suffix=Guid.NewGuid().ToString("N")[..16];var password="TenantAdminPassword12!";
  using var created=await Send(HttpMethod.Post,"/api/v1/platform/tenants",new TenantCreateRequest("SAAS_"+suffix,"SaaS isolated tenant","admin",password,null),platform.Token);Assert.Equal(HttpStatusCode.Created,created.StatusCode);var tenant=(await created.Content.ReadFromJsonAsync<TenantView>())!;
  using var login=await Send(HttpMethod.Post,"/api/v1/auth/login",new{companyId=tenant.CompanyId,username="admin",password});Assert.Equal(HttpStatusCode.OK,login.StatusCode);var tokens=(await login.Content.ReadFromJsonAsync<AuthTokens>())!;
  using var denied=await Send(HttpMethod.Get,"/api/v1/platform/tenants",token:tokens.AccessToken);Assert.True(denied.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden);
  using var wrongAudience=await Send(HttpMethod.Get,"/api/v1/security/users",token:platform.Token);Assert.Equal(HttpStatusCode.Unauthorized,wrongAudience.StatusCode);
  using var duplicate=await Send(HttpMethod.Post,"/api/v1/platform/tenants",new TenantCreateRequest("SAAS_"+suffix,"Duplicate","admin",password,null),platform.Token);Assert.Equal(HttpStatusCode.Conflict,duplicate.StatusCode);
  using var stopped=await Send(HttpMethod.Put,$"/api/v1/platform/tenants/{tenant.CompanyId}/status",new TenantStateRequest(false,tenant.Version),platform.Token);Assert.Equal(HttpStatusCode.OK,stopped.StatusCode);var inactive=(await stopped.Content.ReadFromJsonAsync<TenantView>())!;
  using var old=await Send(HttpMethod.Get,"/api/v1/auth/me",token:tokens.AccessToken);Assert.Equal(HttpStatusCode.Unauthorized,old.StatusCode);
  using var refresh=await Send(HttpMethod.Post,"/api/v1/auth/refresh",new{refreshToken=tokens.RefreshToken});Assert.Equal(HttpStatusCode.Unauthorized,refresh.StatusCode);
  using var blockedLogin=await Send(HttpMethod.Post,"/api/v1/auth/login",new{companyId=tenant.CompanyId,username="admin",password});Assert.Equal(HttpStatusCode.Unauthorized,blockedLogin.StatusCode);
  using var stale=await Send(HttpMethod.Put,$"/api/v1/platform/tenants/{tenant.CompanyId}/status",new TenantStateRequest(true,tenant.Version),platform.Token);Assert.Equal(HttpStatusCode.PreconditionFailed,stale.StatusCode);
  using var resume=await Send(HttpMethod.Put,$"/api/v1/platform/tenants/{tenant.CompanyId}/status",new TenantStateRequest(true,inactive.Version),platform.Token);Assert.Equal(HttpStatusCode.OK,resume.StatusCode);
  using var stillOld=await Send(HttpMethod.Get,"/api/v1/auth/me",token:tokens.AccessToken);Assert.Equal(HttpStatusCode.Unauthorized,stillOld.StatusCode);
  using var again=await Send(HttpMethod.Post,"/api/v1/auth/login",new{companyId=tenant.CompanyId,username="admin",password});Assert.Equal(HttpStatusCode.OK,again.StatusCode);
  Assert.Equal(1,Convert.ToInt32(await Scalar("SELECT COUNT(*) FROM sec.AppUser WHERE CompanyID=@c",("@c",tenant.CompanyId))));
  using var logout=await Send(HttpMethod.Post,"/api/v1/platform/logout",token:platform.Token);Assert.Equal(HttpStatusCode.NoContent,logout.StatusCode);using var loggedOut=await Send(HttpMethod.Get,"/api/v1/platform/tenants",token:platform.Token);Assert.Equal(HttpStatusCode.Unauthorized,loggedOut.StatusCode);
 }
 [AuthIntegrationFact]public async Task Saas_Branding_Is_Isolated_Versioned_And_Only_Editable_By_Granted_Company_Admin(){
  await Init();var a=await Company();var b=await Company();var ua=await NewUser(a,"COMPANY_BRANDING_READ","COMPANY_BRANDING_MANAGE","BRANCH_ALL_ACCESS");var ub=await NewUser(b,"COMPANY_BRANDING_READ","COMPANY_BRANDING_MANAGE","BRANCH_ALL_ACCESS");var ta=(await Login(ua)).AccessToken;var tb=(await Login(ub)).AccessToken;
  using var get=await Send(HttpMethod.Get,"/api/v1/company/branding",token:ta);Assert.Equal(HttpStatusCode.OK,get.StatusCode);var request=new BrandingRequest("Company Alpha","Alpha address","123","alpha@example.test","https://example.test","TAX-A",null);
  using var missing=await Send(HttpMethod.Put,"/api/v1/company/branding",request,ta);Assert.Equal((HttpStatusCode)428,missing.StatusCode);
  using var save=await Send(HttpMethod.Put,"/api/v1/company/branding",request,ta,get.Headers.ETag!.ToString());Assert.Equal(HttpStatusCode.OK,save.StatusCode);var saved=(await save.Content.ReadFromJsonAsync<BrandingView>())!;Assert.Equal("Alpha address",saved.Address);
  using var stale=await Send(HttpMethod.Put,"/api/v1/company/branding",request with{Phone="456"},ta,get.Headers.ETag!.ToString());Assert.Equal(HttpStatusCode.PreconditionFailed,stale.StatusCode);
  using var other=await Send(HttpMethod.Get,"/api/v1/company/branding?companyId="+a,token:tb);Assert.NotEqual("Company Alpha",(await other.Content.ReadFromJsonAsync<BrandingView>())!.DisplayName);
  var reader=await NewUser(a,"COMPANY_BRANDING_READ","BRANCH_ALL_ACCESS");using var forbidden=await Send(HttpMethod.Put,"/api/v1/company/branding",request,(await Login(reader)).AccessToken,"\""+saved.Version+"\"");Assert.Equal(HttpStatusCode.Forbidden,forbidden.StatusCode);
  using var svg=await Send(HttpMethod.Put,"/api/v1/company/branding",request with{LogoDataUrl="data:image/svg+xml;base64,PHN2Zy8+"},ta,"\""+saved.Version+"\"");Assert.Equal(HttpStatusCode.BadRequest,svg.StatusCode);
  var role=await NewUser(b,"AUTH_USERS_READ","AUTH_USERS_MANAGE","AUTH_ROLES_MANAGE","AUTH_USER_ROLES_MANAGE","BRANCH_ALL_ACCESS");using var foreignRole=await Send(HttpMethod.Post,$"/api/v1/security/users/{ua.Id}/roles",new{roleId=role.Role},(await Login(role)).AccessToken);Assert.Equal(HttpStatusCode.NotFound,foreignRole.StatusCode);
 }
 [AuthIntegrationFact]public async Task Saas_Print_Requires_Separate_Format_Grants_And_Returns_Own_Company_Branding(){
  var f=await AssignmentFixture();var read=await NewUser(f.Company,"OPS_SHIPMENTS_READ");var qr=await NewUser(f.Company,"OPS_SHIPMENTS_READ","OPS_PRINT_QR");var waybill=await NewUser(f.Company,"OPS_SHIPMENTS_READ","OPS_PRINT_WAYBILL");
  using var denied=await Send(HttpMethod.Post,"/api/v1/shipment-tools/documents",new[]{f.First.TrackingNo},(await Login(read)).AccessToken);Assert.Equal(HttpStatusCode.Forbidden,denied.StatusCode);
  var tq=(await Login(qr)).AccessToken;using var labels=await Send(HttpMethod.Post,"/api/v1/shipment-tools/documents?mode=qr",new[]{f.First.TrackingNo},tq);Assert.Equal(HttpStatusCode.OK,labels.StatusCode);Assert.NotNull((await labels.Content.ReadFromJsonAsync<LogisticsERP.Application.Tracking.ShipmentDocument[]>())![0].Branding);
  using var noWaybill=await Send(HttpMethod.Post,"/api/v1/shipment-tools/documents?mode=waybill",new[]{f.First.TrackingNo},tq);Assert.Equal(HttpStatusCode.Forbidden,noWaybill.StatusCode);
  var tw=(await Login(waybill)).AccessToken;using var bills=await Send(HttpMethod.Post,"/api/v1/shipment-tools/documents?mode=waybill",new[]{f.First.TrackingNo},tw);Assert.Equal(HttpStatusCode.OK,bills.StatusCode);using var noQr=await Send(HttpMethod.Post,"/api/v1/shipment-tools/documents?mode=qr",new[]{f.First.TrackingNo},tw);Assert.Equal(HttpStatusCode.Forbidden,noQr.StatusCode);
 }
}
public sealed class SaasValidationTests {
 [Theory][InlineData("data:image/svg+xml;base64,PHN2Zy8+")][InlineData("https://example.test/logo.png")][InlineData("data:image/png;base64,bad")]
 public void Unsafe_Or_Invalid_Logos_Are_Rejected(string logo)=>Assert.NotNull(TenantService.ValidateBranding(new("Company",null,null,null,null,null,logo)));
 [Fact]public void Print_Identity_Accepts_Valid_Png_And_Rejects_Script_Urls(){var png="data:image/png;base64,iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAIAAACQd1PeAAAADElEQVR4nGP4//8/AAX+Av4N70a4AAAAAElFTkSuQmCC";Assert.Null(TenantService.ValidateBranding(new("Company",null,null,null,null,null,png)));Assert.NotNull(TenantService.ValidateBranding(new("Company",null,null,null,"javascript:alert(1)",null,null)));}
}
