SET NOCOUNT ON;SET XACT_ABORT ON;
IF DB_NAME() NOT IN(N'LogisticsERP_Test',N'LogisticsERP_UpgradeValidation') THROW 61300,'Approved logistics database required.',1;
IF DATABASE_PRINCIPAL_ID(N'logistics_auth_runtime') IS NULL THROW 61301,'Limited runtime role required.',1;
BEGIN TRAN;
GRANT UPDATE (Name,IsActive) ON OBJECT::sec.Role TO logistics_auth_runtime;
GRANT UPDATE (Email,IsActive,StatusCode) ON OBJECT::sec.AppUser TO logistics_auth_runtime;
-- Allow removing role memberships only, retaining delete protection on every other security table.
REVOKE DELETE ON SCHEMA::sec FROM logistics_auth_runtime;
DECLARE @deny nvarchar(max)=(SELECT STRING_AGG(CONVERT(nvarchar(max),N'DENY DELETE ON OBJECT::sec.'+QUOTENAME(t.name)+N' TO logistics_auth_runtime;'),N' ') FROM sys.tables t WHERE t.schema_id=SCHEMA_ID(N'sec') AND t.name<>N'UserRole');
IF @deny IS NOT NULL EXEC sys.sp_executesql @deny;
GRANT DELETE ON OBJECT::sec.UserRole TO logistics_auth_runtime;
-- Only membership existence is needed to distinguish internal administrators from portal users.
REVOKE SELECT ON OBJECT::sec.ApiUserPartyAccess FROM logistics_auth_runtime;
GRANT SELECT (UserID) ON OBJECT::sec.ApiUserPartyAccess TO logistics_auth_runtime;
COMMIT;
