IF DB_NAME()<>N'LogisticsERP_Test' THROW 61007,'Wrong work upgrade target.',1;
GO
SET XACT_ABORT ON;
BEGIN TRANSACTION;
DECLARE @permissions TABLE(Code nvarchar(100),Description nvarchar(250));
INSERT @permissions VALUES(N'CORE_BRANCHES_MANAGE',N'Create, edit and activate company branches'),(N'CORE_WAREHOUSES_MANAGE',N'Create, edit and activate company warehouses');
INSERT sec.Permission(PermissionCode,Description) SELECT p.Code,p.Description FROM @permissions p WHERE NOT EXISTS(SELECT 1 FROM sec.Permission x WHERE x.PermissionCode=p.Code);
IF DATABASE_PRINCIPAL_ID(N'logistics_auth_runtime') IS NOT NULL
BEGIN
 GRANT INSERT,UPDATE ON OBJECT::core.Branch TO logistics_auth_runtime;
 GRANT INSERT,UPDATE ON OBJECT::core.Warehouse TO logistics_auth_runtime;
 GRANT INSERT ON OBJECT::admin.AuditLog TO logistics_auth_runtime;
END;
COMMIT;
