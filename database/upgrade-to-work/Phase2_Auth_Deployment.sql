IF DB_NAME()<>N'LogisticsERP_Test' THROW 61007,'Wrong work upgrade target.',1;
GO
/* PHASE 2 SECURITY MIGRATION — LogisticsERP_Test ONLY. Run once in SSMS. Additive, no existing tables dropped. */
USE [LogisticsERP_Test];
GO
SET XACT_ABORT ON;
IF OBJECT_ID(N'sec.AppUser',N'U') IS NULL OR OBJECT_ID(N'sec.Role',N'U') IS NULL OR OBJECT_ID(N'sec.UserRole',N'U') IS NULL THROW 58000,'Expected sec.AppUser, sec.Role and sec.UserRole not found',1;
IF OBJECT_ID(N'sec.Permission',N'U') IS NULL
BEGIN
 CREATE TABLE sec.Permission(PermissionID bigint IDENTITY(1,1) NOT NULL CONSTRAINT PK_AuthPermission PRIMARY KEY,PermissionCode nvarchar(100) NOT NULL CONSTRAINT UQ_AuthPermission_Code UNIQUE,Description nvarchar(250) NULL,IsActive bit NOT NULL CONSTRAINT DF_AuthPermission_Active DEFAULT(1));
END;
IF OBJECT_ID(N'sec.RolePermission',N'U') IS NULL
BEGIN
 CREATE TABLE sec.RolePermission(RoleID bigint NOT NULL REFERENCES sec.Role(RoleID),PermissionID bigint NOT NULL REFERENCES sec.Permission(PermissionID),IsActive bit NOT NULL CONSTRAINT DF_AuthRolePermission_Active DEFAULT(1),CONSTRAINT PK_AuthRolePermission PRIMARY KEY(RoleID,PermissionID));
END;
IF COL_LENGTH(N'sec.RolePermission',N'IsActive') IS NULL ALTER TABLE sec.RolePermission ADD IsActive bit NOT NULL CONSTRAINT DF_AuthRolePermission_Active_Upgrade DEFAULT(1);
IF OBJECT_ID(N'sec.AuthCredential',N'U') IS NULL
BEGIN
 CREATE TABLE sec.AuthCredential(UserID bigint NOT NULL CONSTRAINT PK_AuthCredential PRIMARY KEY REFERENCES sec.AppUser(UserID),PasswordHash nvarchar(500) NOT NULL,FailedCount int NOT NULL CONSTRAINT DF_AuthCred_Fail DEFAULT(0),LockedUntil datetime2(0) NULL,SecurityStamp uniqueidentifier NOT NULL CONSTRAINT DF_AuthCred_Stamp DEFAULT NEWID(),PasswordChangedAt datetime2(0) NOT NULL CONSTRAINT DF_AuthCred_Changed DEFAULT SYSUTCDATETIME(),RowVersion rowversion);
END;
IF OBJECT_ID(N'sec.AuthRefreshToken',N'U') IS NULL
BEGIN
 CREATE TABLE sec.AuthRefreshToken(TokenID bigint IDENTITY(1,1) NOT NULL CONSTRAINT PK_AuthRefreshToken PRIMARY KEY,UserID bigint NOT NULL REFERENCES sec.AppUser(UserID),TokenHash varbinary(32) NOT NULL CONSTRAINT UQ_AuthRefreshToken_Hash UNIQUE,FamilyID uniqueidentifier NOT NULL,ExpiresAt datetime2(0) NOT NULL,RevokedAt datetime2(0) NULL,CreatedAt datetime2(0) NOT NULL CONSTRAINT DF_AuthRefreshToken_Created DEFAULT SYSUTCDATETIME(),ReplacedByTokenID bigint NULL REFERENCES sec.AuthRefreshToken(TokenID));
 CREATE INDEX IX_AuthRefreshToken_User ON sec.AuthRefreshToken(UserID,ExpiresAt);
 CREATE INDEX IX_AuthRefreshToken_Family ON sec.AuthRefreshToken(FamilyID);
END;
IF OBJECT_ID(N'sec.AuthSecurityEvent',N'U') IS NULL
BEGIN
 CREATE TABLE sec.AuthSecurityEvent(EventID bigint IDENTITY(1,1) NOT NULL CONSTRAINT PK_AuthSecurityEvent PRIMARY KEY,UserID bigint NULL REFERENCES sec.AppUser(UserID),CompanyID bigint NULL,EventCode nvarchar(60) NOT NULL,OccurredAt datetime2(0) NOT NULL CONSTRAINT DF_AuthEvent_Time DEFAULT SYSUTCDATETIME(),CorrelationId nvarchar(100) NULL,Details nvarchar(500) NULL);
 CREATE INDEX IX_AuthEvent_UserTime ON sec.AuthSecurityEvent(UserID,OccurredAt DESC);
