IF DB_NAME()<>N'LogisticsERP_Test' THROW 61007,'Wrong work upgrade target.',1;
GO
SET QUOTED_IDENTIFIER ON;SET ANSI_NULLS ON;SET XACT_ABORT ON;
IF DB_NAME()<>N'LogisticsERP_Test' THROW 60501,'Deploy only to integration database.',1;
GO
CREATE OR ALTER PROCEDURE ops.usp_ApiAssignment_Cancel @CompanyID bigint,@ActorID bigint,@ShipmentID bigint,@ExpectedVersion binary(8),@AssignmentID bigint,@Reason nvarchar(1000)
AS
BEGIN
 SET NOCOUNT ON;SET XACT_ABORT ON;
 BEGIN TRY BEGIN TRAN;
 IF NOT EXISTS(SELECT 1 FROM core.Company WITH(UPDLOCK,HOLDLOCK) WHERE CompanyID=@CompanyID AND IsActive=1) THROW 59702,'Company is inactive.',1;
 IF NOT EXISTS(SELECT 1 FROM sec.AppUser WHERE CompanyID=@CompanyID AND UserID=@ActorID AND IsActive=1) THROW 59700,'Actor not found.',1;
 DECLARE @branch bigint,@version binary(8),@status nvarchar(40),@location nvarchar(30),@warehouse bigint,@type nvarchar(20),@astatus nvarchar(30),@receipt datetime2(0);
 SELECT @branch=BranchID,@version=RowVersion,@status=CurrentStatusCode,@location=CurrentLocationType,@warehouse=ReceivingWarehouseID FROM ops.Shipment WITH(UPDLOCK,HOLDLOCK) WHERE ShipmentID=@ShipmentID AND CompanyID=@CompanyID;
 IF @branch IS NULL THROW 59700,'Shipment not found.',1;
 SELECT @type=AssigneeType,@astatus=StatusCode,@receipt=ReceiptConfirmedAt FROM ops.Assignment WITH(UPDLOCK,HOLDLOCK) WHERE AssignmentID=@AssignmentID AND ShipmentID=@ShipmentID;
 IF @type IS NULL THROW 59700,'Assignment not found.',1;
 IF @ExpectedVersion IS NULL OR @version<>@ExpectedVersion THROW 59703,'Shipment changed; reload.',1;
 IF NULLIF(LTRIM(RTRIM(@Reason)),N'') IS NULL THROW 59701,'Cancellation reason required.',1;
 IF @astatus<>N'PENDING' OR @receipt IS NOT NULL OR @status<>N'ASSIGNED_TO_'+@type OR @location<>N'WAREHOUSE' THROW 59702,'Only pending assignments before physical handover can be cancelled.',1;
 IF NOT EXISTS(SELECT 1 FROM ops.CustodyHistory WHERE ShipmentID=@ShipmentID AND HolderType=N'WAREHOUSE' AND WarehouseID=@warehouse AND ToAt IS NULL) OR EXISTS(SELECT 1 FROM ops.CustodyHistory WHERE AssignmentID=@AssignmentID) THROW 59702,'Warehouse custody is inconsistent.',1;
 IF NOT EXISTS(SELECT 1 FROM ops.ApiAssignmentPricing p JOIN fin.FinancialSnapshot f ON f.ShipmentID=@ShipmentID WHERE p.AssignmentID=@AssignmentID AND p.CancelledAt IS NULL AND p.PriceType=@type AND p.PriceID=CASE @type WHEN N'COURIER' THEN f.CourierPriceID ELSE f.AgentPriceID END AND p.Fee=CASE @type WHEN N'COURIER' THEN f.CourierCost ELSE f.AgentCost END AND f.ApprovedAt IS NULL AND f.CollectedAmount=0 AND ((@type=N'COURIER' AND f.AgentPriceID IS NULL AND f.AgentCost=0) OR (@type=N'AGENT' AND f.CourierPriceID IS NULL AND f.CourierCost=0))) OR EXISTS(SELECT 1 FROM ops.CollectionTransaction WHERE ShipmentID=@ShipmentID) OR EXISTS(SELECT 1 FROM fin.ApiShippingCharge WHERE ShipmentID=@ShipmentID) THROW 59702,'Assignment financial state requires reconciliation.',1;
 IF NOT EXISTS(SELECT 1 FROM ref.AssignmentStatus WHERE StatusCode=N'CANCELLED' AND IsActive=1) OR NOT EXISTS(SELECT 1 FROM ref.ShipmentStatus WHERE StatusCode=N'SORTED' AND IsActive=1) THROW 59702,'Cancellation status unavailable.',1;
 UPDATE ops.ApiAssignmentPricing SET CancelReason=@Reason,CancelledBy=@ActorID,CancelledAt=SYSUTCDATETIME() WHERE AssignmentID=@AssignmentID;
 UPDATE ops.Assignment SET StatusCode=N'CANCELLED' WHERE AssignmentID=@AssignmentID;
 UPDATE fin.FinancialSnapshot SET CourierPriceID=NULL,AgentPriceID=NULL,CourierCost=0,AgentCost=0 WHERE ShipmentID=@ShipmentID;
 UPDATE ops.Shipment SET CurrentStatusCode=N'SORTED' WHERE ShipmentID=@ShipmentID;
 INSERT ops.ShipmentStatusHistory(ShipmentID,FromStatusCode,ToStatusCode,ChangedByUserID,BranchID,Notes) VALUES(@ShipmentID,@status,N'SORTED',@ActorID,@branch,@Reason);
 DECLARE @json nvarchar(max)=(SELECT @AssignmentID AS assignmentId,@Reason AS reason FOR JSON PATH,WITHOUT_ARRAY_WRAPPER);
 INSERT admin.AuditLog(CompanyID,UserID,BranchID,EntityType,EntityID,ActionCode,NewValueJson) VALUES(@CompanyID,@ActorID,@branch,N'ops.Assignment',CONVERT(nvarchar(100),@AssignmentID),N'CANCEL',@json);
 COMMIT;SELECT @AssignmentID AS AssignmentID,RowVersion,CAST(NULL AS bigint) AS PriceID,CAST(NULL AS decimal(18,2)) AS Fee FROM ops.Shipment WHERE ShipmentID=@ShipmentID;
 END TRY BEGIN CATCH IF XACT_STATE()<>0 ROLLBACK;THROW;END CATCH
END;
GO
INSERT sec.Permission(PermissionCode,Description) SELECT N'OPS_ASSIGNMENTS_CANCEL',N'Cancel pending assignment before custody handover' WHERE NOT EXISTS(SELECT 1 FROM sec.Permission WHERE PermissionCode=N'OPS_ASSIGNMENTS_CANCEL');
GRANT EXECUTE ON ops.usp_ApiAssignment_Cancel TO logistics_auth_runtime;
GRANT SELECT ON ops.ApiAssignmentPricing TO logistics_auth_runtime;
DENY INSERT,UPDATE,DELETE ON ops.ApiAssignmentPricing TO logistics_auth_runtime;
GO

