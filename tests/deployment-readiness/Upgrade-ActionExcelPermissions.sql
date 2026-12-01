SET NOCOUNT ON;
SET XACT_ABORT ON;
IF DB_NAME() NOT IN (N'LogisticsERP_UpgradeValidation',N'LogisticsERP_Test') THROW 61100,'Approved database required.',1;
IF DATABASE_PRINCIPAL_ID(N'logistics_auth_runtime') IS NULL THROW 61100,'Runtime role missing.',1;
BEGIN TRAN;
GRANT SELECT (LookupTypeCode,ValueCode,NameEn,NameAr,SortOrder,IsActive) ON OBJECT::ref.LookupValue TO logistics_auth_runtime;
COMMIT;
