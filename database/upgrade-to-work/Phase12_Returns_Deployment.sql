IF DB_NAME()<>N'LogisticsERP_Test' THROW 61007,'Wrong work upgrade target.',1;
GO
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO
IF OBJECT_ID(N'ops.ApiReturnContext',N'U') IS NULL CREATE TABLE ops.ApiReturnContext(ReturnRequestID bigint NOT NULL CONSTRAINT PK_ApiReturnContext PRIMARY KEY,SourceStatusCode nvarchar(40) NOT NULL,AssignmentID bigint NOT NULL,CONSTRAINT FK_ApiReturnContext_Request FOREIGN KEY(ReturnRequestID) REFERENCES ops.ReturnRequest(ReturnRequestID),CONSTRAINT FK_ApiReturnContext_Assignment FOREIGN KEY(AssignmentID) REFERENCES ops.Assignment(AssignmentID));
GO
CREATE OR ALTER PROCEDURE ops.usp_ApiReturn_Mutate
 @CompanyID bigint,@ActorID bigint,@ShipmentID bigint,@ExpectedVersion binary(8),@Action nvarchar(20),@ReturnRequestID bigint=NULL,@ReasonCode nvarchar(50)=NULL,@Notes nvarchar(1000)=NULL,@WarehouseID bigint=NULL
