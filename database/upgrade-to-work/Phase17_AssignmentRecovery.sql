IF DB_NAME()<>N'LogisticsERP_Test' THROW 61007,'Wrong work upgrade target.',1;
GO
SET QUOTED_IDENTIFIER ON;SET ANSI_NULLS ON;SET XACT_ABORT ON;
IF DB_NAME()<>N'LogisticsERP_Test' THROW 60501,'Deploy only to integration database.',1;
IF OBJECT_ID(N'ops.ApiAssignmentPricing') IS NULL CREATE TABLE ops.ApiAssignmentPricing(AssignmentID bigint NOT NULL PRIMARY KEY REFERENCES ops.Assignment(AssignmentID),PriceType nvarchar(20) NOT NULL CHECK(PriceType IN(N'COURIER',N'AGENT')),PriceID bigint NOT NULL,Fee decimal(18,2) NOT NULL CHECK(Fee>=0),CancelReason nvarchar(1000) NULL,CancelledBy bigint NULL REFERENCES sec.AppUser(UserID),CancelledAt datetime2(0) NULL);
INSERT ops.ApiAssignmentPricing(AssignmentID,PriceType,PriceID,Fee) SELECT a.AssignmentID,a.AssigneeType,CASE a.AssigneeType WHEN N'COURIER' THEN f.CourierPriceID ELSE f.AgentPriceID END,CASE a.AssigneeType WHEN N'COURIER' THEN f.CourierCost ELSE f.AgentCost END FROM ops.Assignment a JOIN fin.FinancialSnapshot f ON f.ShipmentID=a.ShipmentID WHERE a.StatusCode IN(N'PENDING',N'CONFIRMED') AND CASE a.AssigneeType WHEN N'COURIER' THEN f.CourierPriceID ELSE f.AgentPriceID END IS NOT NULL AND NOT EXISTS(SELECT 1 FROM ops.ApiAssignmentPricing p WHERE p.AssignmentID=a.AssignmentID);
GO
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO
CREATE OR ALTER PROCEDURE ops.usp_ApiAssignment_Create
 @CompanyID bigint,@ActorID bigint,@ShipmentID bigint,@ExpectedVersion binary(8),@AssigneeType nvarchar(20),@AssigneeID bigint
