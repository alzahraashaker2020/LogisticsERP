IF DB_NAME()<>N'LogisticsERP_Test' THROW 61007,'Wrong work upgrade target.',1;
GO
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
SET XACT_ABORT ON;
GO
CREATE OR ALTER PROCEDURE ops.usp_ApiShipment_Create
 @CompanyID bigint,@ActorID bigint,@MerchantID bigint,@BranchID bigint,@GovernorateID int,@AreaID int,
 @CustomerName nvarchar(200),@CustomerMobile nvarchar(30),@CustomerAddress nvarchar(500),
 @OrderAmount decimal(18,2),@ItemCount int,@MerchantOrderNo nvarchar(100)=NULL,@Description nvarchar(500)=NULL
AS
BEGIN
 SET NOCOUNT ON; SET XACT_ABORT ON;
 BEGIN TRY
 BEGIN TRANSACTION;
 IF NOT EXISTS(SELECT 1 FROM core.Company WITH(UPDLOCK,HOLDLOCK) WHERE CompanyID=@CompanyID AND IsActive=1) THROW 59202,'Company is inactive or missing.',1;
 IF NOT EXISTS(SELECT 1 FROM sec.AppUser WHERE UserID=@ActorID AND CompanyID=@CompanyID AND IsActive=1) THROW 59200,'Actor not found.',1;
 IF NOT EXISTS(SELECT 1 FROM party.Merchant WHERE MerchantID=@MerchantID AND CompanyID=@CompanyID) OR NOT EXISTS(SELECT 1 FROM core.Branch WHERE BranchID=@BranchID AND CompanyID=@CompanyID) THROW 59200,'Merchant or branch not found.',1;
 IF NOT EXISTS(SELECT 1 FROM party.Merchant WHERE MerchantID=@MerchantID AND IsActive=1) OR NOT EXISTS(SELECT 1 FROM core.Branch WHERE BranchID=@BranchID AND IsActive=1) OR NOT EXISTS(SELECT 1 FROM party.MerchantBranch WHERE MerchantID=@MerchantID AND BranchID=@BranchID AND IsActive=1) THROW 59202,'Active merchant, branch and merchant-branch link are required.',1;
 IF NOT EXISTS(SELECT 1 FROM core.Area a JOIN core.Governorate g ON g.GovernorateID=a.GovernorateID WHERE a.AreaID=@AreaID AND g.GovernorateID=@GovernorateID) THROW 59201,'Area/governorate mismatch.',1;
 IF NOT EXISTS(SELECT 1 FROM core.Area a JOIN core.Governorate g ON g.GovernorateID=a.GovernorateID WHERE a.AreaID=@AreaID AND g.GovernorateID=@GovernorateID AND a.IsActive=1 AND g.IsActive=1) THROW 59202,'Geography is inactive.',1;
 IF @ItemCount<=0 OR @OrderAmount<0 OR LEN(LTRIM(RTRIM(@CustomerName)))=0 OR LEN(LTRIM(RTRIM(@CustomerMobile)))=0 OR LEN(LTRIM(RTRIM(@CustomerAddress)))=0 THROW 59201,'Invalid shipment fields.',1;
 IF NOT EXISTS(SELECT 1 FROM ref.ShipmentStatus WHERE StatusCode=N'CREATED' AND IsActive=1) OR NOT EXISTS(SELECT 1 FROM ref.ShipmentLocationType WHERE LocationTypeCode=N'MERCHANT' AND IsActive=1) THROW 59202,'Initial status/location is unavailable.',1;
 DECLARE @clock datetime2(7)=SYSUTCDATETIME();
 DECLARE @now datetime2(0)=DATEADD(NANOSECOND,-DATEPART(NANOSECOND,@clock),@clock),@price bigint,@fee decimal(18,2);
 IF (SELECT COUNT_BIG(*) FROM price.MerchantPrice WITH(HOLDLOCK) WHERE MerchantID=@MerchantID AND GovernorateID=@GovernorateID AND AreaID=@AreaID AND IsActive=1 AND EffectiveFrom<=@now AND (EffectiveTo IS NULL OR @now<EffectiveTo))<>1 THROW 59202,'Exactly one applicable merchant price is required.',1;
 SELECT @price=MerchantPriceID,@fee=ShippingFee FROM price.MerchantPrice WHERE MerchantID=@MerchantID AND GovernorateID=@GovernorateID AND AreaID=@AreaID AND IsActive=1 AND EffectiveFrom<=@now AND (EffectiveTo IS NULL OR @now<EffectiveTo);
 IF @MerchantOrderNo IS NOT NULL AND EXISTS(SELECT 1 FROM ops.Shipment WHERE MerchantID=@MerchantID AND MerchantOrderNo=@MerchantOrderNo) THROW 59202,'Merchant order already exists.',1;
 IF NOT EXISTS(SELECT 1 FROM core.NumberSequence WHERE CompanyID=@CompanyID AND DocumentTypeCode=N'API_SHIPMENT') INSERT core.NumberSequence(CompanyID,DocumentTypeCode,Prefix,NextNumber,NumberLength,ResetPolicyCode) VALUES(@CompanyID,N'API_SHIPMENT',N'S'+CONVERT(nvarchar(20),@CompanyID)+N'-',1,10,N'NONE');
 DECLARE @number bigint,@length tinyint,@prefix nvarchar(20),@reset nvarchar(20),@tracking nvarchar(50);
 SELECT @number=NextNumber,@length=NumberLength,@prefix=Prefix,@reset=ResetPolicyCode FROM core.NumberSequence WITH(UPDLOCK,HOLDLOCK) WHERE CompanyID=@CompanyID AND DocumentTypeCode=N'API_SHIPMENT';
 IF @reset<>N'NONE' OR @number<=0 OR LEN(CONVERT(nvarchar(20),@number))>@length OR @prefix IS NULL THROW 59202,'API shipment sequence configuration is invalid or exhausted.',1;
 SET @tracking=@prefix+RIGHT(REPLICATE(N'0',@length)+CONVERT(nvarchar(20),@number),@length);
 UPDATE core.NumberSequence SET NextNumber=NextNumber+1 WHERE CompanyID=@CompanyID AND DocumentTypeCode=N'API_SHIPMENT';
 DECLARE @ids TABLE(ID bigint); DECLARE @shipment bigint;
 INSERT ops.Shipment(CompanyID,MerchantID,BranchID,GovernorateID,AreaID,TrackingNo,BarcodeValue,MerchantOrderNo,CustomerName,CustomerMobile,CustomerAddress,OrderAmount,ItemCount,ShipmentDescription,CurrentStatusCode,CurrentLocationType,CreatedAt)
 OUTPUT inserted.ShipmentID INTO @ids VALUES(@CompanyID,@MerchantID,@BranchID,@GovernorateID,@AreaID,@tracking,@tracking,@MerchantOrderNo,@CustomerName,@CustomerMobile,@CustomerAddress,@OrderAmount,@ItemCount,@Description,N'CREATED',N'MERCHANT',@now);
 SELECT @shipment=ID FROM @ids;
 INSERT ops.ShipmentStatusHistory(ShipmentID,FromStatusCode,ToStatusCode,ChangedByUserID,BranchID,Notes,ChangedAt) VALUES(@shipment,NULL,N'CREATED',@ActorID,@BranchID,N'Created through API',@now);
 INSERT ops.CustodyHistory(ShipmentID,HolderType,FromAt,ConfirmedByUserID) VALUES(@shipment,N'MERCHANT',@now,@ActorID);
 INSERT fin.FinancialSnapshot(ShipmentID,MerchantPriceID,OriginalShippingFee,AppliedShippingFee,OrderAmount,CollectedAmount,CourierCost,AgentCost,PolicyVersion,CreatedAt) VALUES(@shipment,@price,@fee,@fee,@OrderAmount,0,0,0,N'API_CREATE_V1',@now);
 DECLARE @json nvarchar(max)=(SELECT @shipment AS ShipmentID,@tracking AS TrackingNo,@price AS MerchantPriceID,@fee AS ShippingFee FOR JSON PATH,WITHOUT_ARRAY_WRAPPER);
 INSERT admin.AuditLog(CompanyID,UserID,BranchID,EntityType,EntityID,ActionCode,NewValueJson) VALUES(@CompanyID,@ActorID,@BranchID,N'ops.Shipment',CONVERT(nvarchar(100),@shipment),N'CREATE',@json);
 COMMIT;
 SELECT @shipment AS ShipmentID,@price AS MerchantPriceID,@fee AS ShippingFee;
 END TRY
 BEGIN CATCH
 IF XACT_STATE()<>0 ROLLBACK;
 THROW;
 END CATCH
