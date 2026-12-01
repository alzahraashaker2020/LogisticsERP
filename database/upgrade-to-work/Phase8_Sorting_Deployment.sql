IF DB_NAME()<>N'LogisticsERP_Test' THROW 61007,'Wrong work upgrade target.',1;
GO
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO
CREATE OR ALTER PROCEDURE ops.usp_ApiSorting_Create
 @CompanyID bigint,@ActorID bigint,@WarehouseID bigint,@BatchNo nvarchar(50),@Items nvarchar(max)
AS
BEGIN
 SET NOCOUNT ON;SET XACT_ABORT ON;
 BEGIN TRY
 IF ISJSON(@Items,ARRAY)<>1 OR @Items IS NULL THROW 59601,'Items must be an array.',1;
 DECLARE @input TABLE(ID bigint,ExpectedVersion binary(8),Reason varchar(40));
 INSERT @input(ID,ExpectedVersion) SELECT ID,CASE WHEN LEN(Version)=16 THEN TRY_CONVERT(binary(8),Version,2) END FROM OPENJSON(@Items) WITH(ID bigint '$.Id',Version varchar(64) '$.Version');
 IF (SELECT COUNT(*) FROM @input) NOT BETWEEN 1 AND 100 OR EXISTS(SELECT 1 FROM @input WHERE ID IS NULL OR ID<=0) OR (SELECT COUNT(*) FROM @input)<>(SELECT COUNT(DISTINCT ID) FROM @input) THROW 59601,'Invalid or duplicate shipment items.',1;
 BEGIN TRANSACTION;
 IF NOT EXISTS(SELECT 1 FROM core.Company WITH(UPDLOCK,HOLDLOCK) WHERE CompanyID=@CompanyID AND IsActive=1) THROW 59602,'Company is inactive or missing.',1;
 IF NOT EXISTS(SELECT 1 FROM sec.AppUser WHERE UserID=@ActorID AND CompanyID=@CompanyID AND IsActive=1) THROW 59600,'Actor not found.',1;
 DECLARE @branch bigint,@active bit;
 SELECT @branch=b.BranchID,@active=CASE WHEN b.IsActive=1 AND w.IsActive=1 THEN 1 ELSE 0 END FROM core.Warehouse w JOIN core.Branch b ON b.BranchID=w.BranchID WHERE w.WarehouseID=@WarehouseID AND b.CompanyID=@CompanyID;
 IF @branch IS NULL THROW 59600,'Warehouse not found.',1;
 IF @active<>1 THROW 59602,'Warehouse or branch is inactive.',1;
 DECLARE @found bigint;
 SELECT @found=COUNT_BIG(*) FROM ops.Shipment s WITH(UPDLOCK,HOLDLOCK) JOIN @input i ON i.ID=s.ShipmentID WHERE s.CompanyID=@CompanyID;
 UPDATE i SET Reason=CASE
 WHEN s.ShipmentID IS NULL THEN 'NOT_FOUND'
 WHEN i.ExpectedVersion IS NULL THEN 'INVALID_VERSION'
 WHEN s.RowVersion<>i.ExpectedVersion THEN 'STALE_VERSION'
 WHEN s.CurrentStatusCode=N'SORTED' OR EXISTS(SELECT 1 FROM ops.SortingBatchShipment bs WHERE bs.ShipmentID=i.ID) THEN 'ALREADY_SORTED'
 WHEN s.ReceivedAt IS NULL THEN 'NOT_RECEIVED'
 WHEN s.CurrentStatusCode<>N'RECEIVED_FROM_MERCHANT' OR s.CurrentLocationType<>N'WAREHOUSE' THEN 'INVALID_STATE'
 WHEN s.BranchID<>@branch OR s.ReceivingWarehouseID IS NULL OR s.ReceivingWarehouseID<>@WarehouseID THEN 'WRONG_WAREHOUSE'
 WHEN NOT EXISTS(SELECT 1 FROM ops.CustodyHistory c WITH(UPDLOCK,HOLDLOCK) WHERE c.ShipmentID=i.ID AND c.ToAt IS NULL AND c.HolderType=N'WAREHOUSE' AND c.WarehouseID=@WarehouseID) THEN 'INCONSISTENT_CUSTODY'
 ELSE NULL END FROM @input i LEFT JOIN ops.Shipment s ON s.ShipmentID=i.ID AND s.CompanyID=@CompanyID;
 DECLARE @accepted TABLE(ID bigint,ExpectedVersion binary(8));
 INSERT @accepted SELECT ID,ExpectedVersion FROM @input WHERE Reason IS NULL;
 IF NOT EXISTS(SELECT 1 FROM @accepted) BEGIN
  COMMIT;
  SELECT CAST(NULL AS bigint) AS SortingBatchID;
  SELECT ID AS ShipmentID FROM @accepted;
  SELECT ID AS ShipmentID,Reason FROM @input WHERE Reason IS NOT NULL ORDER BY ID;
  RETURN;
 END;
 IF NOT EXISTS(SELECT 1 FROM ref.ShipmentStatus WHERE StatusCode=N'SORTED' AND IsActive=1) THROW 59602,'Sorting status is unavailable.',1;
 DECLARE @clock datetime2(7)=SYSUTCDATETIME(),@now datetime2(0),@batch bigint;
 SET @now=DATEADD(NANOSECOND,-DATEPART(NANOSECOND,@clock),@clock);
 DECLARE @ids TABLE(ID bigint);
 INSERT ops.SortingBatch(CompanyID,BranchID,WarehouseID,BatchNo,CreatedByUserID,CreatedAt) OUTPUT inserted.SortingBatchID INTO @ids VALUES(@CompanyID,@branch,@WarehouseID,@BatchNo,@ActorID,@now);
 SELECT @batch=ID FROM @ids;
 INSERT ops.SortingBatchShipment(SortingBatchID,ShipmentID,AddedAt) SELECT @batch,ID,@now FROM @accepted;
 UPDATE s SET CurrentStatusCode=N'SORTED' FROM ops.Shipment s JOIN @accepted i ON i.ID=s.ShipmentID WHERE s.CompanyID=@CompanyID AND s.RowVersion=i.ExpectedVersion;
 IF @@ROWCOUNT<>(SELECT COUNT(*) FROM @accepted) THROW 59603,'Shipment versions changed; reload.',1;
 INSERT ops.ShipmentStatusHistory(ShipmentID,FromStatusCode,ToStatusCode,ChangedByUserID,BranchID,Notes,ChangedAt) SELECT ID,N'RECEIVED_FROM_MERCHANT',N'SORTED',@ActorID,@branch,N'Sorting batch '+@BatchNo,@now FROM @accepted;
 INSERT admin.AuditLog(CompanyID,UserID,BranchID,EntityType,EntityID,ActionCode,OldValueJson,NewValueJson) SELECT @CompanyID,@ActorID,@branch,N'ops.Shipment',CONVERT(nvarchar(100),ID),N'SORT',N'{"StatusCode":"RECEIVED_FROM_MERCHANT"}',(SELECT N'SORTED' AS StatusCode,@batch AS SortingBatchID FOR JSON PATH,WITHOUT_ARRAY_WRAPPER) FROM @accepted;
 DECLARE @json nvarchar(max)=(SELECT @batch AS SortingBatchID,@BatchNo AS BatchNo,@WarehouseID AS WarehouseID,JSON_QUERY((SELECT ID AS ShipmentID FROM @accepted ORDER BY ID FOR JSON PATH)) AS Shipments FOR JSON PATH,WITHOUT_ARRAY_WRAPPER);
 INSERT admin.AuditLog(CompanyID,UserID,BranchID,EntityType,EntityID,ActionCode,NewValueJson) VALUES(@CompanyID,@ActorID,@branch,N'ops.SortingBatch',CONVERT(nvarchar(100),@batch),N'CREATE',@json);
 COMMIT;
 SELECT @batch AS SortingBatchID;
 SELECT ID AS ShipmentID FROM @accepted ORDER BY ID;
 SELECT ID AS ShipmentID,Reason FROM @input WHERE Reason IS NOT NULL ORDER BY ID;
 END TRY
 BEGIN CATCH
 IF XACT_STATE()<>0 ROLLBACK;
 THROW;
 END CATCH
END;
GO
BEGIN TRANSACTION;
INSERT sec.Permission(PermissionCode,Description) SELECT code,description FROM(VALUES(N'OPS_SORTING_READ',N'Read company sorting batches'),(N'OPS_SORTING_CREATE',N'Sort received shipments in a warehouse'))p(code,description) WHERE NOT EXISTS(SELECT 1 FROM sec.Permission WHERE PermissionCode=p.code);
IF DATABASE_PRINCIPAL_ID(N'logistics_auth_runtime') IS NOT NULL BEGIN
 GRANT SELECT ON OBJECT::ops.SortingBatch TO logistics_auth_runtime;
 GRANT SELECT ON OBJECT::ops.SortingBatchShipment TO logistics_auth_runtime;
 GRANT EXECUTE ON OBJECT::ops.usp_ApiSorting_Create TO logistics_auth_runtime;
 DENY INSERT,UPDATE,DELETE ON OBJECT::ops.SortingBatch TO logistics_auth_runtime;
 DENY INSERT,UPDATE,DELETE ON OBJECT::ops.SortingBatchShipment TO logistics_auth_runtime;
END;
COMMIT;

