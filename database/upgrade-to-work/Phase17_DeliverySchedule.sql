IF DB_NAME()<>N'LogisticsERP_Test' THROW 61007,'Wrong work upgrade target.',1;
GO
SET QUOTED_IDENTIFIER ON;SET ANSI_NULLS ON;IF DB_NAME()<>N'LogisticsERP_Test' THROW 60501,'Deploy only to integration database.',1;
GO
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO
CREATE OR ALTER PROCEDURE ops.usp_ApiDelivery_Mutate
 @CompanyID bigint,@ActorID bigint,@ShipmentID bigint,@ExpectedVersion binary(8),@ResultCode nvarchar(40)=NULL,@ReceiverName nvarchar(200)=NULL,@Notes nvarchar(1000)=NULL,@ScheduledAt datetime2(7)=NULL
AS
BEGIN
 SET NOCOUNT ON;SET XACT_ABORT ON;
 BEGIN TRY
 BEGIN TRAN;
 IF NOT EXISTS(SELECT 1 FROM core.Company WITH(UPDLOCK,HOLDLOCK) WHERE CompanyID=@CompanyID AND IsActive=1) THROW 59802,'Company is inactive.',1;
 IF NOT EXISTS(SELECT 1 FROM sec.AppUser WHERE CompanyID=@CompanyID AND UserID=@ActorID AND IsActive=1) THROW 59800,'Actor not found.',1;
 DECLARE @branch bigint,@version binary(8),@status nvarchar(40),@location nvarchar(30);
 SELECT @branch=BranchID,@version=RowVersion,@status=CurrentStatusCode,@location=CurrentLocationType FROM ops.Shipment WITH(UPDLOCK,HOLDLOCK) WHERE CompanyID=@CompanyID AND ShipmentID=@ShipmentID;
 IF @branch IS NULL THROW 59800,'Shipment not found.',1;
 IF @ExpectedVersion IS NULL OR @version<>@ExpectedVersion THROW 59803,'Shipment changed; reload.',1;
 IF NOT EXISTS(SELECT 1 FROM core.Branch WHERE BranchID=@branch AND CompanyID=@CompanyID AND IsActive=1) THROW 59802,'Branch is inactive.',1;
 DECLARE @assignment bigint,@type nvarchar(20),@courier bigint,@agent bigint,@confirmed datetime2(0),@count int;
 SELECT @count=COUNT(*) FROM ops.Assignment WITH(UPDLOCK,HOLDLOCK) WHERE ShipmentID=@ShipmentID AND StatusCode=N'CONFIRMED' AND ReceiptConfirmedAt IS NOT NULL;
 IF @count<>1 THROW 59802,'Exactly one confirmed assignment is required.',1;
 SELECT @assignment=AssignmentID,@type=AssigneeType,@courier=CourierID,@agent=AgentID,@confirmed=ReceiptConfirmedAt FROM ops.Assignment WHERE ShipmentID=@ShipmentID AND StatusCode=N'CONFIRMED';
 IF @type NOT IN(N'COURIER',N'AGENT') OR @location<>@type THROW 59802,'Assignment location is inconsistent.',1;
 IF @ResultCode IS NULL AND @type=N'COURIER' AND NOT EXISTS(SELECT 1 FROM party.Courier WHERE CourierID=@courier AND CompanyID=@CompanyID AND BranchID=@branch AND IsActive=1) THROW 59802,'Courier is inactive or in another branch.',1;
 IF @ResultCode IS NULL AND @type=N'AGENT' AND (NOT EXISTS(SELECT 1 FROM party.Agent WHERE AgentID=@agent AND CompanyID=@CompanyID AND IsActive=1) OR NOT EXISTS(SELECT 1 FROM party.AgentBranch WHERE AgentID=@agent AND BranchID=@branch AND IsActive=1)) THROW 59802,'Agent or branch link is inactive.',1;
 DECLARE @custody bigint,@from datetime2(0),@clock datetime2(7)=SYSUTCDATETIME(),@now datetime2(0),@target nvarchar(40),@attempt bigint=NULL,@number int=NULL;
 SET @now=DATEADD(NANOSECOND,-DATEPART(NANOSECOND,@clock),@clock);
 SELECT @custody=CustodyHistoryID,@from=FromAt FROM ops.CustodyHistory WITH(UPDLOCK,HOLDLOCK) WHERE ShipmentID=@ShipmentID AND AssignmentID=@assignment AND HolderType=@type AND ToAt IS NULL AND ((@type=N'COURIER' AND CourierID=@courier) OR (@type=N'AGENT' AND AgentID=@agent));
 IF @custody IS NULL OR @from>@now OR @confirmed>@now THROW 59802,'Current assignment custody/time is inconsistent.',1;
 IF @ResultCode IS NULL BEGIN
  IF @status<>N'RECEIVED_BY_'+@type THROW 59802,'Shipment must be received by its assignee before departure.',1;
  SET @target=N'OUT_FOR_DELIVERY';
 END ELSE BEGIN
  IF @ScheduledAt IS NOT NULL AND (@ResultCode<>N'RESCHEDULE' OR @ScheduledAt<=SYSUTCDATETIME()) THROW 59801,'A future schedule applies only to RESCHEDULE.',1;
  IF @status<>N'OUT_FOR_DELIVERY' THROW 59802,'Shipment must be out for delivery before recording an attempt.',1;
  IF NOT EXISTS(SELECT 1 FROM ref.LookupValue WHERE LookupTypeCode=N'DELIVERY_RESULT' AND ValueCode=@ResultCode AND IsActive=1) THROW 59801,'Invalid delivery result.',1;
  IF @ResultCode=N'DELIVERED' AND NULLIF(LTRIM(RTRIM(@ReceiverName)),N'') IS NULL THROW 59801,'Receiver name is required.',1;
  IF @ResultCode<>N'DELIVERED' AND NULLIF(LTRIM(RTRIM(@Notes)),N'') IS NULL THROW 59801,'Failure/reschedule details are required.',1;
  IF @ResultCode<>N'DELIVERED' AND @ReceiverName IS NOT NULL THROW 59801,'Receiver name applies only to successful delivery.',1;
  SET @target=CASE @ResultCode WHEN N'DELIVERED' THEN N'DELIVERED' WHEN N'CUSTOMER_REFUSED' THEN N'CUSTOMER_REFUSED' ELSE N'RECEIVED_BY_'+@type END;
  SELECT @number=ISNULL(MAX(AttemptNo),0)+1 FROM ops.DeliveryAttempt WITH(UPDLOCK,HOLDLOCK) WHERE ShipmentID=@ShipmentID;
  DECLARE @ids TABLE(ID bigint);
  INSERT ops.DeliveryAttempt(ShipmentID,AssignmentID,AttemptNo,ResultCode,FailureReasonCode,AttemptAt,ReceiverName,Notes) OUTPUT inserted.DeliveryAttemptID INTO @ids VALUES(@ShipmentID,@assignment,@number,@ResultCode,CASE WHEN @ResultCode<>N'DELIVERED' THEN @ResultCode END,@now,@ReceiverName,@Notes);
  SELECT @attempt=ID FROM @ids;
  IF @ScheduledAt IS NOT NULL INSERT ops.ApiDeliverySchedule(DeliveryAttemptID,ScheduledAt,RecordedBy) VALUES(@attempt,@ScheduledAt,@ActorID);
  IF @ResultCode=N'DELIVERED' BEGIN
   UPDATE ops.CustodyHistory SET ToAt=@now WHERE CustodyHistoryID=@custody;
   INSERT ops.CustodyHistory(ShipmentID,AssignmentID,HolderType,FromAt,ConfirmedByUserID) VALUES(@ShipmentID,@assignment,N'CUSTOMER',@now,@ActorID);
   SET @location=N'CUSTOMER';
  END;
 END;
 IF NOT EXISTS(SELECT 1 FROM ref.ShipmentStatus WHERE StatusCode=@target AND IsActive=1) THROW 59802,'Delivery status is unavailable.',1;
 IF NOT EXISTS(SELECT 1 FROM ref.ShipmentLocationType WHERE LocationTypeCode=@location AND IsActive=1) THROW 59802,'Delivery location is unavailable.',1;
 UPDATE ops.Shipment SET CurrentStatusCode=@target,CurrentLocationType=@location WHERE ShipmentID=@ShipmentID AND RowVersion=@ExpectedVersion;
 IF @@ROWCOUNT<>1 THROW 59803,'Shipment changed; reload.',1;
 INSERT ops.ShipmentStatusHistory(ShipmentID,FromStatusCode,ToStatusCode,ChangedByUserID,BranchID,Notes,ChangedAt) VALUES(@ShipmentID,@status,@target,@ActorID,@branch,COALESCE(@Notes,N'Departed for delivery'),@now);
 DECLARE @json nvarchar(max)=(SELECT @assignment AS AssignmentID,@attempt AS DeliveryAttemptID,@number AS AttemptNo,@ResultCode AS ResultCode,@target AS StatusCode,@ScheduledAt AS ScheduledAt FOR JSON PATH,WITHOUT_ARRAY_WRAPPER);
 INSERT admin.AuditLog(CompanyID,UserID,BranchID,EntityType,EntityID,ActionCode,NewValueJson) VALUES(@CompanyID,@ActorID,@branch,N'ops.Shipment',CONVERT(nvarchar(100),@ShipmentID),CASE WHEN @ResultCode IS NULL THEN N'OUT_FOR_DELIVERY' ELSE N'DELIVERY_ATTEMPT' END,@json);
 COMMIT;
 SELECT @attempt AS AttemptID,@number AS AttemptNo,@target AS StatusCode,RowVersion FROM ops.Shipment WHERE ShipmentID=@ShipmentID;
 END TRY
 BEGIN CATCH
 IF XACT_STATE()<>0 ROLLBACK;
 THROW;
 END CATCH
END;
GO
BEGIN TRAN;
INSERT sec.Permission(PermissionCode,Description) SELECT code,code FROM(VALUES(N'OPS_DELIVERY_READ'),(N'OPS_DELIVERY_DISPATCH'),(N'OPS_DELIVERY_ATTEMPTS_CREATE'))p(code) WHERE NOT EXISTS(SELECT 1 FROM sec.Permission WHERE PermissionCode=p.code);
IF DATABASE_PRINCIPAL_ID(N'logistics_auth_runtime') IS NOT NULL BEGIN
 GRANT SELECT ON OBJECT::ops.DeliveryAttempt TO logistics_auth_runtime;
 GRANT EXECUTE ON OBJECT::ops.usp_ApiDelivery_Mutate TO logistics_auth_runtime;
 DENY INSERT,UPDATE,DELETE ON OBJECT::ops.DeliveryAttempt TO logistics_auth_runtime;
END;
COMMIT;

