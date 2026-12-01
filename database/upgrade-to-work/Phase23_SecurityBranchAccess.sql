IF DB_NAME()<>N'LogisticsERP_Test' THROW 61007,'Wrong work upgrade target.',1;
GO
SET ANSI_NULLS ON;SET QUOTED_IDENTIFIER ON;SET NOCOUNT ON;SET XACT_ABORT ON;
IF DB_NAME()<>N'LogisticsERP_Test' THROW 60901,'Deploy only to isolated integration database.',1;
BEGIN TRAN;
IF EXISTS(SELECT 1 FROM sys.security_policies WHERE name=N'ApiEmployeeBranchPolicy') DROP SECURITY POLICY sec.ApiEmployeeBranchPolicy;
INSERT sec.Permission(PermissionCode,Description)
 SELECT code,description FROM(VALUES(N'AUTH_USER_BRANCH_MANAGE',N'Manage employee branch assignment'),(N'BRANCH_ALL_ACCESS',N'Explicit company-wide branch supervision'),(N'SYSTEM_DIAGNOSTICS_READ',N'Read internal database diagnostics')) p(code,description)
 WHERE NOT EXISTS(SELECT 1 FROM sec.Permission WHERE PermissionCode=p.code);
IF OBJECT_ID(N'sec.ApiUserBranchAccess') IS NULL
 CREATE TABLE sec.ApiUserBranchAccess(UserID bigint NOT NULL PRIMARY KEY REFERENCES sec.AppUser(UserID),CompanyID bigint NOT NULL REFERENCES core.Company(CompanyID),BranchID bigint NOT NULL REFERENCES core.Branch(BranchID),IsActive bit NOT NULL DEFAULT 1,CreatedBy bigint NOT NULL REFERENCES sec.AppUser(UserID),CreatedAt datetime2(7) NOT NULL DEFAULT SYSUTCDATETIME(),ModifiedBy bigint NOT NULL REFERENCES sec.AppUser(UserID),ModifiedAt datetime2(7) NOT NULL DEFAULT SYSUTCDATETIME(),RowVersion rowversion);
IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'sec.AuthRefreshToken') AND name=N'IX_AuthRefresh_FamilyActive')
 CREATE INDEX IX_AuthRefresh_FamilyActive ON sec.AuthRefreshToken(UserID,FamilyID,RevokedAt,ExpiresAt);
GO
CREATE OR ALTER PROCEDURE sec.usp_ApiUserBranchScope @CompanyID bigint,@UserID bigint
AS
BEGIN
 SET NOCOUNT ON;
 SELECT b.BranchID,CAST(IIF(b.UserID IS NULL,0,1) AS bit) AS Assigned,
  CAST(IIF(b.IsActive=1 AND b.CompanyID=u.CompanyID AND branch.CompanyID=u.CompanyID,1,0) AS bit) AS IsActive,
  CAST(IIF(branch.IsActive=1,1,0) AS bit) AS BranchActive,
  CAST(IIF(EXISTS(SELECT 1 FROM sec.UserRole ur JOIN sec.Role r ON r.RoleID=ur.RoleID AND r.CompanyID=u.CompanyID AND r.IsActive=1 JOIN sec.RolePermission rp ON rp.RoleID=r.RoleID AND rp.IsActive=1 JOIN sec.Permission p ON p.PermissionID=rp.PermissionID AND p.IsActive=1 WHERE ur.UserID=u.UserID AND p.PermissionCode=N'BRANCH_ALL_ACCESS'),1,0) AS bit) AS AllBranches,b.RowVersion
 FROM sec.AppUser u LEFT JOIN sec.ApiUserBranchAccess b ON b.UserID=u.UserID
 LEFT JOIN core.Branch branch ON branch.BranchID=b.BranchID WHERE u.UserID=@UserID AND u.CompanyID=@CompanyID;