AS
BEGIN
 SET NOCOUNT ON;SET XACT_ABORT ON;
 BEGIN TRY
 IF @Action NOT IN(N'REQUEST',N'APPROVE',N'REJECT',N'START',N'RECEIVE',N'COMPLETE') THROW 60001,'Invalid return action.',1;
 BEGIN TRAN;
 IF NOT EXISTS(SELECT 1 FROM core.Company WITH(UPDLOCK,HOLDLOCK) WHERE CompanyID=@CompanyID AND IsActive=1) THROW 60002,'Company is inactive.',1;
 IF NOT EXISTS(SELECT 1 FROM sec.AppUser WHERE UserID=@ActorID AND CompanyID=@CompanyID AND IsActive=1) THROW 60000,'Actor not found.',1;
 DECLARE @branch bigint,@merchant bigint,@version binary(8),@status nvarchar(40),@location nvarchar(30);
 SELECT @branch=BranchID,@merchant=MerchantID,@version=RowVersion,@status=CurrentStatusCode,@location=CurrentLocationType FROM ops.Shipment WITH(UPDLOCK,HOLDLOCK) WHERE ShipmentID=@ShipmentID AND CompanyID=@CompanyID;
 IF @branch IS NULL THROW 60000,'Shipment not found.',1;
 IF @ExpectedVersion IS NULL OR @version<>@ExpectedVersion THROW 60003,'Shipment changed; reload.',1;
 IF NOT EXISTS(SELECT 1 FROM core.Branch WHERE BranchID=@branch AND CompanyID=@CompanyID AND IsActive=1) THROW 60002,'Branch is inactive.',1;
 DECLARE @assignment bigint,@type nvarchar(20),@courier bigint,@agent bigint,@source nvarchar(40),@returnStatus nvarchar(30),@target nvarchar(40),@clock datetime2(7)=SYSUTCDATETIME(),@now datetime2(0),@custody bigint,@from datetime2(0),@currentWarehouse bigint;
 SET @now=DATEADD(NANOSECOND,-DATEPART(NANOSECOND,@clock),@clock);
 IF @Action=N'REQUEST' BEGIN
  IF NULLIF(LTRIM(RTRIM(@ReasonCode)),N'') IS NULL OR NULLIF(LTRIM(RTRIM(@Notes)),N'') IS NULL THROW 60001,'Return reason and notes are required.',1;
  IF @status NOT IN(N'CUSTOMER_REFUSED',N'RECEIVED_BY_COURIER',N'RECEIVED_BY_AGENT') OR @location NOT IN(N'COURIER',N'AGENT') OR EXISTS(SELECT 1 FROM ops.DeliveryAttempt WHERE ShipmentID=@ShipmentID AND ResultCode=N'DELIVERED') THROW 60002,'Only undelivered assignee-held shipments can enter this return flow.',1;
  IF EXISTS(SELECT 1 FROM ops.ReturnRequest WHERE ShipmentID=@ShipmentID AND StatusCode<>N'REJECTED') THROW 60002,'A return already exists.',1;
  SELECT @assignment=a.AssignmentID,@type=a.AssigneeType,@courier=a.CourierID,@agent=a.AgentID FROM ops.Assignment a JOIN ops.CustodyHistory h ON h.AssignmentID=a.AssignmentID AND h.ShipmentID=a.ShipmentID WHERE a.ShipmentID=@ShipmentID AND a.StatusCode=N'CONFIRMED' AND a.ReceiptConfirmedAt IS NOT NULL AND h.ToAt IS NULL AND h.HolderType=a.AssigneeType AND h.HolderType=@location AND ((a.AssigneeType=N'COURIER' AND a.CourierID=h.CourierID) OR (a.AssigneeType=N'AGENT' AND a.AgentID=h.AgentID));
  IF @assignment IS NULL THROW 60002,'Current assignment custody is inconsistent.',1;
  DECLARE @ids TABLE(ID bigint);
  INSERT ops.ReturnRequest(ShipmentID,RequestedByUserID,ReasonCode,ReasonNotes,StatusCode,RequestedAt) OUTPUT inserted.ReturnRequestID INTO @ids VALUES(@ShipmentID,@ActorID,@ReasonCode,@Notes,N'REQUESTED',@now);
  SELECT @ReturnRequestID=ID FROM @ids;
  INSERT ops.ApiReturnContext(ReturnRequestID,SourceStatusCode,AssignmentID) VALUES(@ReturnRequestID,@status,@assignment);
  SET @target=N'RETURN_REQUESTED';SET @returnStatus=N'REQUESTED';
 END ELSE BEGIN
  SELECT @returnStatus=r.StatusCode,@source=x.SourceStatusCode,@assignment=x.AssignmentID FROM ops.ReturnRequest r WITH(UPDLOCK,HOLDLOCK) JOIN ops.ApiReturnContext x ON x.ReturnRequestID=r.ReturnRequestID WHERE r.ReturnRequestID=@ReturnRequestID AND r.ShipmentID=@ShipmentID;
  IF @returnStatus IS NULL THROW 60000,'Managed return request not found.',1;
  SELECT @type=AssigneeType,@courier=CourierID,@agent=AgentID FROM ops.Assignment WHERE AssignmentID=@assignment AND ShipmentID=@ShipmentID AND StatusCode=N'CONFIRMED';
  IF @type IS NULL THROW 60002,'Return assignment is inconsistent.',1;
  IF (@Action IN(N'APPROVE',N'REJECT') AND (@returnStatus<>N'REQUESTED' OR @status<>N'RETURN_REQUESTED')) OR (@Action=N'START' AND (@returnStatus<>N'APPROVED' OR @status<>N'RETURN_APPROVED')) OR (@Action=N'RECEIVE' AND (@returnStatus<>N'IN_PROGRESS' OR @status<>N'RETURN_IN_PROGRESS')) OR (@Action=N'COMPLETE' AND (@returnStatus<>N'IN_PROGRESS' OR @status<>N'RETURNED_TO_WAREHOUSE')) THROW 60002,'Return is not in the required state.',1;
  IF @Action<>N'COMPLETE' AND (@location<>@type OR NOT EXISTS(SELECT 1 FROM ops.CustodyHistory WHERE ShipmentID=@ShipmentID AND AssignmentID=@assignment AND HolderType=@type AND ToAt IS NULL AND ((@type=N'COURIER' AND CourierID=@courier) OR (@type=N'AGENT' AND AgentID=@agent)))) THROW 60002,'Current assignee custody is inconsistent.',1;
  IF @Action=N'APPROVE' BEGIN
   SET @target=N'RETURN_APPROVED';SET @returnStatus=N'APPROVED';
   UPDATE ops.ReturnRequest SET StatusCode=@returnStatus,ReviewedByUserID=@ActorID,ReviewedAt=@now WHERE ReturnRequestID=@ReturnRequestID;
  END;
  IF @Action=N'REJECT' BEGIN
   IF NULLIF(LTRIM(RTRIM(@Notes)),N'') IS NULL THROW 60001,'Rejection details are required.',1;
   SET @target=@source;SET @returnStatus=N'REJECTED';
   UPDATE ops.ReturnRequest SET StatusCode=@returnStatus,ReviewedByUserID=@ActorID,ReviewedAt=@now WHERE ReturnRequestID=@ReturnRequestID;
  END;
  IF @Action=N'START' BEGIN SET @target=N'RETURN_IN_PROGRESS';SET @returnStatus=N'IN_PROGRESS';UPDATE ops.ReturnRequest SET StatusCode=@returnStatus WHERE ReturnRequestID=@ReturnRequestID;END;
  IF @Action=N'RECEIVE' BEGIN
   IF @WarehouseID IS NULL OR @WarehouseID<=0 THROW 60001,'Return warehouse is required.',1;
   IF NOT EXISTS(SELECT 1 FROM core.Warehouse WHERE WarehouseID=@WarehouseID AND BranchID=@branch AND IsActive=1) THROW 60002,'Active return warehouse in the shipment branch is required.',1;
   SELECT @custody=CustodyHistoryID,@from=FromAt FROM ops.CustodyHistory WITH(UPDLOCK,HOLDLOCK) WHERE ShipmentID=@ShipmentID AND ToAt IS NULL;
   IF @from>@now THROW 60002,'Custody time is inconsistent.',1;
   UPDATE ops.CustodyHistory SET ToAt=@now WHERE CustodyHistoryID=@custody;
   INSERT ops.CustodyHistory(ShipmentID,AssignmentID,HolderType,WarehouseID,FromAt,ConfirmedByUserID) VALUES(@ShipmentID,@assignment,N'WAREHOUSE',@WarehouseID,@now,@ActorID);
   SET @target=N'RETURNED_TO_WAREHOUSE';SET @location=N'WAREHOUSE';
  END;
  IF @Action=N'COMPLETE' BEGIN
   IF @location<>N'WAREHOUSE' THROW 60002,'Return must be in warehouse before merchant handover.',1;
   SELECT @custody=CustodyHistoryID,@from=FromAt,@currentWarehouse=WarehouseID FROM ops.CustodyHistory WITH(UPDLOCK,HOLDLOCK) WHERE ShipmentID=@ShipmentID AND AssignmentID=@assignment AND HolderType=N'WAREHOUSE' AND ToAt IS NULL;
   IF @custody IS NULL OR @from>@now OR NOT EXISTS(SELECT 1 FROM core.Warehouse WHERE WarehouseID=@currentWarehouse AND BranchID=@branch AND IsActive=1) THROW 60002,'Return warehouse custody is inconsistent.',1;
   UPDATE ops.CustodyHistory SET ToAt=@now WHERE CustodyHistoryID=@custody;
   INSERT ops.CustodyHistory(ShipmentID,AssignmentID,HolderType,FromAt,ConfirmedByUserID) VALUES(@ShipmentID,@assignment,N'RETURNED_TO_MERCHANT',@now,@ActorID);
   SET @target=N'RETURNED_TO_MERCHANT';SET @location=N'RETURNED_TO_MERCHANT';SET @returnStatus=N'COMPLETED';
   UPDATE ops.ReturnRequest SET StatusCode=@returnStatus WHERE ReturnRequestID=@ReturnRequestID;
  END;
 END;
 IF NOT EXISTS(SELECT 1 FROM ref.ShipmentStatus WHERE StatusCode=@target AND IsActive=1) OR NOT EXISTS(SELECT 1 FROM ref.ReturnStatus WHERE StatusCode=@returnStatus AND IsActive=1) OR NOT EXISTS(SELECT 1 FROM ref.ShipmentLocationType WHERE LocationTypeCode=@location AND IsActive=1) THROW 60002,'Return status or location is unavailable.',1;
 UPDATE ops.Shipment SET CurrentStatusCode=@target,CurrentLocationType=@location WHERE ShipmentID=@ShipmentID AND RowVersion=@ExpectedVersion;
 IF @@ROWCOUNT<>1 THROW 60003,'Shipment changed; reload.',1;
 SELECT @version=RowVersion FROM ops.Shipment WHERE ShipmentID=@ShipmentID;
 INSERT ops.ShipmentStatusHistory(ShipmentID,FromStatusCode,ToStatusCode,ChangedByUserID,BranchID,Notes,ChangedAt) VALUES(@ShipmentID,@status,@target,@ActorID,@branch,@Notes,@now);
 DECLARE @json nvarchar(max)=(SELECT @ShipmentID AS ShipmentID,@ReturnRequestID AS ReturnRequestID,@target AS ShipmentStatus,@returnStatus AS ReturnStatus,@WarehouseID AS WarehouseID,@Notes AS Notes FOR JSON PATH,WITHOUT_ARRAY_WRAPPER);
 INSERT admin.AuditLog(CompanyID,UserID,BranchID,EntityType,EntityID,ActionCode,NewValueJson) VALUES(@CompanyID,@ActorID,@branch,N'ops.ReturnRequest',CONVERT(nvarchar(100),@ReturnRequestID),@Action,@json);
 COMMIT;
 SELECT @ReturnRequestID AS ID,@version AS RowVersion;
 END TRY
 BEGIN CATCH
 IF XACT_STATE()<>0 ROLLBACK;
 THROW;
 END CATCH
END;
GO
BEGIN TRAN;
INSERT sec.Permission(PermissionCode,Description) SELECT code,code FROM(VALUES(N'OPS_RETURNS_READ'),(N'OPS_RETURNS_REQUEST'),(N'OPS_RETURNS_REVIEW'),(N'OPS_RETURNS_START'),(N'OPS_RETURNS_RECEIVE'),(N'OPS_RETURNS_COMPLETE'))p(code) WHERE NOT EXISTS(SELECT 1 FROM sec.Permission WHERE PermissionCode=p.code);
IF DATABASE_PRINCIPAL_ID(N'logistics_auth_runtime') IS NOT NULL BEGIN
 GRANT SELECT ON OBJECT::ops.ReturnRequest TO logistics_auth_runtime;
 GRANT EXECUTE ON OBJECT::ops.usp_ApiReturn_Mutate TO logistics_auth_runtime;
 DENY INSERT,UPDATE,DELETE ON OBJECT::ops.ReturnRequest TO logistics_auth_runtime;
 DENY SELECT,INSERT,UPDATE,DELETE ON OBJECT::ops.ApiReturnContext TO logistics_auth_runtime;
END;
COMMIT;
