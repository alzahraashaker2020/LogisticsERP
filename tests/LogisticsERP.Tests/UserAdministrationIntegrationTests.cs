using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using LogisticsERP.Application.Security;
using Xunit;
namespace LogisticsERP.Tests;
public sealed partial class AdvancedAuthIntegrationTests {
 async Task<(User User,string Token)> AdministrationActor(long company){var u=await NewUser(company,Codes.Append("BRANCH_ALL_ACCESS").ToArray());return(u,(await Login(u)).AccessToken);}
 async Task<(UserAdministrationInfo Value,string Tag)> AdministrationUser(long id,string token){using var r=await Send(HttpMethod.Get,$"/api/v1/security/users/{id}",token:token);Assert.Equal(HttpStatusCode.OK,r.StatusCode);Assert.Equal("no-store",r.Headers.CacheControl!.ToString());return((await r.Content.ReadFromJsonAsync<UserAdministrationInfo>())!,r.Headers.ETag!.ToString());}
 async Task<(RoleAdministrationInfo Value,string Tag)> AdministrationRole(long id,string token){using var r=await Send(HttpMethod.Get,$"/api/v1/security/roles/{id}",token:token);Assert.Equal(HttpStatusCode.OK,r.StatusCode);return((await r.Content.ReadFromJsonAsync<RoleAdministrationInfo>())!,r.Headers.ETag!.ToString());}
 [AuthIntegrationFact]public async Task UserAdministration_Details_Expose_Only_Safe_Fields_And_Duplicate_Create_Is_409(){
  await Init();var actor=await AdministrationActor(await Company());var info=await AdministrationUser(actor.User.Id,actor.Token);Assert.Contains("BRANCH_ALL_ACCESS",info.Value.Permissions);Assert.Contains(actor.User.Role,info.Value.RoleIds);
  using var detail=await Send(HttpMethod.Get,$"/api/v1/security/users/{actor.User.Id}",token:actor.Token);var json=await detail.Content.ReadAsStringAsync();using var parsed=JsonDocument.Parse(json);Assert.DoesNotContain(parsed.RootElement.EnumerateObject(),p=>p.Name.Contains("password",StringComparison.OrdinalIgnoreCase));Assert.DoesNotContain(actor.User.Password,json,StringComparison.Ordinal);Assert.DoesNotContain("securityStamp",json,StringComparison.OrdinalIgnoreCase);Assert.DoesNotContain("lockedUntil",json,StringComparison.OrdinalIgnoreCase);
  using var repeat=await Send(HttpMethod.Post,"/api/v1/security/users",new CreateUserRequest(actor.User.Company,actor.User.Name,null,actor.User.Password),actor.Token);Assert.Equal(HttpStatusCode.Conflict,repeat.StatusCode);
  using var duplicate=await Send(HttpMethod.Post,"/api/v1/security/roles",new CreateRoleRequest(actor.User.Company,actor.User.Name,"Duplicate"),actor.Token);Assert.Equal(HttpStatusCode.Conflict,duplicate.StatusCode);
 }
 [AuthIntegrationFact]public async Task UserAdministration_Settings_Require_Version_And_Revoke_Old_Jwt_And_Refresh(){
  await Init();var actor=await AdministrationActor(await Company());var target=await NewUser(actor.User.Company);var tokens=await Login(target);var current=await AdministrationUser(target.Id,actor.Token);
  using var missing=await Send(HttpMethod.Put,$"/api/v1/security/users/{target.Id}/settings",new UserSettingsRequest("test@example.invalid",true),actor.Token);Assert.Equal((HttpStatusCode)428,missing.StatusCode);
  using var changed=await Send(HttpMethod.Put,$"/api/v1/security/users/{target.Id}/settings",new UserSettingsRequest("test@example.invalid",true),actor.Token,current.Tag);Assert.Equal(HttpStatusCode.OK,changed.StatusCode);
  using var stale=await Send(HttpMethod.Put,$"/api/v1/security/users/{target.Id}/settings",new UserSettingsRequest(null,true),actor.Token,current.Tag);Assert.Equal(HttpStatusCode.PreconditionFailed,stale.StatusCode);
  using var jwt=await Send(HttpMethod.Get,"/api/v1/auth/me",token:tokens.AccessToken);Assert.Equal(HttpStatusCode.Unauthorized,jwt.StatusCode);using var refresh=await Refresh(tokens.RefreshToken);Assert.Equal(HttpStatusCode.Unauthorized,refresh.StatusCode);
  Assert.Equal("test@example.invalid",(await AdministrationUser(target.Id,actor.Token)).Value.Email);
 }
 [AuthIntegrationFact]public async Task UserAdministration_Replacing_Roles_Removes_Old_Grants_And_Invalidates_Sessions(){
  await Init();var actor=await AdministrationActor(await Company());var target=await NewUser(actor.User.Company,"AUTH_USERS_READ","BRANCH_ALL_ACCESS");var replacement=await NewUser(actor.User.Company,"OPS_REPORTS_READ");var oldTokens=await Login(target);var current=await AdministrationUser(target.Id,actor.Token);
  using var changed=await Send(HttpMethod.Put,$"/api/v1/security/users/{target.Id}/roles",new UserRolesRequest([replacement.Role]),actor.Token,current.Tag);Assert.Equal(HttpStatusCode.OK,changed.StatusCode);
  var value=(await changed.Content.ReadFromJsonAsync<UserAdministrationInfo>())!;Assert.Equal([replacement.Role],value.RoleIds);Assert.DoesNotContain("AUTH_USERS_READ",value.Permissions);
  using var old=await Send(HttpMethod.Get,"/api/v1/auth/me",token:oldTokens.AccessToken);Assert.Equal(HttpStatusCode.Unauthorized,old.StatusCode);
  var fresh=await Login(target);using var denied=await Send(HttpMethod.Get,"/api/v1/security/users",token:fresh.AccessToken);Assert.Equal(HttpStatusCode.Forbidden,denied.StatusCode);using var allowed=await Send(HttpMethod.Get,"/api/v1/reports/operations/summary",token:fresh.AccessToken);Assert.Equal(HttpStatusCode.OK,allowed.StatusCode);
 }
 [AuthIntegrationFact]public async Task UserAdministration_Role_Changes_Revoke_Members_And_Reject_Unknown_Permissions(){
  await Init();var actor=await AdministrationActor(await Company());var target=await NewUser(actor.User.Company,"OPS_REPORTS_READ");var oldTokens=await Login(target);var role=await AdministrationRole(target.Role,actor.Token);
  using var invalid=await Send(HttpMethod.Put,$"/api/v1/security/roles/{target.Role}/settings",new RoleSettingsRequest("Changed",true,["DOES_NOT_EXIST"]),actor.Token,role.Tag);Assert.Equal(HttpStatusCode.BadRequest,invalid.StatusCode);
  using var changed=await Send(HttpMethod.Put,$"/api/v1/security/roles/{target.Role}/settings",new RoleSettingsRequest("Changed",true,["BRANCH_ALL_ACCESS"]),actor.Token,role.Tag);Assert.Equal(HttpStatusCode.OK,changed.StatusCode);Assert.False((await changed.Content.ReadFromJsonAsync<RoleAdministrationInfo>())!.CurrentSessionRevoked);
  using var jwt=await Send(HttpMethod.Get,"/api/v1/auth/me",token:oldTokens.AccessToken);Assert.Equal(HttpStatusCode.Unauthorized,jwt.StatusCode);
  using var stale=await Send(HttpMethod.Put,$"/api/v1/security/roles/{target.Role}/settings",new RoleSettingsRequest("Lost update",true,role.Value.Permissions),actor.Token,role.Tag);Assert.Equal(HttpStatusCode.PreconditionFailed,stale.StatusCode);
 }
 [AuthIntegrationFact]public async Task UserAdministration_Password_Reset_Revokes_Sessions_Rejects_Weak_And_Self_Reset(){
  await Init();var actor=await AdministrationActor(await Company());var target=await NewUser(actor.User.Company);var tokens=await Login(target);var user=await AdministrationUser(target.Id,actor.Token);var password="Aa1!"+Convert.ToBase64String(RandomNumberGenerator.GetBytes(24));
  using var weak=await Send(HttpMethod.Post,$"/api/v1/security/users/{target.Id}/reset-password",new ResetUserPasswordRequest("weak"),actor.Token,user.Tag);Assert.Equal(HttpStatusCode.BadRequest,weak.StatusCode);
  using var changed=await Send(HttpMethod.Post,$"/api/v1/security/users/{target.Id}/reset-password",new ResetUserPasswordRequest(password),actor.Token,user.Tag);Assert.Equal(HttpStatusCode.OK,changed.StatusCode);
  using var oldJwt=await Send(HttpMethod.Get,"/api/v1/auth/me",token:tokens.AccessToken);Assert.Equal(HttpStatusCode.Unauthorized,oldJwt.StatusCode);using var oldRefresh=await Refresh(tokens.RefreshToken);Assert.Equal(HttpStatusCode.Unauthorized,oldRefresh.StatusCode);
  using var oldLogin=await LoginResponse(target);Assert.Equal(HttpStatusCode.Unauthorized,oldLogin.StatusCode);using var fresh=await LoginResponse(target,password);Assert.Equal(HttpStatusCode.OK,fresh.StatusCode);
  var self=await AdministrationUser(actor.User.Id,actor.Token);using var own=await Send(HttpMethod.Post,$"/api/v1/security/users/{actor.User.Id}/reset-password",new ResetUserPasswordRequest(password),actor.Token,self.Tag);Assert.Equal(HttpStatusCode.BadRequest,own.StatusCode);
 }
 [AuthIntegrationFact]public async Task UserAdministration_Last_Administrator_Cannot_Be_Removed_Through_New_Or_Legacy_Routes(){
  await Init();var actor=await AdministrationActor(await Company());var self=await AdministrationUser(actor.User.Id,actor.Token);var role=await AdministrationRole(actor.User.Role,actor.Token);
  using var removeRoles=await Send(HttpMethod.Put,$"/api/v1/security/users/{actor.User.Id}/roles",new UserRolesRequest([]),actor.Token,self.Tag);Assert.Equal(HttpStatusCode.Conflict,removeRoles.StatusCode);
  using var disableRole=await Send(HttpMethod.Put,$"/api/v1/security/roles/{actor.User.Role}/settings",new RoleSettingsRequest(role.Value.Name,false,role.Value.Permissions),actor.Token,role.Tag);Assert.Equal(HttpStatusCode.Conflict,disableRole.StatusCode);
  using var legacy=await Send(HttpMethod.Put,$"/api/v1/security/roles/{actor.User.Role}/permissions",new SetRolePermissionsRequest([]),actor.Token);Assert.Equal(HttpStatusCode.Conflict,legacy.StatusCode);
  var partial=await NewUser(actor.User.Company,"AUTH_USERS_MANAGE","BRANCH_ALL_ACCESS");var token=(await Login(partial)).AccessToken;using var deactivate=await Send(HttpMethod.Patch,$"/api/v1/security/users/{actor.User.Id}/active",new SetUserActiveRequest(false),token);Assert.Equal(HttpStatusCode.Conflict,deactivate.StatusCode);
  using var valid=await Send(HttpMethod.Get,"/api/v1/auth/me",token:actor.Token);Assert.Equal(HttpStatusCode.OK,valid.StatusCode);Assert.Equal(role.Value.Permissions,(await AdministrationRole(actor.User.Role,actor.Token)).Value.Permissions);
 }
 [AuthIntegrationFact]public async Task UserAdministration_Last_Real_Admin_Is_Protected_Even_When_Portal_User_Has_Admin_Roles(){
  await Init();var actor=await AdministrationActor(await Company());var portal=await NewUser(actor.User.Company,Codes.Append("BRANCH_ALL_ACCESS").ToArray());
  var agent=Convert.ToInt64(await Scalar("INSERT party.Agent(CompanyID,AgentCode,Name) VALUES(@c,N'PORTAL_ADMIN',N'Portal test');SELECT SCOPE_IDENTITY()",("@c",actor.User.Company)));
  await Scalar("INSERT sec.ApiUserPartyAccess(UserID,CompanyID,PartyType,AgentID,CreatedBy,ModifiedBy) VALUES(@u,@c,N'AGENT',@a,@actor,@actor)",("@u",portal.Id),("@c",actor.User.Company),("@a",agent),("@actor",actor.User.Id));
  var self=await AdministrationUser(actor.User.Id,actor.Token);using var remove=await Send(HttpMethod.Put,$"/api/v1/security/users/{actor.User.Id}/roles",new UserRolesRequest([]),actor.Token,self.Tag);Assert.Equal(HttpStatusCode.Conflict,remove.StatusCode);
 }
 [AuthIntegrationFact]public async Task UserAdministration_Concurrent_Role_Writes_Allow_One_Winner_And_Audit_Failure_Rolls_Back(){
  await Init();var actor=await AdministrationActor(await Company());var target=await NewUser(actor.User.Company,"OPS_REPORTS_READ");var role=await AdministrationRole(target.Role,actor.Token);
  var writes=await Task.WhenAll(Send(HttpMethod.Put,$"/api/v1/security/roles/{target.Role}/settings",new RoleSettingsRequest("A",true,role.Value.Permissions),actor.Token,role.Tag),Send(HttpMethod.Put,$"/api/v1/security/roles/{target.Role}/settings",new RoleSettingsRequest("B",true,role.Value.Permissions),actor.Token,role.Tag));try{Assert.Equal(1,writes.Count(x=>x.StatusCode==HttpStatusCode.OK));Assert.Equal(1,writes.Count(x=>x.StatusCode==HttpStatusCode.PreconditionFailed));}finally{foreach(var x in writes)x.Dispose();}
  var user=await AdministrationUser(target.Id,actor.Token);var tokens=await Login(target);user=await AdministrationUser(target.Id,actor.Token);var trigger="IT_AdminAudit_"+Guid.NewGuid().ToString("N");try{
   await Scalar($"CREATE TRIGGER sec.[{trigger}] ON sec.AuthSecurityEvent AFTER INSERT AS BEGIN IF EXISTS(SELECT 1 FROM inserted WHERE CompanyID={actor.User.Company} AND EventCode=N'ADMIN_USER_ROLES_REPLACED') THROW 51000,'Injected audit failure',1;END");
   using var failed=await Send(HttpMethod.Put,$"/api/v1/security/users/{target.Id}/roles",new UserRolesRequest([]),actor.Token,user.Tag);Assert.Equal(HttpStatusCode.InternalServerError,failed.StatusCode);
   Assert.Equal(user.Value.RoleIds,(await AdministrationUser(target.Id,actor.Token)).Value.RoleIds);using var valid=await Send(HttpMethod.Get,"/api/v1/auth/me",token:tokens.AccessToken);Assert.Equal(HttpStatusCode.OK,valid.StatusCode);
  }finally{await Scalar($"DROP TRIGGER IF EXISTS sec.[{trigger}]");}
 }
 [AuthIntegrationFact]public async Task UserAdministration_Foreign_Records_And_Unauthorized_Writes_Are_Denied(){
  await Init();var actor=await AdministrationActor(await Company());var foreign=await NewUser(await Company());foreach(var path in new[]{"users/"+foreign.Id,"roles/"+foreign.Role}){using var get=await Send(HttpMethod.Get,"/api/v1/security/"+path,token:actor.Token);Assert.Equal(HttpStatusCode.NotFound,get.StatusCode);}
  var user=await AdministrationUser(actor.User.Id,actor.Token);using var role=await Send(HttpMethod.Put,$"/api/v1/security/users/{actor.User.Id}/roles",new UserRolesRequest([foreign.Role]),actor.Token,user.Tag);Assert.Equal(HttpStatusCode.BadRequest,role.StatusCode);
  var denied=(await Login(await NewUser(actor.User.Company))).AccessToken;using var reset=await Send(HttpMethod.Post,$"/api/v1/security/users/{actor.User.Id}/reset-password",new ResetUserPasswordRequest("GoodPassword123!"),denied,user.Tag);Assert.Equal(HttpStatusCode.Forbidden,reset.StatusCode);
 }
}