END;
GO
CREATE OR ALTER PROCEDURE sec.usp_ApiUserBranchAdmin
 @CompanyID bigint,@ActorID bigint,@UserID bigint,@BranchID bigint=NULL,@IsActive bit=NULL,@ExpectedVersion binary(8)=NULL
AS
BEGIN
 SET NOCOUNT ON;SET XACT_ABORT ON;
 BEGIN TRY BEGIN TRAN;
 IF NOT EXISTS(SELECT 1 FROM core.Company WITH(UPDLOCK,HOLDLOCK) WHERE CompanyID=@CompanyID AND IsActive=1) THROW 60902,'Company inactive.',1;
 IF NOT EXISTS(SELECT 1 FROM sec.AppUser u JOIN sec.UserRole ur ON ur.UserID=u.UserID JOIN sec.Role r ON r.RoleID=ur.RoleID AND r.CompanyID=u.CompanyID AND r.IsActive=1 JOIN sec.RolePermission rp ON rp.RoleID=r.RoleID AND rp.IsActive=1 JOIN sec.Permission p ON p.PermissionID=rp.PermissionID AND p.IsActive=1 WHERE u.UserID=@ActorID AND u.CompanyID=@CompanyID AND u.IsActive=1 AND p.PermissionCode=N'AUTH_USER_BRANCH_MANAGE') THROW 60904,'Branch administration permission required.',1;
 IF NOT EXISTS(SELECT 1 FROM sec.AppUser WHERE UserID=@UserID AND CompanyID=@CompanyID) THROW 60900,'User not found.',1;
 DECLARE @version binary(8),@oldBranch bigint,@oldActive bit;
 SELECT @version=RowVersion,@oldBranch=BranchID,@oldActive=IsActive FROM sec.ApiUserBranchAccess WITH(UPDLOCK,HOLDLOCK) WHERE UserID=@UserID AND CompanyID=@CompanyID;
 IF @BranchID IS NOT NULL OR @IsActive IS NOT NULL BEGIN
  IF @ActorID=@UserID THROW 60902,'Cannot change your own branch assignment.',1;
  IF EXISTS(SELECT 1 FROM sec.ApiUserPartyAccess WHERE UserID=@UserID) THROW 60902,'Party accounts use their separate ownership-scoped portal.',1;
  IF EXISTS(SELECT 1 FROM sec.ApiUserBranchAccess WHERE UserID=@UserID AND CompanyID<>@CompanyID) THROW 60902,'Branch binding requires reconciliation.',1;
  IF @version IS NOT NULL AND @ExpectedVersion IS NULL THROW 60905,'Existing binding requires If-Match.',1;
  IF @version IS NOT NULL AND @ExpectedVersion<>@version THROW 60903,'Branch binding changed; reload.',1;
  IF @version IS NULL AND @IsActive IS NOT NULL THROW 60900,'Branch binding not found.',1;
  IF @BranchID IS NOT NULL AND NOT EXISTS(SELECT 1 FROM core.Branch WHERE BranchID=@BranchID AND CompanyID=@CompanyID) THROW 60900,'Branch not found.',1;
  IF NOT EXISTS(SELECT 1 FROM core.Branch WHERE BranchID=COALESCE(@BranchID,@oldBranch) AND IsActive=1 AND CompanyID=@CompanyID) AND COALESCE(@IsActive,@oldActive,1)=1 THROW 60902,'Branch must be active.',1;
  IF @version IS NULL INSERT sec.ApiUserBranchAccess(UserID,CompanyID,BranchID,CreatedBy,ModifiedBy) VALUES(@UserID,@CompanyID,@BranchID,@ActorID,@ActorID);
  ELSE UPDATE sec.ApiUserBranchAccess SET BranchID=COALESCE(@BranchID,BranchID),IsActive=COALESCE(@IsActive,IsActive),ModifiedBy=@ActorID,ModifiedAt=SYSUTCDATETIME() WHERE UserID=@UserID;
  UPDATE sec.AuthCredential SET SecurityStamp=NEWID() WHERE UserID=@UserID;
  UPDATE sec.AuthRefreshToken SET RevokedAt=COALESCE(RevokedAt,SYSUTCDATETIME()) WHERE UserID=@UserID AND RevokedAt IS NULL;
  DECLARE @audit nvarchar(max)=(SELECT @UserID AS userId,@oldBranch AS previousBranchId,@BranchID AS branchId,@IsActive AS isActive FOR JSON PATH,WITHOUT_ARRAY_WRAPPER);
  INSERT admin.AuditLog(CompanyID,UserID,EntityType,EntityID,ActionCode,NewValueJson) VALUES(@CompanyID,@ActorID,N'sec.ApiUserBranchAccess',CONVERT(nvarchar(100),@UserID),N'SET_BRANCH_SCOPE',@audit);
 END;
 DECLARE @json nvarchar(max)=(SELECT u.UserID AS userId,@CompanyID AS companyId,b.BranchID AS branchId,b.IsActive AS isActive FROM sec.AppUser u LEFT JOIN sec.ApiUserBranchAccess b ON b.UserID=u.UserID WHERE u.UserID=@UserID FOR JSON PATH,WITHOUT_ARRAY_WRAPPER);
 SELECT @version=RowVersion FROM sec.ApiUserBranchAccess WHERE UserID=@UserID;
 COMMIT;SELECT @json AS Json,@version AS RowVersion;
 END TRY BEGIN CATCH IF XACT_STATE()<>0 ROLLBACK;THROW;END CATCH
