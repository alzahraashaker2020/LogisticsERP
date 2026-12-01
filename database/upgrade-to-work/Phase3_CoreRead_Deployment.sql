IF DB_NAME()<>N'LogisticsERP_Test' THROW 61007,'Wrong work upgrade target.',1;
GO
-- Run explicitly against the intended database. No USE statement or implicit deployment.
SET XACT_ABORT ON;
BEGIN TRANSACTION;
IF OBJECT_ID(N'core.Branch',N'U') IS NULL OR OBJECT_ID(N'sec.Permission',N'U') IS NULL
    THROW 59200,'Required existing ERP schema is missing.',1;
DECLARE @permissions TABLE(Code nvarchar(100),Description nvarchar(250));
INSERT @permissions VALUES
(N'CORE_COMPANY_READ',N'Read the current company'),
(N'CORE_BRANCHES_READ',N'Read current-company branches'),
(N'CORE_WAREHOUSES_READ',N'Read current-company warehouses'),
(N'CORE_GEOGRAPHY_READ',N'Read shared governorates and areas');
INSERT sec.Permission(PermissionCode,Description)
SELECT p.Code,p.Description FROM @permissions p WHERE NOT EXISTS(SELECT 1 FROM sec.Permission existing WHERE existing.PermissionCode=p.Code);
-- Runtime grants are limited to reads on these five objects.
IF DATABASE_PRINCIPAL_ID(N'logistics_auth_runtime') IS NOT NULL
BEGIN
    GRANT SELECT ON OBJECT::core.Company TO logistics_auth_runtime;
    GRANT SELECT ON OBJECT::core.Branch TO logistics_auth_runtime;
    GRANT SELECT ON OBJECT::core.Warehouse TO logistics_auth_runtime;
    GRANT SELECT ON OBJECT::core.Governorate TO logistics_auth_runtime;
    GRANT SELECT ON OBJECT::core.Area TO logistics_auth_runtime;
END;
COMMIT;