AS
BEGIN
 SET NOCOUNT ON;SET XACT_ABORT ON;
 BEGIN TRY
 IF @AssigneeType NOT IN(N'COURIER',N'AGENT') OR @AssigneeID<=0 THROW 59701,'Invalid assignee.',1;
 BEGIN TRANSACTION;
 IF NOT EXISTS(SELECT 1 FROM core.Company WITH(UPDLOCK,HOLDLOCK) WHERE CompanyID=@CompanyID AND IsActive=1) THROW 59702,'Company is inactive.',1;
 IF NOT EXISTS(SELECT 1 FROM sec.AppUser WHERE UserID=@ActorID AND CompanyID=@CompanyID AND IsActive=1) THROW 59700,'Actor not found.',1;
 DECLARE @branch bigint,@gov int,@area int,@warehouse bigint,@version binary(8),@status nvarchar(40),@location nvarchar(30);
 SELECT @branch=BranchID,@gov=GovernorateID,@area=AreaID,@warehouse=ReceivingWarehouseID,@version=RowVersion,@status=CurrentStatusCode,@location=CurrentLocationType FROM ops.Shipment WITH(UPDLOCK,HOLDLOCK) WHERE ShipmentID=@ShipmentID AND CompanyID=@CompanyID;
 IF @branch IS NULL THROW 59700,'Shipment not found.',1;
 IF @ExpectedVersion IS NULL OR @version<>@ExpectedVersion THROW 59703,'Shipment changed; reload.',1;
 IF @status<>N'SORTED' OR @location<>N'WAREHOUSE' OR @warehouse IS NULL OR EXISTS(SELECT 1 FROM ops.Assignment WHERE ShipmentID=@ShipmentID AND (StatusCode<>N'CANCELLED' OR ReceiptConfirmedAt IS NOT NULL OR NOT EXISTS(SELECT 1 FROM ops.ApiAssignmentPricing p WHERE p.AssignmentID=ops.Assignment.AssignmentID AND p.CancelledAt IS NOT NULL))) THROW 59702,'Only a sorted warehouse shipment with no live assignment and verified cancellation history is eligible.',1;
 IF NOT EXISTS(SELECT 1 FROM core.Warehouse w JOIN core.Branch b ON b.BranchID=w.BranchID WHERE w.WarehouseID=@warehouse AND w.IsActive=1 AND b.IsActive=1 AND b.CompanyID=@CompanyID AND b.BranchID=@branch) THROW 59702,'Warehouse or branch is inactive.',1;
 IF NOT EXISTS(SELECT 1 FROM ops.CustodyHistory WITH(UPDLOCK,HOLDLOCK) WHERE ShipmentID=@ShipmentID AND HolderType=N'WAREHOUSE' AND WarehouseID=@warehouse AND ToAt IS NULL) THROW 59702,'Current warehouse custody is inconsistent.',1;
 IF @AssigneeType=N'COURIER' BEGIN
  IF NOT EXISTS(SELECT 1 FROM party.Courier WHERE CourierID=@AssigneeID AND CompanyID=@CompanyID) THROW 59700,'Courier not found.',1;
  IF NOT EXISTS(SELECT 1 FROM party.Courier WHERE CourierID=@AssigneeID AND IsActive=1 AND BranchID=@branch) OR NOT EXISTS(SELECT 1 FROM party.CourierCoverage WHERE CourierID=@AssigneeID AND GovernorateID=@gov AND (AreaID=@area OR AreaID IS NULL) AND IsActive=1) THROW 59702,'Active courier branch/coverage is required.',1;
 END ELSE BEGIN
  IF NOT EXISTS(SELECT 1 FROM party.Agent WHERE AgentID=@AssigneeID AND CompanyID=@CompanyID) THROW 59700,'Agent not found.',1;
  IF NOT EXISTS(SELECT 1 FROM party.Agent WHERE AgentID=@AssigneeID AND IsActive=1) OR NOT EXISTS(SELECT 1 FROM party.AgentBranch WHERE AgentID=@AssigneeID AND BranchID=@branch AND IsActive=1) OR NOT EXISTS(SELECT 1 FROM party.AgentCoverage WHERE AgentID=@AssigneeID AND GovernorateID=@gov AND (AreaID=@area OR AreaID IS NULL) AND IsActive=1) THROW 59702,'Active agent branch/coverage is required.',1;
 END;
 DECLARE @clock datetime2(7)=SYSUTCDATETIME(),@now datetime2(0),@price bigint,@fee decimal(18,2),@count bigint;
 SET @now=DATEADD(NANOSECOND,-DATEPART(NANOSECOND,@clock),@clock);
 IF @AssigneeType=N'COURIER' BEGIN
  SELECT @count=COUNT_BIG(*) FROM price.CourierPrice WITH(HOLDLOCK) WHERE CompanyID=@CompanyID AND GovernorateID=@gov AND AreaID=@area AND IsActive=1 AND EffectiveFrom<=@now AND (EffectiveTo IS NULL OR @now<EffectiveTo);
  SELECT @price=CourierPriceID,@fee=CourierFee FROM price.CourierPrice WHERE CompanyID=@CompanyID AND GovernorateID=@gov AND AreaID=@area AND IsActive=1 AND EffectiveFrom<=@now AND (EffectiveTo IS NULL OR @now<EffectiveTo);
 END ELSE BEGIN
  SELECT @count=COUNT_BIG(*) FROM price.AgentPrice WITH(HOLDLOCK) WHERE AgentID=@AssigneeID AND GovernorateID=@gov AND AreaID=@area AND IsActive=1 AND EffectiveFrom<=@now AND (EffectiveTo IS NULL OR @now<EffectiveTo);
  SELECT @price=AgentPriceID,@fee=AgentFee FROM price.AgentPrice WHERE AgentID=@AssigneeID AND GovernorateID=@gov AND AreaID=@area AND IsActive=1 AND EffectiveFrom<=@now AND (EffectiveTo IS NULL OR @now<EffectiveTo);
 END;
 IF @count<>1 OR @price IS NULL THROW 59702,'Exactly one applicable assignment price is required.',1;
 IF NOT EXISTS(SELECT 1 FROM fin.FinancialSnapshot WITH(UPDLOCK,HOLDLOCK) WHERE ShipmentID=@ShipmentID AND CourierPriceID IS NULL AND AgentPriceID IS NULL AND ApprovedAt IS NULL AND CollectedAmount=0) THROW 59702,'Financial snapshot is missing or no longer eligible for first assignment.',1;
 DECLARE @target nvarchar(40)=N'ASSIGNED_TO_'+@AssigneeType,@assignment bigint;
 IF NOT EXISTS(SELECT 1 FROM ref.AssignmentStatus WHERE StatusCode=N'PENDING' AND IsActive=1) THROW 59702,'Pending assignment status is unavailable.',1;
 IF NOT EXISTS(SELECT 1 FROM ref.ShipmentStatus WHERE StatusCode=@target AND IsActive=1) THROW 59702,'Assignment status is unavailable.',1;
 DECLARE @ids TABLE(ID bigint);
 INSERT ops.Assignment(ShipmentID,AssigneeType,CourierID,AgentID,AssignedByUserID,AssignedAt,StatusCode) OUTPUT inserted.AssignmentID INTO @ids VALUES(@ShipmentID,@AssigneeType,CASE WHEN @AssigneeType=N'COURIER' THEN @AssigneeID END,CASE WHEN @AssigneeType=N'AGENT' THEN @AssigneeID END,@ActorID,@now,N'PENDING');
 SELECT @assignment=ID FROM @ids;
 INSERT ops.ApiAssignmentPricing(AssignmentID,PriceType,PriceID,Fee) VALUES(@assignment,@AssigneeType,@price,@fee);
 IF @AssigneeType=N'COURIER' UPDATE fin.FinancialSnapshot SET CourierPriceID=@price,CourierCost=@fee WHERE ShipmentID=@ShipmentID;
 ELSE UPDATE fin.FinancialSnapshot SET AgentPriceID=@price,AgentCost=@fee WHERE ShipmentID=@ShipmentID;
 UPDATE ops.Shipment SET CurrentStatusCode=@target WHERE ShipmentID=@ShipmentID AND RowVersion=@ExpectedVersion;
 IF @@ROWCOUNT<>1 THROW 59703,'Shipment changed; reload.',1;
 INSERT ops.ShipmentStatusHistory(ShipmentID,FromStatusCode,ToStatusCode,ChangedByUserID,BranchID,Notes,ChangedAt) VALUES(@ShipmentID,N'SORTED',@target,@ActorID,@branch,N'Assignment created; warehouse custody retained',@now);
 DECLARE @json nvarchar(max)=(SELECT @assignment AS AssignmentID,@AssigneeType AS AssigneeType,@AssigneeID AS AssigneeID,@price AS PriceID,@fee AS Fee,@target AS StatusCode FOR JSON PATH,WITHOUT_ARRAY_WRAPPER);
 INSERT admin.AuditLog(CompanyID,UserID,BranchID,EntityType,EntityID,ActionCode,OldValueJson,NewValueJson) VALUES(@CompanyID,@ActorID,@branch,N'ops.Assignment',CONVERT(nvarchar(100),@assignment),N'CREATE',N'{"ShipmentStatus":"SORTED"}',@json);
 COMMIT;
 SELECT @assignment AS AssignmentID,RowVersion,@price AS PriceID,@fee AS Fee FROM ops.Shipment WHERE ShipmentID=@ShipmentID;
 END TRY
 BEGIN CATCH
 IF XACT_STATE()<>0 ROLLBACK;
 THROW;
 END CATCH