END;
GO
CREATE OR ALTER FUNCTION sec.fn_ApiBranchFilter(@BranchID bigint)
RETURNS TABLE WITH SCHEMABINDING AS RETURN
 SELECT 1 AS Allowed WHERE SESSION_CONTEXT(N'ApiBranchID') IS NULL OR @BranchID=CONVERT(bigint,SESSION_CONTEXT(N'ApiBranchID'));
GO
CREATE OR ALTER FUNCTION sec.fn_ApiMerchantBranchFilter(@MerchantID bigint)
RETURNS TABLE WITH SCHEMABINDING AS RETURN
 SELECT 1 AS Allowed WHERE SESSION_CONTEXT(N'ApiBranchID') IS NULL OR EXISTS(SELECT 1 FROM party.MerchantBranch mb WHERE mb.MerchantID=@MerchantID AND mb.BranchID=CONVERT(bigint,SESSION_CONTEXT(N'ApiBranchID')) AND mb.IsActive=1);
GO
CREATE OR ALTER FUNCTION sec.fn_ApiAgentBranchFilter(@AgentID bigint)
RETURNS TABLE WITH SCHEMABINDING AS RETURN
 SELECT 1 AS Allowed WHERE SESSION_CONTEXT(N'ApiBranchID') IS NULL OR EXISTS(SELECT 1 FROM party.AgentBranch ab WHERE ab.AgentID=@AgentID AND ab.BranchID=CONVERT(bigint,SESSION_CONTEXT(N'ApiBranchID')) AND ab.IsActive=1);
