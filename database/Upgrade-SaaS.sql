-- Run explicitly against the intended existing database after backup.
-- Additive upgrade: no deletion, no existing users promoted to platform administrators.
SET XACT_ABORT ON;
BEGIN TRANSACTION;
IF COL_LENGTH(N'core.Company',N'SaaSVersion') IS NULL
ALTER TABLE core.Company ADD SaaSVersion rowversion NOT NULL;
IF OBJECT_ID(N'core.CompanyBranding',N'U') IS NULL
CREATE TABLE core.CompanyBranding(
 CompanyID bigint NOT NULL CONSTRAINT PK_CompanyBranding PRIMARY KEY,
 DisplayName nvarchar(200) NOT NULL,Address nvarchar(500) NULL,Phone nvarchar(60) NULL,
 Email nvarchar(254) NULL,Website nvarchar(254) NULL,TaxNumber nvarchar(80) NULL,
 LogoDataUrl nvarchar(max) NULL,RowVersion rowversion NOT NULL,
 CONSTRAINT FK_CompanyBranding_Company FOREIGN KEY(CompanyID) REFERENCES core.Company(CompanyID));
IF OBJECT_ID(N'sec.PlatformAdmin',N'U') IS NULL
CREATE TABLE sec.PlatformAdmin(
 PlatformAdminID bigint IDENTITY NOT NULL CONSTRAINT PK_PlatformAdmin PRIMARY KEY,
 Username nvarchar(80) NOT NULL CONSTRAINT UQ_PlatformAdmin_Username UNIQUE,
 PasswordHash nvarchar(500) NOT NULL,SecurityStamp uniqueidentifier NOT NULL,
 IsActive bit NOT NULL,FailedCount int NOT NULL DEFAULT 0,LockedUntil datetime2 NULL);
IF OBJECT_ID(N'sec.PlatformAudit',N'U') IS NULL
CREATE TABLE sec.PlatformAudit(
 EventID bigint IDENTITY NOT NULL CONSTRAINT PK_PlatformAudit PRIMARY KEY,
 PlatformAdminID bigint NOT NULL,CompanyID bigint NULL,EventCode nvarchar(80) NOT NULL,OccurredAt datetime2 NOT NULL,
 CONSTRAINT FK_PlatformAudit_Admin FOREIGN KEY(PlatformAdminID) REFERENCES sec.PlatformAdmin(PlatformAdminID));
INSERT sec.Permission(PermissionCode,Description,IsActive)
SELECT v.Code,v.Description,1 FROM(VALUES
 (N'COMPANY_BRANDING_READ',N'Read company print identity'),
 (N'COMPANY_BRANDING_MANAGE',N'Manage own company logo and print details'),
 (N'OPS_PRINT_QR',N'Print QR shipment labels'),
 (N'OPS_PRINT_WAYBILL',N'Print detailed shipment waybills'))v(Code,Description)
WHERE NOT EXISTS(SELECT 1 FROM sec.Permission p WHERE p.PermissionCode=v.Code);
-- Only established internal company administrator roles receive the new grants.
-- Ordinary staff and linked parties require an explicit role decision.
INSERT sec.RolePermission(RoleID,PermissionID,IsActive)
SELECT r.RoleID,p.PermissionID,1 FROM sec.Role r CROSS JOIN sec.Permission p
WHERE r.RoleCode=N'SYSTEM_ADMIN' AND r.IsActive=1
AND p.PermissionCode IN(N'COMPANY_BRANDING_READ',N'COMPANY_BRANDING_MANAGE',N'OPS_PRINT_QR',N'OPS_PRINT_WAYBILL')
AND NOT EXISTS(SELECT 1 FROM sec.RolePermission rp WHERE rp.RoleID=r.RoleID AND rp.PermissionID=p.PermissionID);
COMMIT;
IF DATABASE_PRINCIPAL_ID(N'logistics_auth_runtime') IS NOT NULL
BEGIN
 GRANT SELECT,INSERT,UPDATE ON core.Company TO logistics_auth_runtime;
 GRANT SELECT,INSERT,UPDATE ON core.CompanyBranding TO logistics_auth_runtime;
 GRANT SELECT,INSERT,UPDATE ON sec.PlatformAdmin TO logistics_auth_runtime;
 GRANT SELECT,INSERT ON sec.PlatformAudit TO logistics_auth_runtime;
END;