END;
GO
CREATE OR ALTER PROCEDURE ops.usp_ApiAssignment_Confirm
 @CompanyID bigint,@ActorID bigint,@ShipmentID bigint,@ExpectedVersion binary(8),@AssignmentID bigint
AS
BEGIN
 SET NOCOUNT ON;SET XACT_ABORT ON;
 BEGIN TRY
 BEGIN TRANSACTION;
 IF NOT EXISTS(SELECT 1 FROM core.Company WITH(UPDLOCK,HOLDLOCK) WHERE CompanyID=@CompanyID AND IsActive=1) THROW 59702,'Company is inactive.',1;
 IF NOT EXISTS(SELECT 1 FROM sec.AppUser WHERE UserID=@ActorID AND CompanyID=@CompanyID AND IsActive=1) THROW 59700,'Actor not found.',1;
 DECLARE @branch bigint,@gov int,@area int,@warehouse bigint,@version binary(8),@status nvarchar(40),@location nvarchar(30);
 SELECT @branch=BranchID,@gov=GovernorateID,@area=AreaID,@warehouse=ReceivingWarehouseID,@version=RowVersion,@status=CurrentStatusCode,@location=CurrentLocationType FROM ops.Shipment WITH(UPDLOCK,HOLDLOCK) WHERE ShipmentID=@ShipmentID AND CompanyID=@CompanyID;
 IF @branch IS NULL THROW 59700,'Shipment not found.',1;
 IF @ExpectedVersion IS NULL OR @version<>@ExpectedVersion THROW 59703,'Shipment changed; reload.',1;
 DECLARE @type nvarchar(20),@courier bigint,@agent bigint,@assigned datetime2(0),@assignmentStatus nvarchar(30),@confirmed datetime2(0);
 SELECT @type=AssigneeType,@courier=CourierID,@agent=AgentID,@assigned=AssignedAt,@assignmentStatus=StatusCode,@confirmed=ReceiptConfirmedAt FROM ops.Assignment WITH(UPDLOCK,HOLDLOCK) WHERE AssignmentID=@AssignmentID AND ShipmentID=@ShipmentID;
 IF @type IS NULL THROW 59700,'Assignment not found.',1;
 IF @assignmentStatus<>N'PENDING' OR @confirmed IS NOT NULL OR @status<>N'ASSIGNED_TO_'+@type OR @location<>N'WAREHOUSE' THROW 59702,'Only a pending warehouse assignment can be confirmed.',1;
 IF NOT EXISTS(SELECT 1 FROM core.Warehouse w JOIN core.Branch b ON b.BranchID=w.BranchID WHERE w.WarehouseID=@warehouse AND w.IsActive=1 AND b.IsActive=1 AND b.CompanyID=@CompanyID) THROW 59702,'Warehouse or branch is inactive.',1;
 IF @type=N'COURIER' AND (NOT EXISTS(SELECT 1 FROM party.Courier WHERE CourierID=@courier AND CompanyID=@CompanyID AND BranchID=@branch AND IsActive=1) OR NOT EXISTS(SELECT 1 FROM party.CourierCoverage WHERE CourierID=@courier AND GovernorateID=@gov AND (AreaID=@area OR AreaID IS NULL) AND IsActive=1)) THROW 59702,'Courier branch/coverage is no longer eligible.',1;
 IF @type=N'AGENT' AND (NOT EXISTS(SELECT 1 FROM party.Agent WHERE AgentID=@agent AND CompanyID=@CompanyID AND IsActive=1) OR NOT EXISTS(SELECT 1 FROM party.AgentBranch WHERE AgentID=@agent AND BranchID=@branch AND IsActive=1) OR NOT EXISTS(SELECT 1 FROM party.AgentCoverage WHERE AgentID=@agent AND GovernorateID=@gov AND (AreaID=@area OR AreaID IS NULL) AND IsActive=1)) THROW 59702,'Agent branch/coverage is no longer eligible.',1;
 DECLARE @custody bigint,@from datetime2(0),@clock datetime2(7)=SYSUTCDATETIME(),@now datetime2(0),@target nvarchar(40)=N'RECEIVED_BY_'+@type;
 SET @now=DATEADD(NANOSECOND,-DATEPART(NANOSECOND,@clock),@clock);
 SELECT @custody=CustodyHistoryID,@from=FromAt FROM ops.CustodyHistory WITH(UPDLOCK,HOLDLOCK) WHERE ShipmentID=@ShipmentID AND HolderType=N'WAREHOUSE' AND WarehouseID=@warehouse AND ToAt IS NULL;
 IF @custody IS NULL OR @from>@now OR @assigned>@now THROW 59702,'Current custody/time is inconsistent.',1;
 IF NOT EXISTS(SELECT 1 FROM ref.AssignmentStatus WHERE StatusCode=N'CONFIRMED' AND IsActive=1) THROW 59702,'Confirmed assignment status is unavailable.',1;
 IF NOT EXISTS(SELECT 1 FROM ref.ShipmentStatus WHERE StatusCode=@target AND IsActive=1) OR NOT EXISTS(SELECT 1 FROM ref.ShipmentLocationType WHERE LocationTypeCode=@type AND IsActive=1) THROW 59702,'Receipt status/location is unavailable.',1;
 UPDATE ops.CustodyHistory SET ToAt=@now WHERE CustodyHistoryID=@custody;
 INSERT ops.CustodyHistory(ShipmentID,AssignmentID,HolderType,CourierID,AgentID,FromAt,ConfirmedByUserID) VALUES(@ShipmentID,@AssignmentID,@type,@courier,@agent,@now,@ActorID);
 UPDATE ops.Assignment SET StatusCode=N'CONFIRMED',ReceiptConfirmedAt=@now WHERE AssignmentID=@AssignmentID;
 UPDATE ops.Shipment SET CurrentStatusCode=@target,CurrentLocationType=@type WHERE ShipmentID=@ShipmentID AND RowVersion=@ExpectedVersion;
 IF @@ROWCOUNT<>1 THROW 59703,'Shipment changed; reload.',1;
 INSERT ops.ShipmentStatusHistory(ShipmentID,FromStatusCode,ToStatusCode,ChangedByUserID,BranchID,Notes,ChangedAt) VALUES(@ShipmentID,@status,@target,@ActorID,@branch,N'Assignment custody handover confirmed',@now);
 DECLARE @json nvarchar(max)=(SELECT @AssignmentID AS AssignmentID,@type AS HolderType,@courier AS CourierID,@agent AS AgentID,@now AS ConfirmedAt FOR JSON PATH,WITHOUT_ARRAY_WRAPPER);
 INSERT admin.AuditLog(CompanyID,UserID,BranchID,EntityType,EntityID,ActionCode,OldValueJson,NewValueJson) VALUES(@CompanyID,@ActorID,@branch,N'ops.Assignment',CONVERT(nvarchar(100),@AssignmentID),N'CONFIRM',N'{"HolderType":"WAREHOUSE"}',@json);
 COMMIT;
 SELECT @AssignmentID AS AssignmentID,RowVersion,CAST(NULL AS bigint) AS PriceID,CAST(NULL AS decimal(18,2)) AS Fee FROM ops.Shipment WHERE ShipmentID=@ShipmentID;
 END TRY
 BEGIN CATCH
 IF XACT_STATE()<>0 ROLLBACK;
 THROW;
 END CATCH
END;
GO
BEGIN TRANSACTION;
INSERT sec.Permission(PermissionCode,Description) SELECT code,code FROM(VALUES(N'OPS_ASSIGNMENTS_READ'),(N'OPS_ASSIGNMENTS_CREATE'),(N'OPS_ASSIGNMENTS_CONFIRM'))p(code) WHERE NOT EXISTS(SELECT 1 FROM sec.Permission WHERE PermissionCode=p.code);
IF DATABASE_PRINCIPAL_ID(N'logistics_auth_runtime') IS NOT NULL BEGIN
 GRANT SELECT ON OBJECT::ops.Assignment TO logistics_auth_runtime;
 GRANT EXECUTE ON OBJECT::ops.usp_ApiAssignment_Create TO logistics_auth_runtime;
 GRANT EXECUTE ON OBJECT::ops.usp_ApiAssignment_Confirm TO logistics_auth_runtime;
 DENY INSERT,UPDATE,DELETE ON OBJECT::ops.Assignment TO logistics_auth_runtime;
END;
COMMIT;