GO
IF NOT EXISTS(SELECT 1 FROM sys.security_policies WHERE name=N'ApiEmployeeBranchPolicy')
 EXEC(N'CREATE SECURITY POLICY sec.ApiEmployeeBranchPolicy
  ADD FILTER PREDICATE sec.fn_ApiBranchFilter(BranchID) ON core.Branch,
  ADD FILTER PREDICATE sec.fn_ApiBranchFilter(BranchID) ON core.Warehouse,
  ADD FILTER PREDICATE sec.fn_ApiBranchFilter(BranchID) ON ops.Shipment,
  ADD BLOCK PREDICATE sec.fn_ApiBranchFilter(BranchID) ON ops.Shipment AFTER INSERT,
  ADD BLOCK PREDICATE sec.fn_ApiBranchFilter(BranchID) ON ops.Shipment AFTER UPDATE,
  ADD FILTER PREDICATE sec.fn_ApiBranchFilter(BranchID) ON ops.SortingBatch,
  ADD FILTER PREDICATE sec.fn_ApiBranchFilter(BranchID) ON ops.CashHandover,
  ADD BLOCK PREDICATE sec.fn_ApiBranchFilter(BranchID) ON ops.CashHandover AFTER INSERT,
  ADD FILTER PREDICATE sec.fn_ApiBranchFilter(BranchID) ON party.Courier,
  ADD FILTER PREDICATE sec.fn_ApiMerchantBranchFilter(MerchantID) ON party.Merchant,
  ADD FILTER PREDICATE sec.fn_ApiAgentBranchFilter(AgentID) ON party.Agent
  WITH(STATE=ON,SCHEMABINDING=ON)');
GRANT EXECUTE ON sec.usp_ApiUserBranchScope TO logistics_auth_runtime;
GRANT EXECUTE ON sec.usp_ApiUserBranchAdmin TO logistics_auth_runtime;
DENY SELECT,INSERT,UPDATE,DELETE ON sec.ApiUserBranchAccess TO logistics_auth_runtime;
GO

COMMIT;
GO
CREATE OR ALTER PROCEDURE sec.usp_ApiPartyBinding_Admin @CompanyID bigint,@ActorID bigint,@UserID bigint,@PartyType nvarchar(20)=NULL,@PartyID bigint=NULL,@IsActive bit=NULL,@ExpectedVersion binary(8)=NULL
AS
BEGIN
 SET NOCOUNT ON;SET XACT_ABORT ON;
 BEGIN TRY BEGIN TRAN;
 IF NOT EXISTS(SELECT 1 FROM core.Company WITH(UPDLOCK,HOLDLOCK) WHERE CompanyID=@CompanyID AND IsActive=1) THROW 60602,'Company inactive.',1;
 IF NOT EXISTS(SELECT 1 FROM sec.AppUser WHERE UserID=@ActorID AND CompanyID=@CompanyID AND IsActive=1) THROW 60600,'Actor not found.',1;
 IF EXISTS(SELECT 1 FROM sec.ApiUserPartyAccess WHERE UserID=@ActorID) THROW 60604,'Party accounts cannot administer bindings.',1;
 IF NOT EXISTS(SELECT 1 FROM sec.AppUser WITH(UPDLOCK,HOLDLOCK) WHERE UserID=@UserID AND CompanyID=@CompanyID) THROW 60600,'User not found.',1;
 DECLARE @version binary(8),@old nvarchar(max),@json nvarchar(max);
 SELECT @version=RowVersion,@old=(SELECT PartyType,COALESCE(CourierID,AgentID) AS partyId,IsActive FOR JSON PATH,WITHOUT_ARRAY_WRAPPER) FROM sec.ApiUserPartyAccess WITH(UPDLOCK,HOLDLOCK) WHERE UserID=@UserID AND CompanyID=@CompanyID;
 IF @PartyType IS NOT NULL OR @IsActive IS NOT NULL BEGIN
 IF @ActorID=@UserID THROW 60602,'Cannot change your own access mode.',1;
 IF @PartyType IS NOT NULL BEGIN
 IF EXISTS(SELECT 1 FROM sec.ApiUserBranchAccess WHERE UserID=@UserID) THROW 60602,'Employee branch accounts cannot have a party binding.',1;
 IF @version IS NOT NULL THROW 60602,'User already has a party binding; identity reassignment is not enabled.',1;
 IF @PartyType NOT IN(N'COURIER',N'AGENT') OR @PartyID IS NULL OR @PartyID<=0 THROW 60601,'Invalid party binding.',1;
 IF @PartyType=N'COURIER' AND NOT EXISTS(SELECT 1 FROM party.Courier WHERE CourierID=@PartyID AND CompanyID=@CompanyID) OR @PartyType=N'AGENT' AND NOT EXISTS(SELECT 1 FROM party.Agent WHERE AgentID=@PartyID AND CompanyID=@CompanyID) THROW 60600,'Party not found.',1;
 IF NOT EXISTS(SELECT 1 FROM sec.AppUser WHERE UserID=@UserID AND IsActive=1) OR NOT EXISTS(SELECT 1 FROM sec.AuthCredential WHERE UserID=@UserID) THROW 60602,'Target user must be active with credentials.',1;
 IF @PartyType=N'COURIER' AND NOT EXISTS(SELECT 1 FROM party.Courier WHERE CourierID=@PartyID AND IsActive=1) OR @PartyType=N'AGENT' AND NOT EXISTS(SELECT 1 FROM party.Agent WHERE AgentID=@PartyID AND IsActive=1) THROW 60602,'Party inactive.',1;
 INSERT sec.ApiUserPartyAccess(UserID,CompanyID,PartyType,CourierID,AgentID,CreatedBy,ModifiedBy) VALUES(@UserID,@CompanyID,@PartyType,CASE WHEN @PartyType=N'COURIER' THEN @PartyID END,CASE WHEN @PartyType=N'AGENT' THEN @PartyID END,@ActorID,@ActorID);
 END ELSE BEGIN
 IF @version IS NULL THROW 60600,'Binding not found.',1;
 IF @ExpectedVersion IS NULL OR @version<>@ExpectedVersion THROW 60603,'Binding changed; reload.',1;
 IF @IsActive=1 AND (NOT EXISTS(SELECT 1 FROM sec.AppUser WHERE UserID=@UserID AND IsActive=1) OR NOT EXISTS(SELECT 1 FROM sec.ApiUserPartyAccess b LEFT JOIN party.Courier c ON c.CourierID=b.CourierID LEFT JOIN party.Agent a ON a.AgentID=b.AgentID WHERE b.UserID=@UserID AND CASE b.PartyType WHEN N'COURIER' THEN c.IsActive ELSE a.IsActive END=1)) THROW 60602,'User or party inactive.',1;
 UPDATE sec.ApiUserPartyAccess SET IsActive=@IsActive,ModifiedBy=@ActorID,ModifiedAt=SYSUTCDATETIME() WHERE UserID=@UserID;
 END;
 UPDATE sec.AuthCredential SET SecurityStamp=NEWID() WHERE UserID=@UserID;
 UPDATE sec.AuthRefreshToken SET RevokedAt=COALESCE(RevokedAt,SYSUTCDATETIME()) WHERE UserID=@UserID AND RevokedAt IS NULL;
 SELECT @json=(SELECT PartyType AS partyType,COALESCE(CourierID,AgentID) AS partyId,IsActive AS isActive FOR JSON PATH,WITHOUT_ARRAY_WRAPPER) FROM sec.ApiUserPartyAccess WHERE UserID=@UserID;
 INSERT admin.AuditLog(CompanyID,UserID,EntityType,EntityID,ActionCode,OldValueJson,NewValueJson) VALUES(@CompanyID,@ActorID,N'sec.UserPartyAccess',CONVERT(nvarchar(100),@UserID),IIF(@PartyType IS NULL,N'ACTIVE',N'BIND'),@old,@json);
 END;
 SELECT @json=(SELECT @UserID AS userId,CAST(IIF(b.UserID IS NULL,0,1) AS bit) AS linked,b.PartyType AS partyType,COALESCE(b.CourierID,b.AgentID) AS partyId,b.IsActive AS isActive,b.CreatedBy AS createdBy,b.CreatedAt AS createdAt,b.ModifiedBy AS modifiedBy,b.ModifiedAt AS modifiedAt FOR JSON PATH,WITHOUT_ARRAY_WRAPPER),@version=b.RowVersion FROM (SELECT @UserID AS UserID)x LEFT JOIN sec.ApiUserPartyAccess b ON b.UserID=x.UserID;
 COMMIT;SELECT @json AS Json,@version AS RowVersion;
 END TRY BEGIN CATCH IF XACT_STATE()<>0 ROLLBACK;IF ERROR_NUMBER() IN(2601,2627) THROW 60602,'Party already has an active account.',1;THROW;END CATCH
END;
GO
