IF DB_NAME()<>N'LogisticsERP_Test' THROW 61007,'Wrong work upgrade target.',1;
GO
SET QUOTED_IDENTIFIER ON;SET ANSI_NULLS ON;SET XACT_ABORT ON;
IF DB_NAME()<>N'LogisticsERP_Test' THROW 60501,'Deploy only to integration database.',1;
IF OBJECT_ID(N'ops.ApiDeliverySchedule') IS NULL CREATE TABLE ops.ApiDeliverySchedule(DeliveryAttemptID bigint NOT NULL PRIMARY KEY REFERENCES ops.DeliveryAttempt(DeliveryAttemptID),ScheduledAt datetime2(7) NOT NULL,RecordedBy bigint NOT NULL REFERENCES sec.AppUser(UserID),RecordedAt datetime2(7) NOT NULL DEFAULT SYSUTCDATETIME());
GO
CREATE OR ALTER PROCEDURE ops.usp_ApiShipment_Operation @CompanyID bigint,@ActorID bigint,@ShipmentID bigint,@ExpectedVersion binary(8),@Action nvarchar(20),@Reason nvarchar(1000),@CustomerName nvarchar(200)=NULL,@CustomerMobile nvarchar(30)=NULL,@CustomerAddress nvarchar(500)=NULL
AS
BEGIN
 SET NOCOUNT ON;SET XACT_ABORT ON;
 BEGIN TRY BEGIN TRAN;
 IF NOT EXISTS(SELECT 1 FROM core.Company WITH(UPDLOCK,HOLDLOCK) WHERE CompanyID=@CompanyID AND IsActive=1) THROW 60502,'Company is inactive.',1;
 IF NOT EXISTS(SELECT 1 FROM sec.AppUser WHERE CompanyID=@CompanyID AND UserID=@ActorID AND IsActive=1) THROW 60500,'Actor not found.',1;
 DECLARE @branch bigint,@status nvarchar(40),@location nvarchar(30),@version binary(8),@received datetime2(0),@warehouse bigint,@old nvarchar(max),@json nvarchar(max);
 SELECT @branch=BranchID,@status=CurrentStatusCode,@location=CurrentLocationType,@version=RowVersion,@received=ReceivedAt,@warehouse=ReceivingWarehouseID,@old=(SELECT CustomerName,CustomerMobile,CustomerAddress,CurrentStatusCode AS status FOR JSON PATH,WITHOUT_ARRAY_WRAPPER) FROM ops.Shipment WITH(UPDLOCK,HOLDLOCK) WHERE ShipmentID=@ShipmentID AND CompanyID=@CompanyID;
 IF @branch IS NULL THROW 60500,'Shipment not found.',1;
 IF @ExpectedVersion IS NULL OR @ExpectedVersion<>@version THROW 60503,'Shipment changed; reload.',1;
 IF NULLIF(LTRIM(RTRIM(@Reason)),N'') IS NULL THROW 60501,'Change reason required.',1;
 IF @Action=N'CANCEL' BEGIN
 IF @status NOT IN(N'CREATED',N'NOT_RECEIVED') OR @location<>N'MERCHANT' OR @received IS NOT NULL OR @warehouse IS NOT NULL OR EXISTS(SELECT 1 FROM ops.Assignment WHERE ShipmentID=@ShipmentID) OR EXISTS(SELECT 1 FROM ops.CollectionTransaction WHERE ShipmentID=@ShipmentID) OR EXISTS(SELECT 1 FROM fin.ApiShippingCharge WHERE ShipmentID=@ShipmentID) OR EXISTS(SELECT 1 FROM ops.CustodyHistory WHERE ShipmentID=@ShipmentID AND HolderType<>N'MERCHANT') THROW 60502,'Shipment cancellation is limited to shipments not yet physically received.',1;
 IF NOT EXISTS(SELECT 1 FROM ops.CustodyHistory WHERE ShipmentID=@ShipmentID AND HolderType=N'MERCHANT' AND ToAt IS NULL) THROW 60502,'Merchant custody is inconsistent.',1;
 IF NOT EXISTS(SELECT 1 FROM fin.FinancialSnapshot WHERE ShipmentID=@ShipmentID AND CollectedAmount=0 AND ApprovedAt IS NULL AND CourierPriceID IS NULL AND AgentPriceID IS NULL AND CourierCost=0 AND AgentCost=0) OR EXISTS(SELECT 1 FROM fin.LedgerEntry WHERE ShipmentID=@ShipmentID) THROW 60502,'Cancellation financial state requires reconciliation.',1;
 IF NOT EXISTS(SELECT 1 FROM ref.ShipmentStatus WHERE StatusCode=N'CANCELLED' AND IsActive=1) THROW 60502,'Cancelled status unavailable.',1;
 UPDATE ops.Shipment SET CurrentStatusCode=N'CANCELLED' WHERE ShipmentID=@ShipmentID;
 INSERT ops.ShipmentStatusHistory(ShipmentID,FromStatusCode,ToStatusCode,ChangedByUserID,BranchID,Notes) VALUES(@ShipmentID,@status,N'CANCELLED',@ActorID,@branch,@Reason);
 END ELSE IF @Action=N'CONTACT' BEGIN
 IF @status NOT IN(N'CREATED',N'NOT_RECEIVED',N'RECEIVED_FROM_MERCHANT',N'SORTED',N'ASSIGNED_TO_COURIER',N'ASSIGNED_TO_AGENT',N'RECEIVED_BY_COURIER',N'RECEIVED_BY_AGENT') OR EXISTS(SELECT 1 FROM ops.PostDeliveryReturn WHERE ShipmentID=@ShipmentID AND StatusCode NOT IN(N'REJECTED',N'CANCELLED')) THROW 60502,'Contact cannot change during departure, delivery or a return.',1;
 IF NULLIF(LTRIM(RTRIM(@CustomerName)),N'') IS NULL OR NULLIF(LTRIM(RTRIM(@CustomerMobile)),N'') IS NULL OR NULLIF(LTRIM(RTRIM(@CustomerAddress)),N'') IS NULL THROW 60501,'Customer contact fields required.',1;
 UPDATE ops.Shipment SET CustomerName=@CustomerName,CustomerMobile=@CustomerMobile,CustomerAddress=@CustomerAddress WHERE ShipmentID=@ShipmentID;
 END ELSE THROW 60501,'Unknown operation.',1;
 SELECT @version=RowVersion,@json=(SELECT ShipmentID AS id,CurrentStatusCode AS status,CurrentLocationType AS location,CustomerName AS customerName,CustomerMobile AS customerMobile,CustomerAddress AS customerAddress FOR JSON PATH,WITHOUT_ARRAY_WRAPPER) FROM ops.Shipment WHERE ShipmentID=@ShipmentID;
 INSERT admin.AuditLog(CompanyID,UserID,BranchID,EntityType,EntityID,ActionCode,OldValueJson,NewValueJson) VALUES(@CompanyID,@ActorID,@branch,N'ops.Shipment',CONVERT(nvarchar(100),@ShipmentID),@Action,@old,(SELECT JSON_QUERY(@json) AS shipment,@Reason AS reason FOR JSON PATH,WITHOUT_ARRAY_WRAPPER));
 COMMIT;SELECT @json AS Json,@version AS RowVersion;
 END TRY BEGIN CATCH IF XACT_STATE()<>0 ROLLBACK;THROW;END CATCH
