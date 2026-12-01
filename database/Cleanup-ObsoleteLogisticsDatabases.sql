/* LogisticsERP database cleanup -- generated 2026-11-26.
   Run in SSMS against LAPTOP-KLE2MC1T\MAXSYSTEM as an authorized SQL admin.
   Preview is the default. Change @Execute to 1 to BACK UP and DROP ONLY
   the two exact obsolete databases below. This script has NOT been executed.
   Preserved: LogisticsERP_Test (application), LogisticsERP_UpgradeValidation (tests).
   The pre-upgrade snapshot is an archival copy; its contents are backed up here.
   Older historical test instructions may refer to AuthIntegration; current tests
   use UpgradeValidation. SQL logins, backups and files outside SQL are untouched.
*/
USE [master];
SET NOCOUNT ON;
SET XACT_ABORT ON;
DECLARE @Execute bit = 0;
DECLARE @ExpectedServer nvarchar(128) = N'LAPTOP-KLE2MC1T\MAXSYSTEM';
IF CONVERT(nvarchar(128),SERVERPROPERTY('ServerName')) <> @ExpectedServer
    THROW 62000, 'Wrong SQL Server. Cleanup stopped.', 1;

DECLARE @Targets table (DatabaseName sysname PRIMARY KEY);
INSERT @Targets VALUES
    (N'LogisticsERP_AuthIntegration'),
    (N'LogisticsERP_PreUpgradeSnapshot');

SELECT t.DatabaseName, d.state_desc,
       CASE WHEN d.database_id IS NULL THEN N'Absent: skip'
            WHEN @Execute=0 THEN N'Preview: backup, verify, then drop'
            ELSE N'Backup, verify, then drop' END AS PlannedAction
FROM @Targets t LEFT JOIN sys.databases d ON d.name=t.DatabaseName;
SELECT name AS PreservedDatabase FROM sys.databases
WHERE name IN (N'LogisticsERP_Test',N'LogisticsERP_UpgradeValidation');
IF @Execute=0
BEGIN
    PRINT 'PREVIEW ONLY. Nothing was backed up or deleted. Set @Execute=1 to execute.';
    RETURN;
END;

-- Do not disconnect other tools or users, and do not use SINGLE_USER/ROLLBACK IMMEDIATE.
IF EXISTS (SELECT 1 FROM sys.dm_exec_sessions s
           JOIN sys.databases d ON d.database_id=s.database_id
           JOIN @Targets t ON t.DatabaseName=d.name WHERE s.session_id<>@@SPID)
    THROW 62001, 'A target database has an active session. Close it and rerun.', 1;
IF EXISTS (SELECT 1 FROM sys.databases d JOIN @Targets t ON t.DatabaseName=d.name
           WHERE d.state_desc<>N'ONLINE' OR d.source_database_id IS NOT NULL
              OR d.is_read_only=1 OR d.is_published=1 OR d.is_subscribed=1
              OR d.is_distributor=1 OR d.replica_id IS NOT NULL)
    THROW 62002, 'A target is not an ordinary online writable standalone database. Stopped.', 1;

DECLARE @BackupRoot nvarchar(4000)=CONVERT(nvarchar(4000),SERVERPROPERTY('InstanceDefaultBackupPath'));
IF NULLIF(@BackupRoot,N'') IS NULL THROW 62003, 'SQL backup directory unavailable.', 1;
IF RIGHT(@BackupRoot,1)<>N'\' SET @BackupRoot+=N'\';
DECLARE @Backups table (DatabaseName sysname PRIMARY KEY, BackupPath nvarchar(4000));
DECLARE @Name sysname, @Path nvarchar(4000), @Sql nvarchar(max);
DECLARE backup_targets CURSOR LOCAL FAST_FORWARD FOR
    SELECT t.DatabaseName FROM @Targets t JOIN sys.databases d ON d.name=t.DatabaseName;
OPEN backup_targets;
FETCH NEXT FROM backup_targets INTO @Name;
WHILE @@FETCH_STATUS=0
BEGIN
    SET @Path=@BackupRoot+@Name+N'_before_cleanup_'+CONVERT(nvarchar(36),NEWID())+N'.bak';
    SET @Sql=N'BACKUP DATABASE '+QUOTENAME(@Name)+N' TO DISK=@p WITH COPY_ONLY,CHECKSUM;';
    EXEC sys.sp_executesql @Sql,N'@p nvarchar(4000)',@p=@Path;
    RESTORE VERIFYONLY FROM DISK=@Path WITH CHECKSUM;
    INSERT @Backups VALUES(@Name,@Path);
    FETCH NEXT FROM backup_targets INTO @Name;
END;
CLOSE backup_targets;
DEALLOCATE backup_targets;
-- All backups must succeed before any DROP. DROP still fails if a new connection appears.
SELECT DatabaseName, BackupPath AS VerifiedBackup FROM @Backups;
DECLARE drop_targets CURSOR LOCAL FAST_FORWARD FOR SELECT DatabaseName FROM @Backups;
OPEN drop_targets;
FETCH NEXT FROM drop_targets INTO @Name;
WHILE @@FETCH_STATUS=0
BEGIN
    IF @Name NOT IN (N'LogisticsERP_AuthIntegration',N'LogisticsERP_PreUpgradeSnapshot')
        THROW 62004, 'Unexpected database target. Stopped.', 1;
    SET @Sql=N'DROP DATABASE '+QUOTENAME(@Name)+N';';
    EXEC sys.sp_executesql @Sql;
    PRINT N'Dropped: '+@Name;
    FETCH NEXT FROM drop_targets INTO @Name;
END;
CLOSE drop_targets;
DEALLOCATE drop_targets;
SELECT name AS RemainingLogisticsDatabase FROM sys.databases
WHERE name LIKE N'LogisticsERP[_]%' ORDER BY name;