END;
DECLARE @permissions TABLE(Code nvarchar(100),Description nvarchar(250));
INSERT INTO @permissions VALUES(N'AUTH_USERS_READ',N'List company users'),(N'AUTH_USERS_MANAGE',N'Create or activate/deactivate company users'),(N'AUTH_ROLES_READ',N'List roles and permissions'),(N'AUTH_ROLES_MANAGE',N'Create roles and assign permissions'),(N'AUTH_USER_ROLES_MANAGE',N'Assign roles to users'),(N'AUTH_AUDIT_READ',N'Read security audit events');
INSERT INTO sec.Permission(PermissionCode,Description) SELECT p.Code,p.Description FROM @permissions p WHERE NOT EXISTS(SELECT 1 FROM sec.Permission x WHERE x.PermissionCode=p.Code);
SELECT N'PHASE2_DEPLOYED' AS Result,(SELECT COUNT(*) FROM sec.Permission) AS Permissions,(SELECT COUNT(*) FROM sec.AuthCredential) AS Credentials;
GO

/* Audit administrative changes without storing passwords or token values */
CREATE OR ALTER TRIGGER sec.TR_Phase2_AppUserAudit ON sec.AppUser AFTER INSERT,UPDATE AS
BEGIN
 SET NOCOUNT ON;
 INSERT sec.AuthSecurityEvent(UserID,CompanyID,EventCode,Details)
 SELECT i.UserID,i.CompanyID,CASE WHEN d.UserID IS NULL THEN N'USER_CREATED' ELSE N'USER_CHANGED' END,N'AppUser insert/update' FROM inserted i LEFT JOIN deleted d ON d.UserID=i.UserID;
END;
GO
CREATE OR ALTER TRIGGER sec.TR_Phase2_RoleAudit ON sec.Role AFTER INSERT,UPDATE AS
BEGIN
 SET NOCOUNT ON;
 INSERT sec.AuthSecurityEvent(CompanyID,EventCode,Details)
 SELECT i.CompanyID,CASE WHEN d.RoleID IS NULL THEN N'ROLE_CREATED' ELSE N'ROLE_CHANGED' END,CONVERT(nvarchar(100),i.RoleID) FROM inserted i LEFT JOIN deleted d ON d.RoleID=i.RoleID;
END;
GO
CREATE OR ALTER TRIGGER sec.TR_Phase2_UserRoleAudit ON sec.UserRole AFTER INSERT AS
BEGIN
 SET NOCOUNT ON;
 INSERT sec.AuthSecurityEvent(UserID,CompanyID,EventCode,Details)
 SELECT i.UserID,u.CompanyID,N'USER_ROLE_ASSIGNED',CONVERT(nvarchar(100),i.RoleID) FROM inserted i JOIN sec.AppUser u ON u.UserID=i.UserID;
END;
GO
CREATE OR ALTER TRIGGER sec.TR_Phase2_RolePermissionAudit ON sec.RolePermission AFTER INSERT,UPDATE AS
BEGIN
 SET NOCOUNT ON;
 INSERT sec.AuthSecurityEvent(CompanyID,EventCode,Details)
 SELECT r.CompanyID,N'ROLE_PERMISSION_CHANGED',CONVERT(nvarchar(100),i.RoleID) FROM inserted i JOIN sec.Role r ON r.RoleID=i.RoleID;
END;
GO
CREATE OR ALTER TRIGGER sec.TR_Phase2_NoDelete_Permission ON sec.Permission INSTEAD OF DELETE AS BEGIN THROW 58110,'No hard delete of permissions',1; END;
GO
CREATE OR ALTER TRIGGER sec.TR_Phase2_NoDelete_RolePermission ON sec.RolePermission INSTEAD OF DELETE AS BEGIN THROW 58111,'No hard delete of role permissions',1; END;
GO
CREATE OR ALTER TRIGGER sec.TR_Phase2_NoDelete_AuthCredential ON sec.AuthCredential INSTEAD OF DELETE AS BEGIN THROW 58112,'No hard delete of credentials',1; END;
GO
CREATE OR ALTER TRIGGER sec.TR_Phase2_NoDelete_AuthRefreshToken ON sec.AuthRefreshToken INSTEAD OF DELETE AS BEGIN THROW 58113,'No hard delete of refresh tokens',1; END;
GO
CREATE OR ALTER TRIGGER sec.TR_Phase2_NoDelete_AuthSecurityEvent ON sec.AuthSecurityEvent INSTEAD OF DELETE AS BEGIN THROW 58114,'No hard delete of security audit',1; END;
GO
