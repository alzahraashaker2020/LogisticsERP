IF DB_NAME()<>N'LogisticsERP_Test' THROW 61007,'Wrong work upgrade target.',1;
GO
SET XACT_ABORT ON;
BEGIN TRANSACTION;
DECLARE @p TABLE(Code nvarchar(100));
INSERT @p VALUES(N'PRICE_MERCHANTS_READ'),(N'PRICE_MERCHANTS_MANAGE'),(N'PRICE_AGENTS_READ'),(N'PRICE_AGENTS_MANAGE'),(N'PRICE_COURIERS_READ'),(N'PRICE_COURIERS_MANAGE');
INSERT sec.Permission(PermissionCode,Description) SELECT Code,Code FROM @p WHERE NOT EXISTS(SELECT 1 FROM sec.Permission WHERE PermissionCode=Code);
IF DATABASE_PRINCIPAL_ID(N'logistics_auth_runtime') IS NOT NULL BEGIN
 GRANT SELECT,INSERT,UPDATE ON OBJECT::price.MerchantPrice TO logistics_auth_runtime;
 GRANT SELECT,INSERT,UPDATE ON OBJECT::price.AgentPrice TO logistics_auth_runtime;
 GRANT SELECT,INSERT,UPDATE ON OBJECT::price.CourierPrice TO logistics_auth_runtime;
 DENY DELETE ON SCHEMA::price TO logistics_auth_runtime;
END;
COMMIT;