END;
GO
BEGIN TRANSACTION;
INSERT sec.Permission(PermissionCode,Description) SELECT code,description FROM(VALUES(N'OPS_SHIPMENTS_READ',N'Read company shipments and status history'),(N'OPS_SHIPMENTS_CREATE',N'Create company shipments with a price snapshot'))p(code,description) WHERE NOT EXISTS(SELECT 1 FROM sec.Permission WHERE PermissionCode=p.code);
IF DATABASE_PRINCIPAL_ID(N'logistics_auth_runtime') IS NOT NULL BEGIN
 GRANT SELECT ON OBJECT::ops.Shipment TO logistics_auth_runtime;
 GRANT SELECT ON OBJECT::ops.ShipmentStatusHistory TO logistics_auth_runtime;
 GRANT EXECUTE ON OBJECT::ops.usp_ApiShipment_Create TO logistics_auth_runtime;
 DENY INSERT,UPDATE,DELETE ON OBJECT::ops.Shipment TO logistics_auth_runtime;
 DENY INSERT,UPDATE,DELETE ON OBJECT::ops.ShipmentStatusHistory TO logistics_auth_runtime;
END;
COMMIT;





GO
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO
CREATE OR ALTER PROCEDURE ops.usp_ApiShipment_Receive
 @CompanyID bigint,@ActorID bigint,@ShipmentID bigint,@WarehouseID bigint,@ExpectedVersion binary(8),@Notes nvarchar(1000)=NULL
