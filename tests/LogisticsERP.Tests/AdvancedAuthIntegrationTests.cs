using System.Data;
using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using LogisticsERP.Application.Security;
using Microsoft.Data.SqlClient;
using Microsoft.IdentityModel.Tokens;
using Xunit;

namespace LogisticsERP.Tests;

[Collection("Auth integration")]
public sealed partial class AdvancedAuthIntegrationTests : IDisposable
{
    readonly HttpClient http = new(new ApiEnvelopeHandler());
    readonly List<long> users = new();
    string connection = "";
    static string Env(string key) => Environment.GetEnvironmentVariable(key) ?? throw new InvalidOperationException("Missing " + key);
    static readonly string[] Codes = { "AUTH_USERS_READ", "AUTH_USERS_MANAGE", "AUTH_ROLES_READ", "AUTH_ROLES_MANAGE", "AUTH_USER_ROLES_MANAGE", "AUTH_AUDIT_READ" };
    async Task Init()
    {
        Assert.Equal("YES", Env("ERP_AUTH_INTEGRATION_ALLOW_WRITES"));
        connection = Environment.GetEnvironmentVariable("ERP_AUTH_FIXTURE_CONNECTION") ?? Env("ConnectionStrings__LogisticsERP");
        Assert.Equal("LogisticsERP_UpgradeValidation", new SqlConnectionStringBuilder(connection).InitialCatalog);
        Assert.Equal("LogisticsERP_UpgradeValidation", (string)(await Scalar("SELECT DB_NAME()"))!);
        http.BaseAddress = new Uri(Env("ERP_AUTH_INTEGRATION_URL"));
        Assert.True(http.BaseAddress.IsLoopback);
        http.Timeout = TimeSpan.FromSeconds(40);
    }
    async Task<object?> Scalar(string sql, params (string Name, object Value)[] values)
    {
        await using var c = new SqlConnection(connection); await c.OpenAsync();
        await using var cmd = new SqlCommand(sql, c) { CommandTimeout = 20 };
        foreach (var value in values) cmd.Parameters.AddWithValue(value.Name, value.Value);
        return await cmd.ExecuteScalarAsync();
    }
    async Task<long> Company() => Convert.ToInt64(await Scalar("INSERT core.Company(CompanyCode,Name) VALUES(@code,N'Isolated auth integration'); SELECT CAST(SCOPE_IDENTITY() AS bigint)", ("@code", "IT" + Guid.NewGuid().ToString("N")[..20])));
    sealed record User(long Id, long Company, long Role, string Name, string Password);
    async Task<User> NewUser(long company, params string[] permissions)
    {
        permissions=CompatiblePermissions(permissions);
        if (permissions.Any(p => p.StartsWith("OPS_") || p.StartsWith("CORE_") || p.StartsWith("PARTY_") || p.StartsWith("PRICE_") || p.StartsWith("FIN_"))) permissions = permissions.Append("BRANCH_ALL_ACCESS").Distinct().ToArray();
        string name = "it_" + Guid.NewGuid().ToString("N"), password = "Aa1!" + Convert.ToBase64String(RandomNumberGenerator.GetBytes(24));
        var id = Convert.ToInt64(await Scalar("INSERT sec.AppUser(CompanyID,Username) VALUES(@company,@name); SELECT CAST(SCOPE_IDENTITY() AS bigint)", ("@company", company), ("@name", name)));
        users.Add(id);
        await Scalar("INSERT sec.AuthCredential(UserID,PasswordHash) VALUES(@id,@hash)", ("@id", id), ("@hash", PasswordService.Hash(password)));
        var role = Convert.ToInt64(await Scalar("INSERT sec.Role(CompanyID,RoleCode,Name) VALUES(@company,@code,N'Integration role'); SELECT CAST(SCOPE_IDENTITY() AS bigint)", ("@company", company), ("@code", name)));
        await Scalar("INSERT sec.UserRole(UserID,RoleID) VALUES(@id,@role)", ("@id", id), ("@role", role));
        foreach (var code in permissions) await Scalar("INSERT sec.RolePermission(RoleID,PermissionID) SELECT @role,PermissionID FROM sec.Permission WHERE PermissionCode=@code", ("@role", role), ("@code", code));
        return new(id, company, role, name, password);
    }
    async Task<HttpResponseMessage> Send(HttpMethod method, string path, object? body = null, string? token = null,string? version=null)
    {
        using var request = new HttpRequestMessage(method, path);
        if (body != null) request.Content = JsonContent.Create(body);
        if (token != null) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if(version!=null)request.Headers.TryAddWithoutValidation("If-Match",version);
        return await http.SendAsync(request);
    }
    Task<HttpResponseMessage> LoginResponse(User u, string? password = null) => Send(HttpMethod.Post,"/api/v1/auth/login",new { companyId=u.Company,username=u.Name,password=password ?? u.Password });
    async Task<AuthTokens> Login(User u)
    {
        using var r = await LoginResponse(u); Assert.Equal(HttpStatusCode.OK,r.StatusCode);
        return (await r.Content.ReadFromJsonAsync<AuthTokens>())!;
    }
    Task<HttpResponseMessage> Refresh(string token) => Send(HttpMethod.Post,"/api/v1/auth/refresh",new { refreshToken=token });
    static byte[] Hash(string token) => SHA256.HashData(Encoding.UTF8.GetBytes(token));
    async Task<long> ActiveTokens(long id) => Convert.ToInt64(await Scalar("SELECT COUNT_BIG(*) FROM sec.AuthRefreshToken WHERE UserID=@id AND RevokedAt IS NULL",("@id",id)));

