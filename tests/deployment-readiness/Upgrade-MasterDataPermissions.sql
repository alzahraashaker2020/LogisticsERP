SET XACT_ABORT ON;
IF DB_NAME() NOT IN (N'LogisticsERP_Test',N'LogisticsERP_UpgradeValidation')
    THROW 59002,'Only the explicitly approved LogisticsERP databases may be upgraded.',1;
IF DATABASE_PRINCIPAL_ID(N'logistics_auth_runtime') IS NULL
    THROW 59003,'Expected runtime role is missing.',1;
BEGIN TRANSACTION;
GRANT SELECT,INSERT ON OBJECT::admin.IdempotencyRecord TO logistics_auth_runtime;
GRANT SELECT (AuditLogID,CreatedAt) ON OBJECT::admin.AuditLog TO logistics_auth_runtime;
COMMIT;