AS
BEGIN
 SET NOCOUNT ON; SET XACT_ABORT ON;
 BEGIN TRY
 BEGIN TRANSACTION;
 IF NOT EXISTS(SELECT 1 FROM core.Company WITH(UPDLOCK,HOLDLOCK) WHERE CompanyID=@CompanyID AND IsActive=1) THROW 59502,'Company is inactive or missing.',1;
 IF NOT EXISTS(SELECT 1 FROM sec.AppUser WHERE UserID=@ActorID AND CompanyID=@CompanyID AND IsActive=1) THROW 59500,'Actor not found.',1;
 DECLARE @branch bigint,@status nvarchar(40),@location nvarchar(30),@version binary(8),@created datetime2(0),@received datetime2(0),@oldWarehouse bigint;
 SELECT @branch=BranchID,@status=CurrentStatusCode,@location=CurrentLocationType,@version=RowVersion,@created=CreatedAt,@received=ReceivedAt,@oldWarehouse=ReceivingWarehouseID FROM ops.Shipment WITH(UPDLOCK,HOLDLOCK) WHERE ShipmentID=@ShipmentID AND CompanyID=@CompanyID;
 IF @branch IS NULL THROW 59500,'Shipment not found.',1;
 IF @version<>@ExpectedVersion OR @ExpectedVersion IS NULL THROW 59503,'Shipment changed; reload.',1;
 IF @status<>N'CREATED' OR @location<>N'MERCHANT' OR @received IS NOT NULL OR @oldWarehouse IS NOT NULL THROW 59502,'Only an unreceived CREATED shipment at the merchant can be received.',1;
 DECLARE @warehouseBranch bigint,@active bit;
 SELECT @warehouseBranch=b.BranchID,@active=CASE WHEN w.IsActive=1 AND b.IsActive=1 THEN 1 ELSE 0 END FROM core.Warehouse w JOIN core.Branch b ON b.BranchID=w.BranchID WHERE w.WarehouseID=@WarehouseID AND b.CompanyID=@CompanyID;
 IF @warehouseBranch IS NULL THROW 59500,'Warehouse not found.',1;
 IF @warehouseBranch<>@branch OR @active<>1 THROW 59502,'Warehouse must be active and belong to the shipment branch.',1;
 IF NOT EXISTS(SELECT 1 FROM ref.ShipmentStatus WHERE StatusCode=N'RECEIVED_FROM_MERCHANT' AND IsActive=1) OR NOT EXISTS(SELECT 1 FROM ref.ShipmentLocationType WHERE LocationTypeCode=N'WAREHOUSE' AND IsActive=1) THROW 59502,'Receiving status/location is unavailable.',1;
 DECLARE @clock datetime2(7)=SYSUTCDATETIME(),@now datetime2(0);
 SET @now=DATEADD(NANOSECOND,-DATEPART(NANOSECOND,@clock),@clock);
 IF @created>@now THROW 59502,'Shipment creation time is in the future.',1;
 DECLARE @custody bigint,@holder nvarchar(20),@from datetime2(0);
 SELECT @custody=CustodyHistoryID,@holder=HolderType,@from=FromAt FROM ops.CustodyHistory WITH(UPDLOCK,HOLDLOCK) WHERE ShipmentID=@ShipmentID AND ToAt IS NULL;
 IF @custody IS NULL BEGIN
  IF EXISTS(SELECT 1 FROM ops.CustodyHistory WHERE ShipmentID=@ShipmentID) THROW 59502,'Custody history has no current holder; reconcile it first.',1;
  INSERT ops.CustodyHistory(ShipmentID,HolderType,FromAt,ToAt,ConfirmedByUserID) VALUES(@ShipmentID,N'MERCHANT',@created,@now,@ActorID);
 END ELSE BEGIN
  IF @holder<>N'MERCHANT' OR @from>@now THROW 59502,'Current custody is inconsistent with merchant receipt.',1;
  UPDATE ops.CustodyHistory SET ToAt=@now WHERE CustodyHistoryID=@custody;
 END;
 INSERT ops.CustodyHistory(ShipmentID,HolderType,WarehouseID,FromAt,ConfirmedByUserID) VALUES(@ShipmentID,N'WAREHOUSE',@WarehouseID,@now,@ActorID);
 UPDATE ops.Shipment SET ReceivingWarehouseID=@WarehouseID,ReceivedAt=@now,CurrentStatusCode=N'RECEIVED_FROM_MERCHANT',CurrentLocationType=N'WAREHOUSE',IsLockedForMerchantEdit=1 WHERE ShipmentID=@ShipmentID AND CompanyID=@CompanyID AND RowVersion=@ExpectedVersion;
 IF @@ROWCOUNT<>1 THROW 59503,'Shipment changed; reload.',1;
 INSERT ops.ShipmentStatusHistory(ShipmentID,FromStatusCode,ToStatusCode,ChangedByUserID,BranchID,Notes,ChangedAt) VALUES(@ShipmentID,N'CREATED',N'RECEIVED_FROM_MERCHANT',@ActorID,@branch,@Notes,@now);
 DECLARE @old nvarchar(max)=(SELECT @status AS StatusCode,@location AS LocationType FOR JSON PATH,WITHOUT_ARRAY_WRAPPER),@new nvarchar(max)=(SELECT @WarehouseID AS WarehouseID,@now AS ReceivedAt,N'RECEIVED_FROM_MERCHANT' AS StatusCode,N'WAREHOUSE' AS LocationType,@Notes AS Notes FOR JSON PATH,WITHOUT_ARRAY_WRAPPER);
 INSERT admin.AuditLog(CompanyID,UserID,BranchID,EntityType,EntityID,ActionCode,OldValueJson,NewValueJson) VALUES(@CompanyID,@ActorID,@branch,N'ops.Shipment',CONVERT(nvarchar(100),@ShipmentID),N'RECEIVE',@old,@new);
 COMMIT;
 END TRY
 BEGIN CATCH
 IF XACT_STATE()<>0 ROLLBACK;
 THROW;
 END CATCH
END;
GO
BEGIN TRANSACTION;
IF NOT EXISTS(SELECT 1 FROM sec.Permission WHERE PermissionCode=N'OPS_SHIPMENTS_RECEIVE') INSERT sec.Permission(PermissionCode,Description) VALUES(N'OPS_SHIPMENTS_RECEIVE',N'Receive merchant shipment into its branch warehouse');
IF DATABASE_PRINCIPAL_ID(N'logistics_auth_runtime') IS NOT NULL BEGIN
 GRANT SELECT ON OBJECT::ops.CustodyHistory TO logistics_auth_runtime;
 GRANT EXECUTE ON OBJECT::ops.usp_ApiShipment_Receive TO logistics_auth_runtime;
 DENY INSERT,UPDATE,DELETE ON OBJECT::ops.CustodyHistory TO logistics_auth_runtime;
END;
COMMIT;