END;
GO
CREATE OR ALTER PROCEDURE ops.usp_ApiDeliverySchedule_Read @CompanyID bigint,@Page int=1,@PageSize int=25,@DueBefore datetime2(7)=NULL
AS
BEGIN
 SET NOCOUNT ON;SET XACT_ABORT ON;BEGIN TRY BEGIN TRAN;
 DECLARE @company bigint,@offset bigint=(CONVERT(bigint,@Page)-1)*@PageSize;SELECT @company=CompanyID FROM core.Company WITH(UPDLOCK,HOLDLOCK) WHERE CompanyID=@CompanyID;
 DECLARE @rows TABLE(ShipmentID bigint,TrackingNo nvarchar(100),BranchID bigint,AssignmentID bigint,CourierID bigint,AgentID bigint,DeliveryAttemptID bigint,ScheduledAt datetime2(7));
 INSERT @rows SELECT s.ShipmentID,s.TrackingNo,s.BranchID,a.AssignmentID,a.CourierID,a.AgentID,d.DeliveryAttemptID,q.ScheduledAt FROM ops.Shipment s CROSS APPLY(SELECT TOP(1) * FROM ops.DeliveryAttempt WHERE ShipmentID=s.ShipmentID ORDER BY AttemptNo DESC)d JOIN ops.ApiDeliverySchedule q ON q.DeliveryAttemptID=d.DeliveryAttemptID JOIN ops.Assignment a ON a.AssignmentID=d.AssignmentID WHERE s.CompanyID=@CompanyID AND s.CurrentStatusCode IN(N'RECEIVED_BY_COURIER',N'RECEIVED_BY_AGENT') AND d.ResultCode=N'RESCHEDULE' AND a.StatusCode=N'CONFIRMED' AND (@DueBefore IS NULL OR q.ScheduledAt<=@DueBefore);
 DECLARE @json nvarchar(max)=(SELECT (SELECT COUNT_BIG(*) FROM @rows) AS totalCount,@Page AS page,@PageSize AS pageSize,N'UTC' AS timeZone,JSON_QUERY(COALESCE((SELECT ShipmentID AS shipmentId,TrackingNo AS trackingNo,BranchID AS branchId,AssignmentID AS assignmentId,CourierID AS courierId,AgentID AS agentId,DeliveryAttemptID AS attemptId,ScheduledAt AS scheduledAt FROM @rows ORDER BY ScheduledAt,ShipmentID OFFSET @offset ROWS FETCH NEXT @PageSize ROWS ONLY FOR JSON PATH),N'[]')) AS items FOR JSON PATH,WITHOUT_ARRAY_WRAPPER);
 COMMIT;SELECT @json AS Json;END TRY BEGIN CATCH IF XACT_STATE()<>0 ROLLBACK;THROW;END CATCH
END;
GO
INSERT sec.Permission(PermissionCode,Description) SELECT p.code,p.code FROM(VALUES(N'OPS_SHIPMENTS_CANCEL'),(N'OPS_SHIPMENTS_CONTACT_EDIT'))p(code) WHERE NOT EXISTS(SELECT 1 FROM sec.Permission WHERE PermissionCode=p.code);
GRANT EXECUTE ON ops.usp_ApiShipment_Operation TO logistics_auth_runtime;
GRANT EXECUTE ON ops.usp_ApiDeliverySchedule_Read TO logistics_auth_runtime;
GRANT SELECT ON ops.ApiDeliverySchedule TO logistics_auth_runtime;
DENY INSERT,UPDATE,DELETE ON ops.ApiDeliverySchedule TO logistics_auth_runtime;
GO

