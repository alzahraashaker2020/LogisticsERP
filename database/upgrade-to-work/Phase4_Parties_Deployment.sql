IF DB_NAME()<>N'LogisticsERP_Test' THROW 61007,'Wrong work upgrade target.',1;
GO
SET XACT_ABORT ON;
BEGIN TRANSACTION;
DECLARE @permissions TABLE(Code nvarchar(100),Description nvarchar(250));
INSERT @permissions VALUES
(N'PARTY_MERCHANTS_READ',N'Read company merchants and branch links'),(N'PARTY_MERCHANTS_MANAGE',N'Manage company merchants and branch links'),
(N'PARTY_COURIERS_READ',N'Read company couriers and coverage'),(N'PARTY_COURIERS_MANAGE',N'Manage company couriers and coverage'),
(N'PARTY_AGENTS_READ',N'Read company agents, branches and coverage'),(N'PARTY_AGENTS_MANAGE',N'Manage company agents, branches and coverage');
INSERT sec.Permission(PermissionCode,Description) SELECT p.Code,p.Description FROM @permissions p WHERE NOT EXISTS(SELECT 1 FROM sec.Permission existing WHERE existing.PermissionCode=p.Code);
IF DATABASE_PRINCIPAL_ID(N'logistics_auth_runtime') IS NOT NULL
BEGIN
 GRANT SELECT,INSERT,UPDATE ON OBJECT::party.Merchant TO logistics_auth_runtime;
 GRANT SELECT,INSERT,UPDATE ON OBJECT::party.Courier TO logistics_auth_runtime;
 GRANT SELECT,INSERT,UPDATE ON OBJECT::party.Agent TO logistics_auth_runtime;
 GRANT SELECT,INSERT,UPDATE ON OBJECT::party.MerchantBranch TO logistics_auth_runtime;
 GRANT SELECT,INSERT,UPDATE ON OBJECT::party.AgentBranch TO logistics_auth_runtime;
 GRANT SELECT,INSERT,UPDATE ON OBJECT::party.CourierCoverage TO logistics_auth_runtime;
 GRANT SELECT,INSERT,UPDATE ON OBJECT::party.AgentCoverage TO logistics_auth_runtime;
 GRANT INSERT ON OBJECT::admin.AuditLog TO logistics_auth_runtime;
 DENY DELETE ON SCHEMA::party TO logistics_auth_runtime;
END;
COMMIT;