    [AuthIntegrationFact]
    public async Task Five_Failures_Lock_Account_And_Expiry_Allows_Login()
    {
        await Init(); var u=await NewUser(await Company());
        for(int i=0;i<5;i++) { using var r=await LoginResponse(u,"WrongPassword1!"); Assert.Equal(HttpStatusCode.Unauthorized,r.StatusCode); }
        using var locked=await LoginResponse(u); Assert.Equal(HttpStatusCode.TooManyRequests,locked.StatusCode);
        Assert.Equal(5L,Convert.ToInt64(await Scalar("SELECT COUNT_BIG(*) FROM sec.AuthSecurityEvent WHERE UserID=@id AND EventCode=N'LOGIN_FAILED'",("@id",u.Id))));
        await Scalar("UPDATE sec.AuthCredential SET LockedUntil=DATEADD(second,-60,SYSUTCDATETIME()) WHERE UserID=@id",("@id",u.Id));
        await Login(u);
        Assert.Equal(0,Convert.ToInt32(await Scalar("SELECT FailedCount FROM sec.AuthCredential WHERE UserID=@id",("@id",u.Id))));
    }
    [AuthIntegrationFact]
    public async Task Inactive_And_Missing_Credential_Accounts_Cannot_Login()
    {
        await Init(); var company=await Company(); var u=await NewUser(company);
        await Scalar("UPDATE sec.AppUser SET IsActive=0 WHERE UserID=@id",("@id",u.Id));
        using var r=await LoginResponse(u); Assert.Equal(HttpStatusCode.Unauthorized,r.StatusCode);
        var name="missing_"+Guid.NewGuid().ToString("N");
        var id=Convert.ToInt64(await Scalar("INSERT sec.AppUser(CompanyID,Username) VALUES(@company,@name); SELECT SCOPE_IDENTITY()",("@company",company),("@name",name)));
        users.Add(id);
        using var missing=await LoginResponse(new(id,company,0,name,"AnyPassword1!")); Assert.Equal(HttpStatusCode.Unauthorized,missing.StatusCode);
    }
    [AuthIntegrationFact]
    public async Task Expired_Wrong_Issuer_And_Wrong_Audience_Jwt_Are_Rejected()
    {
        await Init(); var u=await NewUser(await Company()); var original=await Login(u);
        var jwt=new JwtSecurityTokenHandler().ReadJwtToken(original.AccessToken);
        foreach(var variant in new[]{"expired","issuer","audience"})
        {
            var end=variant=="expired"?DateTime.UtcNow.AddMinutes(-2):DateTime.UtcNow.AddMinutes(15);
            var signed=new JwtSecurityToken(variant=="issuer"?"wrong":jwt.Issuer,variant=="audience"?"wrong":jwt.Audiences.Single(),jwt.Claims.Where(c=>c.Type is not "exp" and not "nbf" and not "iat" and not "iss" and not "aud"),DateTime.UtcNow.AddMinutes(-20),end,new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(Env("Jwt__SigningKey"))),SecurityAlgorithms.HmacSha256));
            using var r=await Send(HttpMethod.Get,"/api/v1/auth/me",token:new JwtSecurityTokenHandler().WriteToken(signed)); Assert.Equal(HttpStatusCode.Unauthorized,r.StatusCode);
        }
    }
    [AuthIntegrationFact]
    public async Task Deactivation_And_Stamp_Change_Invalidate_Access()
    {
        await Init(); var u=await NewUser(await Company()); var t=await Login(u);
        await Scalar("UPDATE sec.AuthCredential SET SecurityStamp=NEWID() WHERE UserID=@id",("@id",u.Id));
        using var stale=await Send(HttpMethod.Get,"/api/v1/auth/me",token:t.AccessToken); Assert.Equal(HttpStatusCode.Unauthorized,stale.StatusCode);
        var next=await Login(u); await Scalar("UPDATE sec.AppUser SET IsActive=0 WHERE UserID=@id",("@id",u.Id));
        using var inactive=await Send(HttpMethod.Get,"/api/v1/auth/me",token:next.AccessToken); Assert.Equal(HttpStatusCode.Unauthorized,inactive.StatusCode);
        using var refresh=await Refresh(next.RefreshToken); Assert.Equal(HttpStatusCode.Unauthorized,refresh.StatusCode);
    }
    [AuthIntegrationFact]
    public async Task Refresh_Is_Hashed_Rotates_With_Link_And_Family_Replay_Is_Persisted()
    {
        await Init(); var u=await NewUser(await Company()); var first=await Login(u);
        var oldHash=Hash(first.RefreshToken);
        Assert.Equal(32,Convert.ToInt32(await Scalar("SELECT DATALENGTH(TokenHash) FROM sec.AuthRefreshToken WHERE UserID=@id AND TokenHash=@hash",("@id",u.Id),("@hash",oldHash))));
        using var r=await Refresh(first.RefreshToken); Assert.Equal(HttpStatusCode.OK,r.StatusCode); var next=(await r.Content.ReadFromJsonAsync<AuthTokens>())!;
        Assert.Equal(1L,Convert.ToInt64(await Scalar("SELECT COUNT_BIG(*) FROM sec.AuthRefreshToken old JOIN sec.AuthRefreshToken next ON old.ReplacedByTokenID=next.TokenID AND old.FamilyID=next.FamilyID WHERE old.TokenHash=@old AND next.TokenHash=@next AND old.RevokedAt IS NOT NULL AND next.RevokedAt IS NULL",("@old",oldHash),("@next",Hash(next.RefreshToken)))));
        using var replay=await Refresh(first.RefreshToken); Assert.Equal(HttpStatusCode.Unauthorized,replay.StatusCode); Assert.Equal(0L,await ActiveTokens(u.Id));
    }
    [AuthIntegrationFact]
    public async Task Unknown_Malformed_And_Expired_Refresh_Are_Rejected()
    {
        await Init();
        foreach(var raw in new[]{"",new string('x',513),"unknown"}) { using var r=await Refresh(raw); Assert.Equal(HttpStatusCode.Unauthorized,r.StatusCode); }
        var u=await NewUser(await Company()); var t=await Login(u);
        await Scalar("UPDATE sec.AuthRefreshToken SET ExpiresAt=DATEADD(minute,-1,SYSUTCDATETIME()) WHERE TokenHash=@hash",("@hash",Hash(t.RefreshToken)));
        using var expired=await Refresh(t.RefreshToken); Assert.Equal(HttpStatusCode.Unauthorized,expired.StatusCode);
    }
    [AuthIntegrationFact]
    public async Task Concurrent_Refresh_Has_One_Winner_And_Revokes_That_Family()
    {
        await Init(); var u=await NewUser(await Company()); var t=await Login(u);
        var results=await Task.WhenAll(Refresh(t.RefreshToken),Refresh(t.RefreshToken));
        try
        {
            Assert.Single(results,r=>r.StatusCode==HttpStatusCode.OK); Assert.Single(results,r=>r.StatusCode==HttpStatusCode.Unauthorized);
            var winner=(await results.Single(r=>r.StatusCode==HttpStatusCode.OK).Content.ReadFromJsonAsync<AuthTokens>())!;
            using var replay=await Refresh(winner.RefreshToken); Assert.Equal(HttpStatusCode.Unauthorized,replay.StatusCode);
            Assert.Equal(0L,await ActiveTokens(u.Id));
        }
        finally { foreach(var r in results) r.Dispose(); }
    }
    [AuthIntegrationFact]
    public async Task Logout_Requires_Auth_Cannot_Revoke_Other_User_And_Preserves_Independent_Session()
    {
        await Init(); var company=await Company(); var u=await NewUser(company); var other=await NewUser(company);
        var a=await Login(u); var independent=await Login(u); var b=await Login(other);
        using var anonymous=await Send(HttpMethod.Post,"/api/v1/auth/logout",new{refreshToken=a.RefreshToken}); Assert.Equal(HttpStatusCode.Unauthorized,anonymous.StatusCode);
        using var foreign=await Send(HttpMethod.Post,"/api/v1/auth/logout",new{refreshToken=b.RefreshToken},a.AccessToken); Assert.Equal(HttpStatusCode.NotFound,foreign.StatusCode);
        using var logout=await Send(HttpMethod.Post,"/api/v1/auth/logout",new{refreshToken=a.RefreshToken},a.AccessToken); Assert.Equal(HttpStatusCode.NoContent,logout.StatusCode);
        using var own=await Refresh(independent.RefreshToken); Assert.Equal(HttpStatusCode.OK,own.StatusCode);
        using var theirs=await Refresh(b.RefreshToken); Assert.Equal(HttpStatusCode.OK,theirs.StatusCode);
    }
    [AuthIntegrationFact]
    public async Task All_Six_Policies_Reject_User_Without_Permission()
    {
        await Init(); var u=await NewUser(await Company()); var t=await Login(u);
        var probes=new (HttpMethod Method,string Path,object? Body)[]{
            (HttpMethod.Get,"/api/v1/security/users",null),
            (HttpMethod.Post,"/api/v1/security/users",new{companyId=u.Company,username="denied",password="AnyPassword1!"}),
            (HttpMethod.Get,"/api/v1/security/roles",null),
            (HttpMethod.Post,"/api/v1/security/roles",new{companyId=u.Company,roleCode="DENIED",name="Denied"}),
            (HttpMethod.Post,$"/api/v1/security/users/{u.Id}/roles",new{roleId=u.Role}),
            (HttpMethod.Get,"/api/v1/security/audit",null)};
        foreach(var p in probes) { using var r=await Send(p.Method,p.Path,p.Body,t.AccessToken); Assert.Equal(HttpStatusCode.Forbidden,r.StatusCode); }
    }
    [AuthIntegrationFact]
    public async Task Read_Permissions_Do_Not_Grant_Write_And_Inactive_Role_Is_Immediate()
    {
        await Init(); var u=await NewUser(await Company(),"AUTH_USERS_READ","AUTH_ROLES_READ","AUTH_AUDIT_READ"); var t=await Login(u);
        foreach(var path in new[]{"users","roles","permissions","audit"}) { using var r=await Send(HttpMethod.Get,"/api/v1/security/"+path,token:t.AccessToken); Assert.Equal(HttpStatusCode.OK,r.StatusCode); }
        using var write=await Send(HttpMethod.Patch,$"/api/v1/security/users/{u.Id}/active",new{isActive=true},t.AccessToken); Assert.Equal(HttpStatusCode.Forbidden,write.StatusCode);
        await Scalar("UPDATE sec.Role SET IsActive=0 WHERE RoleID=@id",("@id",u.Role));
        using var revoked=await Send(HttpMethod.Get,"/api/v1/security/users",token:t.AccessToken); Assert.Equal(HttpStatusCode.Forbidden,revoked.StatusCode);
    }
    [AuthIntegrationFact]
    public async Task Permission_Removal_Is_Immediate_Even_With_Existing_Jwt_Claim()
    {
        await Init(); var u=await NewUser(await Company(),"AUTH_USERS_READ"); var t=await Login(u);
        await Scalar("UPDATE sec.RolePermission SET IsActive=0 WHERE RoleID=@id",("@id",u.Role));
        using var r=await Send(HttpMethod.Get,"/api/v1/security/users",token:t.AccessToken); Assert.Equal(HttpStatusCode.Forbidden,r.StatusCode);
    }
    [AuthIntegrationFact]
    public async Task Inactive_Permission_Denies_Existing_Jwt()
    {
        await Init(); var u=await NewUser(await Company(),"AUTH_USERS_READ"); var t=await Login(u);
        var original=(bool)(await Scalar("SELECT IsActive FROM sec.Permission WHERE PermissionCode=N'AUTH_USERS_READ'"))!;
        try
        {
            await Scalar("UPDATE sec.Permission SET IsActive=0 WHERE PermissionCode=N'AUTH_USERS_READ'");
            using var r=await Send(HttpMethod.Get,"/api/v1/security/users",token:t.AccessToken); Assert.Equal(HttpStatusCode.Forbidden,r.StatusCode);
        }
        finally { await Scalar("UPDATE sec.Permission SET IsActive=@active WHERE PermissionCode=N'AUTH_USERS_READ'",("@active",original)); }
    }
    [AuthIntegrationFact]
    public async Task Authorized_Deactivation_Revokes_Target_And_Rejects_Self_Deactivation()
    {
        await Init(); var company=await Company(); var admin=await NewUser(company,"AUTH_USERS_MANAGE"); var target=await NewUser(company); var actor=await Login(admin); var previous=await Login(target);
        using var self=await Send(HttpMethod.Patch,$"/api/v1/security/users/{admin.Id}/active",new{isActive=false},actor.AccessToken); Assert.Equal(HttpStatusCode.BadRequest,self.StatusCode);
        using var change=await Send(HttpMethod.Patch,$"/api/v1/security/users/{target.Id}/active",new{isActive=false},actor.AccessToken); Assert.Equal(HttpStatusCode.NoContent,change.StatusCode);
        using var access=await Send(HttpMethod.Get,"/api/v1/auth/me",token:previous.AccessToken); Assert.Equal(HttpStatusCode.Unauthorized,access.StatusCode);
        using var refresh=await Refresh(previous.RefreshToken); Assert.Equal(HttpStatusCode.Unauthorized,refresh.StatusCode);
        Assert.Equal(0L,await ActiveTokens(target.Id));
    }
    [AuthIntegrationFact]
    public async Task Company_Isolation_Protects_Lists_And_Foreign_Writes()
    {
        await Init(); var company=await Company(); var foreignCompany=await Company(); var admin=await NewUser(company,Codes); var foreign=await NewUser(foreignCompany); var t=await Login(admin);
        using var list=await Send(HttpMethod.Get,"/api/v1/security/users",token:t.AccessToken); Assert.Equal(HttpStatusCode.OK,list.StatusCode);
        var rows=(await list.Content.ReadFromJsonAsync<JsonElement>()).EnumerateArray().ToArray(); Assert.Single(rows); Assert.Equal(admin.Id,rows[0].GetProperty("userId").GetInt64());
        using var activate=await Send(HttpMethod.Patch,$"/api/v1/security/users/{foreign.Id}/active",new{isActive=false},t.AccessToken); Assert.Equal(HttpStatusCode.NotFound,activate.StatusCode);
        using var role=await Send(HttpMethod.Put,$"/api/v1/security/roles/{foreign.Role}/permissions",new{permissions=Codes},t.AccessToken); Assert.Equal(HttpStatusCode.NotFound,role.StatusCode);
        using var assign=await Send(HttpMethod.Post,$"/api/v1/security/users/{foreign.Id}/roles",new{roleId=admin.Role},t.AccessToken); Assert.Equal(HttpStatusCode.NotFound,assign.StatusCode);
        using var mismatched=await Send(HttpMethod.Post,"/api/v1/security/users",new{companyId=foreignCompany,username="foreign",password="AnyPassword1!"},t.AccessToken); Assert.Equal(HttpStatusCode.Forbidden,mismatched.StatusCode);
        Assert.True((bool)(await Scalar("SELECT IsActive FROM sec.AppUser WHERE UserID=@id",("@id",foreign.Id)))!);
    }
    [AuthIntegrationFact]
    public async Task Authorized_User_Creation_Works_With_Deployed_Audit_Triggers()
    {
        await Init(); var u=await NewUser(await Company(),Codes); var t=await Login(u);
        var name="new_"+Guid.NewGuid().ToString("N");
        using var r=await Send(HttpMethod.Post,"/api/v1/security/users",new{companyId=u.Company,username=name,password="AnyPassword1!"},t.AccessToken);
        Assert.Equal(HttpStatusCode.Created,r.StatusCode);
        var id=(await r.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("userId").GetInt64(); users.Add(id);
        Assert.Equal(1L,Convert.ToInt64(await Scalar("SELECT COUNT_BIG(*) FROM sec.AppUser u JOIN sec.AuthCredential ac ON ac.UserID=u.UserID WHERE u.UserID=@id AND u.CompanyID=@company AND u.Username=@name",("@id",id),("@company",u.Company),("@name",name))));
        Assert.Equal(1L,Convert.ToInt64(await Scalar("SELECT COUNT_BIG(*) FROM sec.AuthSecurityEvent WHERE UserID=@id AND CompanyID=@company AND EventCode=N'USER_CREATED'",("@id",id),("@company",u.Company))));
        await Login(new User(id,u.Company,0,name,"AnyPassword1!"));
    }
    [AuthIntegrationFact]
    public async Task Authorized_Role_Creation_Works_With_Deployed_Audit_Triggers()
    {
        await Init(); var u=await NewUser(await Company(),Codes); var t=await Login(u);
        var code="new_"+Guid.NewGuid().ToString("N");
        using var r=await Send(HttpMethod.Post,"/api/v1/security/roles",new{companyId=u.Company,roleCode=code,name="Integration role"},t.AccessToken); Assert.Equal(HttpStatusCode.Created,r.StatusCode);
        var id=(await r.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("roleId").GetInt64();
        Assert.Equal(1L,Convert.ToInt64(await Scalar("SELECT COUNT_BIG(*) FROM sec.Role WHERE RoleID=@id AND CompanyID=@company AND RoleCode=@code",("@id",id),("@company",u.Company),("@code",code))));
        Assert.Equal(1L,Convert.ToInt64(await Scalar("SELECT COUNT_BIG(*) FROM sec.AuthSecurityEvent WHERE CompanyID=@company AND EventCode=N'ROLE_CREATED' AND Details=CONVERT(nvarchar(100),@id)",("@company",u.Company),("@id",id))));
    }
    [AuthIntegrationFact]
    public async Task Role_Assignment_And_Permission_Change_Revoke_Sessions()
    {
        await Init(); var company=await Company(); var admin=await NewUser(company,Codes); var target=await NewUser(company); var actor=await Login(admin); var old=await Login(target);
        using var assign=await Send(HttpMethod.Post,$"/api/v1/security/users/{target.Id}/roles",new{roleId=admin.Role},actor.AccessToken); Assert.Equal(HttpStatusCode.NoContent,assign.StatusCode);
        using var stale=await Send(HttpMethod.Get,"/api/v1/auth/me",token:old.AccessToken); Assert.Equal(HttpStatusCode.Unauthorized,stale.StatusCode);
        using var refresh=await Refresh(old.RefreshToken); Assert.Equal(HttpStatusCode.Unauthorized,refresh.StatusCode);
        var updated=await Login(target);
        using var permissions=await Send(HttpMethod.Put,$"/api/v1/security/roles/{target.Role}/permissions",new{permissions=new[]{"AUTH_USERS_READ"}},actor.AccessToken); Assert.Equal(HttpStatusCode.NoContent,permissions.StatusCode);
        using var changed=await Send(HttpMethod.Get,"/api/v1/auth/me",token:updated.AccessToken); Assert.Equal(HttpStatusCode.Unauthorized,changed.StatusCode);
        Assert.Equal(0L,await ActiveTokens(target.Id));
    }
    [AuthIntegrationFact]
    public async Task Password_Change_Revokes_All_Sessions_And_Rejects_Old_Password()
    {
        await Init(); var u=await NewUser(await Company()); var first=await Login(u); var second=await Login(u); var password="NewPassword1!"+Guid.NewGuid().ToString("N");
        using var changed=await Send(HttpMethod.Post,"/api/v1/auth/change-password",new{currentPassword=u.Password,newPassword=password},first.AccessToken); Assert.Equal(HttpStatusCode.NoContent,changed.StatusCode);
        foreach(var t in new[]{first,second}) { using var access=await Send(HttpMethod.Get,"/api/v1/auth/me",token:t.AccessToken); Assert.Equal(HttpStatusCode.Unauthorized,access.StatusCode); using var refresh=await Refresh(t.RefreshToken); Assert.Equal(HttpStatusCode.Unauthorized,refresh.StatusCode); }
        using var old=await LoginResponse(u); Assert.Equal(HttpStatusCode.Unauthorized,old.StatusCode);
        await Login(u with{Password=password}); Assert.Equal(1L,await ActiveTokens(u.Id));
    }
    [AuthIntegrationFact]
    public async Task Password_Change_Is_Atomic_When_Token_Revocation_Fails()
    {
        await Init(); var u=await NewUser(await Company()); var t=await Login(u);
        var before=(string)(await Scalar("SELECT PasswordHash FROM sec.AuthCredential WHERE UserID=@id",("@id",u.Id)))!;
        var stamp=(Guid)(await Scalar("SELECT SecurityStamp FROM sec.AuthCredential WHERE UserID=@id",("@id",u.Id)))!;
        var trigger="IT_FailRefresh_"+Guid.NewGuid().ToString("N");
        try
        {
            // Failure applies only to this disposable user in the isolated database.
            await Scalar($"CREATE TRIGGER sec.[{trigger}] ON sec.AuthRefreshToken AFTER UPDATE AS BEGIN IF EXISTS(SELECT 1 FROM inserted WHERE UserID={u.Id}) THROW 59090,'Integration injected revocation failure',1; END");
            using var changed=await Send(HttpMethod.Post,"/api/v1/auth/change-password",new{currentPassword=u.Password,newPassword="ChangedPassword1!"},t.AccessToken); Assert.Equal(HttpStatusCode.InternalServerError,changed.StatusCode);
            var after=(string)(await Scalar("SELECT PasswordHash FROM sec.AuthCredential WHERE UserID=@id",("@id",u.Id)))!;
            Assert.True(before==after,"Password changed despite revocation failure: updates were not atomic.");
            Assert.Equal(stamp,(Guid)(await Scalar("SELECT SecurityStamp FROM sec.AuthCredential WHERE UserID=@id",("@id",u.Id)))!);
            Assert.Equal(1L,await ActiveTokens(u.Id));
            using var stillValid=await Send(HttpMethod.Get,"/api/v1/auth/me",token:t.AccessToken); Assert.Equal(HttpStatusCode.OK,stillValid.StatusCode);
        }
        finally { await Scalar($"DROP TRIGGER IF EXISTS sec.[{trigger}]"); }
    }
    [AuthIntegrationFact]
    public async Task Concurrent_Password_Changes_Have_Exactly_One_Winner()
    {
        await Init(); var u=await NewUser(await Company()); var a=await Login(u); var b=await Login(u);
        var passwords=new[]{"FirstPassword1!"+Guid.NewGuid().ToString("N"),"SecondPassword1!"+Guid.NewGuid().ToString("N")};
        var responses=await Task.WhenAll(Send(HttpMethod.Post,"/api/v1/auth/change-password",new{currentPassword=u.Password,newPassword=passwords[0]},a.AccessToken),Send(HttpMethod.Post,"/api/v1/auth/change-password",new{currentPassword=u.Password,newPassword=passwords[1]},b.AccessToken));
        try
        {
            Assert.Single(responses,r=>r.StatusCode==HttpStatusCode.NoContent);
            var loser=responses.Single(r=>r.StatusCode!=HttpStatusCode.NoContent);
            Assert.Contains(loser.StatusCode,new[]{HttpStatusCode.Conflict,HttpStatusCode.BadRequest,HttpStatusCode.Unauthorized});
            var hash=(string)(await Scalar("SELECT PasswordHash FROM sec.AuthCredential WHERE UserID=@id",("@id",u.Id)))!;
            var winner=Array.FindIndex(responses,r=>r.StatusCode==HttpStatusCode.NoContent);
            Assert.True(PasswordService.Verify(passwords[winner],hash)); Assert.False(PasswordService.Verify(passwords[1-winner],hash));
            Assert.Equal(0L,await ActiveTokens(u.Id));
        }
        finally { foreach(var r in responses) r.Dispose(); }
    }
    [AuthIntegrationFact]
    public async Task Invalid_Password_Change_Leaves_Credentials_And_Sessions_Intact()
    {
        await Init(); var u=await NewUser(await Company()); var t=await Login(u);
        var original=(string)(await Scalar("SELECT PasswordHash FROM sec.AuthCredential WHERE UserID=@id",("@id",u.Id)))!;
        foreach(var body in new[]{new{currentPassword="WrongPassword1!",newPassword="ValidNewPassword1!"},new{currentPassword=u.Password,newPassword="weak"}})
        { using var r=await Send(HttpMethod.Post,"/api/v1/auth/change-password",body,t.AccessToken); Assert.Equal(HttpStatusCode.BadRequest,r.StatusCode); }
        Assert.True(original==(string)(await Scalar("SELECT PasswordHash FROM sec.AuthCredential WHERE UserID=@id",("@id",u.Id)))!);
        Assert.Equal(1L,await ActiveTokens(u.Id));
        using var me=await Send(HttpMethod.Get,"/api/v1/auth/me",token:t.AccessToken); Assert.Equal(HttpStatusCode.OK,me.StatusCode);
    }
    public void Dispose()
    {
        http.Dispose();
        if(users.Count==0 || new SqlConnectionStringBuilder(connection).InitialCatalog!="LogisticsERP_UpgradeValidation") return;
        using var c=new SqlConnection(connection); c.Open();
        foreach(var id in users) { using var cmd=new SqlCommand("UPDATE sec.AuthRefreshToken SET RevokedAt=COALESCE(RevokedAt,SYSUTCDATETIME()) WHERE UserID=@id",c); cmd.Parameters.AddWithValue("@id",id); cmd.ExecuteNonQuery(); }
    }
}

