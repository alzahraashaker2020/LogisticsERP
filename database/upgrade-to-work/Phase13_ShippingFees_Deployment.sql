IF DB_NAME()<>N'LogisticsERP_Test' THROW 61007,'Wrong work upgrade target.',1;
GO
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO
IF OBJECT_ID(N'fin.ApiShippingCharge',N'U') IS NULL CREATE TABLE fin.ApiShippingCharge(ShipmentID bigint NOT NULL CONSTRAINT PK_ApiShippingCharge PRIMARY KEY,CompanyID bigint NOT NULL,AssignmentID bigint NOT NULL,HolderType nvarchar(20) NOT NULL,CourierID bigint NULL,AgentID bigint NULL,FeeDue decimal(18,2) NOT NULL,HolderShare decimal(18,2) NOT NULL,CompanyShare AS(FeeDue-HolderShare),CustomerCollected decimal(18,2) NOT NULL DEFAULT 0,MerchantCharged decimal(18,2) NOT NULL DEFAULT 0,FinalizedAt datetime2(0) NULL,CONSTRAINT FK_ApiShippingCharge_Shipment FOREIGN KEY(ShipmentID) REFERENCES ops.Shipment(ShipmentID),CONSTRAINT CK_ApiShippingCharge_Amounts CHECK(FeeDue>=0 AND HolderShare>=0 AND CustomerCollected>=0 AND MerchantCharged>=0 AND CustomerCollected+MerchantCharged<=FeeDue));
IF OBJECT_ID(N'ops.ShippingFeeCollection',N'U') IS NULL CREATE TABLE ops.ShippingFeeCollection(ShippingFeeCollectionID bigint IDENTITY NOT NULL CONSTRAINT PK_ShippingFeeCollection PRIMARY KEY,CompanyID bigint NOT NULL,ShipmentID bigint NOT NULL,AssignmentID bigint NOT NULL,HolderType nvarchar(20) NOT NULL,CourierID bigint NULL,AgentID bigint NULL,Amount decimal(18,2) NOT NULL,RequestID uniqueidentifier NOT NULL,ReferenceNo nvarchar(100) NULL,CreatedByUserID bigint NOT NULL,CollectionAt datetime2(0) NOT NULL DEFAULT SYSUTCDATETIME(),CONSTRAINT UQ_ShippingFeeCollection_Request UNIQUE(CompanyID,RequestID),CONSTRAINT FK_ShippingFeeCollection_Shipment FOREIGN KEY(ShipmentID) REFERENCES ops.Shipment(ShipmentID),CONSTRAINT FK_ShippingFeeCollection_Actor FOREIGN KEY(CreatedByUserID) REFERENCES sec.AppUser(UserID),CONSTRAINT CK_ShippingFeeCollection_Amount CHECK(Amount>0));
IF OBJECT_ID(N'ops.CashHandoverShippingFeeLine',N'U') IS NULL CREATE TABLE ops.CashHandoverShippingFeeLine(CashHandoverShippingFeeLineID bigint IDENTITY NOT NULL CONSTRAINT PK_CashHandoverShippingFeeLine PRIMARY KEY,CashHandoverID bigint NOT NULL,ShippingFeeCollectionID bigint NOT NULL,AllocatedAmount decimal(18,2) NOT NULL,CONSTRAINT FK_CashHandoverShippingFeeLine_Handover FOREIGN KEY(CashHandoverID) REFERENCES ops.CashHandover(CashHandoverID),CONSTRAINT FK_CashHandoverShippingFeeLine_Collection FOREIGN KEY(ShippingFeeCollectionID) REFERENCES ops.ShippingFeeCollection(ShippingFeeCollectionID),CONSTRAINT UQ_CashHandoverShippingFeeLine UNIQUE(CashHandoverID,ShippingFeeCollectionID),CONSTRAINT CK_CashHandoverShippingFeeLine_Amount CHECK(AllocatedAmount>0));
GO
CREATE OR ALTER PROCEDURE fin.usp_ApiShippingCharge_Ensure
 @CompanyID bigint,@ActorID bigint,@ShipmentID bigint,@FinalizeMerchant bit=0
AS
BEGIN
 SET NOCOUNT ON;SET XACT_ABORT ON;
 IF @@TRANCOUNT=0 THROW 60102,'Shipping orchestration requires an owning transaction.',1;
 DECLARE @merchant bigint,@snapshot bigint,@fee decimal(18,2),@cost decimal(18,2),@assignment bigint,@type nvarchar(20),@courier bigint,@agent bigint,@branch bigint,@status nvarchar(40);
 SELECT @merchant=MerchantID,@branch=BranchID,@status=CurrentStatusCode FROM ops.Shipment WITH(UPDLOCK,HOLDLOCK) WHERE ShipmentID=@ShipmentID AND CompanyID=@CompanyID;
 IF @merchant IS NULL THROW 60100,'Shipment not found.',1;
 IF NOT EXISTS(SELECT 1 FROM sec.AppUser WHERE UserID=@ActorID AND CompanyID=@CompanyID AND IsActive=1) THROW 60100,'Actor not found.',1;
 IF @status NOT IN(N'DELIVERED',N'CUSTOMER_REFUSED',N'RETURN_REQUESTED',N'RETURN_APPROVED',N'RETURN_IN_PROGRESS',N'RETURNED_TO_WAREHOUSE',N'RETURNED_TO_MERCHANT') THROW 60102,'Shipping charge requires delivery or a refused return.',1;
 SELECT @assignment=AssignmentID,@type=AssigneeType,@courier=CourierID,@agent=AgentID FROM ops.Assignment WHERE ShipmentID=@ShipmentID AND StatusCode=N'CONFIRMED' AND ReceiptConfirmedAt IS NOT NULL;
 IF @assignment IS NULL THROW 60102,'Confirmed assignment is required.',1;
 SELECT @snapshot=FinancialSnapshotID,@fee=AppliedShippingFee,@cost=CASE @type WHEN N'COURIER' THEN CourierCost ELSE AgentCost END FROM fin.FinancialSnapshot WITH(UPDLOCK,HOLDLOCK) WHERE ShipmentID=@ShipmentID;
 IF @snapshot IS NULL THROW 60102,'Shipping financial snapshot is missing.',1;
 IF NOT EXISTS(SELECT 1 FROM fin.ApiShippingCharge WHERE ShipmentID=@ShipmentID) BEGIN
  INSERT fin.ApiShippingCharge(ShipmentID,CompanyID,AssignmentID,HolderType,CourierID,AgentID,FeeDue,HolderShare) VALUES(@ShipmentID,@CompanyID,@assignment,@type,@courier,@agent,@fee,@cost);
  IF @cost>0 BEGIN
   DECLARE @account bigint,@accountType nvarchar(40)=@type+N'_PAYABLE';
   SELECT @account=FinancialAccountID FROM fin.FinancialAccount WITH(UPDLOCK,HOLDLOCK) WHERE CompanyID=@CompanyID AND PartyType=@type AND AccountTypeCode=@accountType AND ((@type=N'COURIER' AND CourierID=@courier) OR (@type=N'AGENT' AND AgentID=@agent));
   IF @account IS NULL BEGIN
    DECLARE @ids TABLE(ID bigint);
    INSERT fin.FinancialAccount(CompanyID,PartyType,CourierID,AgentID,AccountCode,StatusCode,AccountTypeCode) OUTPUT inserted.FinancialAccountID INTO @ids VALUES(@CompanyID,@type,@courier,@agent,N'API_'+@type+N'_'+CONVERT(nvarchar(20),COALESCE(@courier,@agent)),N'OPEN',@accountType);
    SELECT @account=ID FROM @ids;
   END;
   IF NOT EXISTS(SELECT 1 FROM fin.FinancialAccount WHERE FinancialAccountID=@account AND IsActive=1 AND StatusCode=N'OPEN') THROW 60102,'Holder payable account is inactive.',1;
   INSERT fin.LedgerEntry(FinancialAccountID,ShipmentID,FinancialSnapshotID,EntryTypeCode,DebitAmount,CreditAmount,ReferenceType,ReferenceID,PostedByUserID,SourceEventCode,SourceEventID) VALUES(@account,@ShipmentID,@snapshot,@accountType,0,@cost,N'SHIPMENT',@ShipmentID,@ActorID,N'SHIPPING_SERVICE_EARNED',@ShipmentID);
  END;
 END;
 IF @FinalizeMerchant=1 BEGIN
  IF @status<>N'RETURNED_TO_MERCHANT' THROW 60102,'Merchant fee fallback requires completed customer-refused return.',1;
  IF EXISTS(SELECT 1 FROM fin.ApiShippingCharge WHERE ShipmentID=@ShipmentID AND FinalizedAt IS NULL) BEGIN
   DECLARE @remaining decimal(18,2),@merchantAccount bigint;
   SELECT @remaining=FeeDue-CustomerCollected FROM fin.ApiShippingCharge WITH(UPDLOCK,HOLDLOCK) WHERE ShipmentID=@ShipmentID;
   IF @remaining>0 BEGIN
    SELECT @merchantAccount=FinancialAccountID FROM fin.FinancialAccount WITH(UPDLOCK,HOLDLOCK) WHERE CompanyID=@CompanyID AND PartyType=N'MERCHANT' AND MerchantID=@merchant AND AccountTypeCode=N'MERCHANT_PAYABLE';
    IF @merchantAccount IS NULL BEGIN
     DECLARE @merchantIDs TABLE(ID bigint);
     INSERT fin.FinancialAccount(CompanyID,PartyType,MerchantID,AccountCode,StatusCode,AccountTypeCode) OUTPUT inserted.FinancialAccountID INTO @merchantIDs VALUES(@CompanyID,N'MERCHANT',@merchant,N'API_MP_'+CONVERT(nvarchar(20),@merchant),N'OPEN',N'MERCHANT_PAYABLE');
     SELECT @merchantAccount=ID FROM @merchantIDs;
    END;
    IF NOT EXISTS(SELECT 1 FROM fin.FinancialAccount WHERE FinancialAccountID=@merchantAccount AND IsActive=1 AND StatusCode=N'OPEN') THROW 60102,'Merchant payable account is inactive.',1;
    INSERT fin.LedgerEntry(FinancialAccountID,ShipmentID,FinancialSnapshotID,EntryTypeCode,DebitAmount,CreditAmount,ReferenceType,ReferenceID,PostedByUserID,SourceEventCode,SourceEventID) VALUES(@merchantAccount,@ShipmentID,@snapshot,N'SHIPPING_FEE',@remaining,0,N'SHIPMENT',@ShipmentID,@ActorID,N'REFUSED_RETURN_SHIPPING_FEE',@ShipmentID);
    IF EXISTS(SELECT 1 FROM fin.ShippingFeeRecovery WHERE ShipmentID=@ShipmentID) THROW 60102,'Existing shipping fee recovery requires reconciliation.',1;
    INSERT fin.ShippingFeeRecovery(ShipmentID,FinancialSnapshotID,FeeDue,FeeReserved,FeeRecovered) VALUES(@ShipmentID,@snapshot,@remaining,0,0);
   END;
   UPDATE fin.ApiShippingCharge SET MerchantCharged=@remaining,FinalizedAt=SYSUTCDATETIME() WHERE ShipmentID=@ShipmentID;
  END;
 END;
END;
GO
CREATE OR ALTER PROCEDURE ops.usp_ApiShippingFee_Collect
 @CompanyID bigint,@ActorID bigint,@ShipmentID bigint,@ExpectedVersion binary(8),@Amount decimal(18,2),@RequestID uniqueidentifier,@ReferenceNo nvarchar(100)=NULL
AS
BEGIN
 SET NOCOUNT ON;SET XACT_ABORT ON;
 BEGIN TRY
 IF @Amount IS NULL OR @Amount<=0 OR @RequestID IS NULL OR @RequestID='00000000-0000-0000-0000-000000000000' THROW 60101,'Positive fee amount and request ID are required.',1;
 BEGIN TRAN;
 IF NOT EXISTS(SELECT 1 FROM core.Company WITH(UPDLOCK,HOLDLOCK) WHERE CompanyID=@CompanyID AND IsActive=1) THROW 60102,'Company is inactive.',1;
 IF NOT EXISTS(SELECT 1 FROM sec.AppUser WHERE UserID=@ActorID AND CompanyID=@CompanyID AND IsActive=1) THROW 60100,'Actor not found.',1;
 DECLARE @version binary(8),@branch bigint,@id bigint,@oldAmount decimal(18,2),@oldShipment bigint,@oldReference nvarchar(100);
 SELECT @version=RowVersion,@branch=BranchID FROM ops.Shipment WITH(UPDLOCK,HOLDLOCK) WHERE ShipmentID=@ShipmentID AND CompanyID=@CompanyID;
 IF @branch IS NULL THROW 60100,'Shipment not found.',1;
 SELECT @id=ShippingFeeCollectionID,@oldAmount=Amount,@oldShipment=ShipmentID,@oldReference=ReferenceNo FROM ops.ShippingFeeCollection WITH(UPDLOCK,HOLDLOCK) WHERE CompanyID=@CompanyID AND RequestID=@RequestID;
 IF @id IS NOT NULL BEGIN
  IF @oldAmount<>@Amount OR @oldShipment<>@ShipmentID OR ISNULL(@oldReference,N'')<>ISNULL(@ReferenceNo,N'') THROW 60102,'Request key conflicts with previous shipping fee collection.',1;
  COMMIT;SELECT @id AS ID,@version AS RowVersion,CAST(1 AS bit) AS Replayed;RETURN;
 END;
 IF @ExpectedVersion IS NULL OR @version<>@ExpectedVersion THROW 60103,'Shipment changed; reload.',1;
 IF NOT EXISTS(SELECT 1 FROM core.Branch WHERE BranchID=@branch AND IsActive=1) THROW 60102,'Branch is inactive.',1;
 EXEC fin.usp_ApiShippingCharge_Ensure @CompanyID,@ActorID,@ShipmentID,0;
 IF EXISTS(SELECT 1 FROM fin.ApiShippingCharge WHERE ShipmentID=@ShipmentID AND FinalizedAt IS NOT NULL) THROW 60102,'Return shipping fee is finalized; late customer payment requires reconciliation.',1;
 IF @Amount>(SELECT FeeDue-CustomerCollected-MerchantCharged FROM fin.ApiShippingCharge WHERE ShipmentID=@ShipmentID) THROW 60102,'Amount exceeds outstanding shipping fee.',1;
 DECLARE @ids TABLE(ID bigint);
 INSERT ops.ShippingFeeCollection(CompanyID,ShipmentID,AssignmentID,HolderType,CourierID,AgentID,Amount,RequestID,ReferenceNo,CreatedByUserID) OUTPUT inserted.ShippingFeeCollectionID INTO @ids SELECT @CompanyID,@ShipmentID,AssignmentID,HolderType,CourierID,AgentID,@Amount,@RequestID,@ReferenceNo,@ActorID FROM fin.ApiShippingCharge WHERE ShipmentID=@ShipmentID;
 SELECT @id=ID FROM @ids;
 UPDATE fin.ApiShippingCharge SET CustomerCollected=CustomerCollected+@Amount WHERE ShipmentID=@ShipmentID;
 UPDATE ops.Shipment SET CurrentStatusCode=CurrentStatusCode WHERE ShipmentID=@ShipmentID AND RowVersion=@ExpectedVersion;
 SELECT @version=RowVersion FROM ops.Shipment WHERE ShipmentID=@ShipmentID;
 DECLARE @json nvarchar(max)=(SELECT @ShipmentID AS ShipmentID,@Amount AS Amount,@RequestID AS RequestID FOR JSON PATH,WITHOUT_ARRAY_WRAPPER);
 INSERT admin.AuditLog(CompanyID,UserID,BranchID,EntityType,EntityID,ActionCode,NewValueJson) VALUES(@CompanyID,@ActorID,@branch,N'ops.ShippingFeeCollection',CONVERT(nvarchar(100),@id),N'COLLECT',@json);
 COMMIT;SELECT @id AS ID,@version AS RowVersion,CAST(0 AS bit) AS Replayed;
 END TRY
 BEGIN CATCH
 IF XACT_STATE()<>0 ROLLBACK;
 THROW;
 END CATCH
END;
GO
CREATE OR ALTER PROCEDURE ops.usp_ApiShippingCharge_Read @CompanyID bigint,@ShipmentID bigint
AS
BEGIN
 SET NOCOUNT ON;SET XACT_ABORT ON;
 BEGIN TRY
 BEGIN TRAN;
 DECLARE @lock bigint;
 SELECT @lock=CompanyID FROM core.Company WITH(UPDLOCK,HOLDLOCK) WHERE CompanyID=@CompanyID;
 SELECT f.AppliedShippingFee,CASE a.AssigneeType WHEN N'COURIER' THEN f.CourierCost WHEN N'AGENT' THEN f.AgentCost ELSE NULL END AS HolderShare,f.AppliedShippingFee-CASE a.AssigneeType WHEN N'COURIER' THEN f.CourierCost WHEN N'AGENT' THEN f.AgentCost ELSE 0 END AS CompanyShare,COALESCE(q.CustomerCollected,0) AS CustomerCollected,COALESCE(q.MerchantCharged,0) AS MerchantCharged,f.AppliedShippingFee-COALESCE(q.CustomerCollected,0)-COALESCE(q.MerchantCharged,0) AS OutstandingAmount,a.AssigneeType AS HolderType,q.FinalizedAt
 FROM ops.Shipment s JOIN fin.FinancialSnapshot f ON f.ShipmentID=s.ShipmentID LEFT JOIN ops.Assignment a ON a.ShipmentID=s.ShipmentID AND a.StatusCode=N'CONFIRMED' LEFT JOIN fin.ApiShippingCharge q ON q.ShipmentID=s.ShipmentID WHERE s.CompanyID=@CompanyID AND s.ShipmentID=@ShipmentID;
 SELECT c.ShippingFeeCollectionID,c.Amount,c.CollectionAt,c.CreatedByUserID,COALESCE(h.Allocated,0) AS AllocatedAmount,c.Amount-COALESCE(h.Allocated,0) AS AvailableAmount FROM ops.ShippingFeeCollection c OUTER APPLY(SELECT SUM(l.AllocatedAmount) AS Allocated FROM ops.CashHandoverShippingFeeLine l JOIN ops.CashHandover h ON h.CashHandoverID=l.CashHandoverID WHERE l.ShippingFeeCollectionID=c.ShippingFeeCollectionID AND h.StatusCode<>N'REJECTED')h WHERE c.CompanyID=@CompanyID AND c.ShipmentID=@ShipmentID ORDER BY c.ShippingFeeCollectionID;
 COMMIT;
 END TRY
 BEGIN CATCH
 IF XACT_STATE()<>0 ROLLBACK;
 THROW;
 END CATCH
END;
GO
BEGIN TRAN;
INSERT sec.Permission(PermissionCode,Description) SELECT code,code FROM(VALUES(N'OPS_SHIPPING_FEES_READ'),(N'OPS_SHIPPING_FEES_COLLECT'))p(code) WHERE NOT EXISTS(SELECT 1 FROM sec.Permission WHERE PermissionCode=p.code);
IF DATABASE_PRINCIPAL_ID(N'logistics_auth_runtime') IS NOT NULL BEGIN
 GRANT EXECUTE ON OBJECT::ops.usp_ApiShippingFee_Collect TO logistics_auth_runtime;
 GRANT EXECUTE ON OBJECT::ops.usp_ApiShippingCharge_Read TO logistics_auth_runtime;
 GRANT SELECT ON OBJECT::ops.CashHandoverShippingFeeLine TO logistics_auth_runtime;
 DENY SELECT,INSERT,UPDATE,DELETE ON OBJECT::fin.ApiShippingCharge TO logistics_auth_runtime;
 DENY SELECT,INSERT,UPDATE,DELETE ON OBJECT::ops.ShippingFeeCollection TO logistics_auth_runtime;
 DENY INSERT,UPDATE,DELETE ON OBJECT::ops.CashHandoverShippingFeeLine TO logistics_auth_runtime;
END;
COMMIT;
GO
CREATE OR ALTER PROCEDURE ops.usp_ApiCashHandover_Create
 @CompanyID bigint,@ActorID bigint,@BranchID bigint,@HolderType nvarchar(20),@HolderID bigint,@RequestID uniqueidentifier,@LinesJson nvarchar(max),@FeeLinesJson nvarchar(max)=N'[]'
AS
BEGIN
 SET NOCOUNT ON;SET XACT_ABORT ON;
 BEGIN TRY
 IF @HolderType NOT IN(N'COURIER',N'AGENT') OR @HolderID<=0 OR @RequestID IS NULL OR @RequestID='00000000-0000-0000-0000-000000000000' OR ISJSON(@LinesJson)<>1 THROW 59911,'Invalid handover fields.',1;
 DECLARE @fees TABLE(ShippingFeeCollectionID bigint,Amount decimal(18,2));
 IF ISJSON(@FeeLinesJson)<>1 THROW 59911,'Invalid shipping fee lines.',1;
 INSERT @fees SELECT ShippingFeeCollectionID,Amount FROM OPENJSON(@FeeLinesJson) WITH(ShippingFeeCollectionID bigint '$.ShippingFeeCollectionId',Amount decimal(18,2) '$.Amount');
 IF EXISTS(SELECT 1 FROM @fees WHERE ShippingFeeCollectionID IS NULL OR ShippingFeeCollectionID<=0 OR Amount IS NULL OR Amount<=0) OR EXISTS(SELECT ShippingFeeCollectionID FROM @fees GROUP BY ShippingFeeCollectionID HAVING COUNT(*)>1) THROW 59911,'Invalid distinct shipping fee lines.',1;
 DECLARE @lines TABLE(CollectionID bigint,Amount decimal(18,2));
 INSERT @lines SELECT CollectionID,Amount FROM OPENJSON(@LinesJson) WITH(CollectionID bigint '$.CollectionId',Amount decimal(18,2) '$.Amount');
 IF ((SELECT COUNT(*) FROM @lines)+(SELECT COUNT(*) FROM @fees)) NOT BETWEEN 1 AND 100 OR EXISTS(SELECT 1 FROM @lines WHERE CollectionID IS NULL OR CollectionID<=0 OR Amount IS NULL OR Amount<=0) OR EXISTS(SELECT CollectionID FROM @lines GROUP BY CollectionID HAVING COUNT(*)>1) THROW 59911,'One to 100 distinct positive collection lines are required.',1;
 BEGIN TRAN;
 IF NOT EXISTS(SELECT 1 FROM core.Company WITH(UPDLOCK,HOLDLOCK) WHERE CompanyID=@CompanyID AND IsActive=1) THROW 59912,'Company is inactive.',1;
 IF NOT EXISTS(SELECT 1 FROM sec.AppUser WHERE UserID=@ActorID AND CompanyID=@CompanyID AND IsActive=1) THROW 59910,'Actor not found.',1;
 DECLARE @canonical nvarchar(max)=(SELECT CollectionID,Amount FROM @lines ORDER BY CollectionID FOR JSON PATH),@hash binary(32),@handover bigint,@oldhash binary(32),@operation nvarchar(30);
 SET @hash=HASHBYTES('SHA2_256',(SELECT @BranchID AS BranchID,@HolderType AS HolderType,@HolderID AS HolderID,JSON_QUERY(@canonical) AS Lines FOR JSON PATH,WITHOUT_ARRAY_WRAPPER));
 SELECT @handover=CashHandoverID,@oldhash=RequestHash,@operation=OperationCode FROM ops.ApiCashRequest WITH(UPDLOCK,HOLDLOCK) WHERE CompanyID=@CompanyID AND RequestID=@RequestID;
 IF EXISTS(SELECT 1 FROM @fees) BEGIN
  DECLARE @canonicalFees nvarchar(max)=(SELECT ShippingFeeCollectionID,Amount FROM @fees ORDER BY ShippingFeeCollectionID FOR JSON PATH);
  SET @hash=HASHBYTES('SHA2_256',(SELECT @BranchID AS BranchID,@HolderType AS HolderType,@HolderID AS HolderID,JSON_QUERY(@canonical) AS Lines,JSON_QUERY(@canonicalFees) AS ShippingFeeLines FOR JSON PATH,WITHOUT_ARRAY_WRAPPER));
 END;
 IF @operation IS NOT NULL BEGIN
  IF @operation<>N'HANDOVER' OR @oldhash<>@hash THROW 59912,'Request ID has already been used with different fields.',1;
  COMMIT;
  SELECT @handover AS ID,CAST(1 AS bit) AS Replayed;
  RETURN;
 END;
 IF NOT EXISTS(SELECT 1 FROM core.Branch WHERE BranchID=@BranchID AND CompanyID=@CompanyID) THROW 59910,'Branch not found.',1;
 IF NOT EXISTS(SELECT 1 FROM core.Branch WHERE BranchID=@BranchID AND IsActive=1) THROW 59912,'Branch is inactive.',1;
 IF @HolderType=N'COURIER' AND NOT EXISTS(SELECT 1 FROM party.Courier WHERE CourierID=@HolderID AND CompanyID=@CompanyID) THROW 59910,'Courier not found.',1;
 IF @HolderType=N'AGENT' AND NOT EXISTS(SELECT 1 FROM party.Agent WHERE AgentID=@HolderID AND CompanyID=@CompanyID) THROW 59910,'Agent not found.',1;
 IF EXISTS(SELECT 1 FROM @lines l LEFT JOIN ops.CollectionTransaction c WITH(UPDLOCK,HOLDLOCK) ON c.CollectionID=l.CollectionID LEFT JOIN ops.Shipment s ON s.ShipmentID=c.ShipmentID WHERE c.CollectionID IS NULL OR s.CompanyID<>@CompanyID) THROW 59910,'Collection not found.',1;
 IF EXISTS(SELECT 1 FROM @lines l JOIN ops.CollectionTransaction c ON c.CollectionID=l.CollectionID JOIN ops.Shipment s ON s.ShipmentID=c.ShipmentID WHERE s.BranchID<>@BranchID OR s.CurrentStatusCode<>N'DELIVERED' OR c.StatusCode<>N'CONFIRMED' OR c.PaymentMethodCode<>N'CASH' OR c.CollectedByType<>@HolderType OR (@HolderType=N'COURIER' AND (c.CourierID IS NULL OR c.CourierID<>@HolderID)) OR (@HolderType=N'AGENT' AND (c.AgentID IS NULL OR c.AgentID<>@HolderID)) OR EXISTS(SELECT 1 FROM ops.CollectionTransaction r WHERE r.ReversalOfCollectionID=c.CollectionID AND r.StatusCode=N'REVERSED')) THROW 59912,'Collection holder, branch or cash status is ineligible.',1;
 IF EXISTS(SELECT 1 FROM @lines l JOIN ops.CollectionTransaction c ON c.CollectionID=l.CollectionID OUTER APPLY(SELECT COALESCE(SUM(hl.AllocatedAmount),0) AS Allocated FROM ops.CashHandoverLine hl WITH(UPDLOCK,HOLDLOCK) JOIN ops.CashHandover h WITH(UPDLOCK,HOLDLOCK) ON h.CashHandoverID=hl.CashHandoverID WHERE hl.CollectionID=l.CollectionID AND h.StatusCode<>N'REJECTED')a WHERE l.Amount>c.Amount-a.Allocated) THROW 59912,'Amount exceeds unallocated cash collection.',1;
 IF EXISTS(SELECT 1 FROM @fees f LEFT JOIN ops.ShippingFeeCollection c WITH(UPDLOCK,HOLDLOCK) ON c.ShippingFeeCollectionID=f.ShippingFeeCollectionID WHERE c.ShippingFeeCollectionID IS NULL OR c.CompanyID<>@CompanyID) THROW 59910,'Shipping fee collection not found.',1;
 IF EXISTS(SELECT 1 FROM @fees f JOIN ops.ShippingFeeCollection c ON c.ShippingFeeCollectionID=f.ShippingFeeCollectionID JOIN ops.Shipment s ON s.ShipmentID=c.ShipmentID OUTER APPLY(SELECT COALESCE(SUM(l.AllocatedAmount),0) AS Allocated FROM ops.CashHandoverShippingFeeLine l WITH(UPDLOCK,HOLDLOCK) JOIN ops.CashHandover h ON h.CashHandoverID=l.CashHandoverID WHERE l.ShippingFeeCollectionID=c.ShippingFeeCollectionID AND h.StatusCode<>N'REJECTED')a WHERE s.BranchID<>@BranchID OR c.HolderType<>@HolderType OR (@HolderType=N'COURIER' AND (c.CourierID IS NULL OR c.CourierID<>@HolderID)) OR (@HolderType=N'AGENT' AND (c.AgentID IS NULL OR c.AgentID<>@HolderID)) OR f.Amount>c.Amount-a.Allocated) THROW 59912,'Shipping fee holder, branch or available amount is ineligible.',1;
 DECLARE @total decimal(38,2)=COALESCE((SELECT SUM(Amount) FROM @lines),0)+COALESCE((SELECT SUM(Amount) FROM @fees),0);
 IF @total>9999999999999999.99 THROW 59911,'Handover total exceeds the supported amount.',1;
 IF NOT EXISTS(SELECT 1 FROM ref.CashHandoverStatus WHERE StatusCode=N'DRAFT' AND IsActive=1) THROW 59912,'Draft status is unavailable.',1;
 IF NOT EXISTS(SELECT 1 FROM core.NumberSequence WHERE CompanyID=@CompanyID AND DocumentTypeCode=N'API_CASH_HANDOVER') INSERT core.NumberSequence(CompanyID,DocumentTypeCode,Prefix,NextNumber,NumberLength,ResetPolicyCode) VALUES(@CompanyID,N'API_CASH_HANDOVER',N'H'+CONVERT(nvarchar(20),@CompanyID)+N'-',1,10,N'NONE');
 DECLARE @number bigint,@length tinyint,@prefix nvarchar(20),@reset nvarchar(20),@no nvarchar(50);
 SELECT @number=NextNumber,@length=NumberLength,@prefix=Prefix,@reset=ResetPolicyCode FROM core.NumberSequence WITH(UPDLOCK,HOLDLOCK) WHERE CompanyID=@CompanyID AND DocumentTypeCode=N'API_CASH_HANDOVER';
 IF @reset<>N'NONE' OR @number<=0 OR LEN(CONVERT(nvarchar(20),@number))>@length OR @prefix IS NULL THROW 59912,'Handover sequence is invalid or exhausted.',1;
 SET @no=@prefix+RIGHT(REPLICATE(N'0',@length)+CONVERT(nvarchar(20),@number),@length);
 UPDATE core.NumberSequence SET NextNumber=NextNumber+1 WHERE CompanyID=@CompanyID AND DocumentTypeCode=N'API_CASH_HANDOVER';
 DECLARE @ids TABLE(ID bigint);
 INSERT ops.CashHandover(CompanyID,BranchID,HandoverNo,HolderType,CourierID,AgentID,ExpectedAmount,HandedOverAmount,StatusCode) OUTPUT inserted.CashHandoverID INTO @ids VALUES(@CompanyID,@BranchID,@no,@HolderType,CASE WHEN @HolderType=N'COURIER' THEN @HolderID END,CASE WHEN @HolderType=N'AGENT' THEN @HolderID END,@total,@total,N'DRAFT');
 SELECT @handover=ID FROM @ids;
 INSERT ops.CashHandoverLine(CashHandoverID,CollectionID,AllocatedAmount) SELECT @handover,CollectionID,Amount FROM @lines;
 INSERT ops.CashHandoverShippingFeeLine(CashHandoverID,ShippingFeeCollectionID,AllocatedAmount) SELECT @handover,ShippingFeeCollectionID,Amount FROM @fees;
 INSERT ops.ApiCashRequest(CompanyID,RequestID,OperationCode,RequestHash,CashHandoverID) VALUES(@CompanyID,@RequestID,N'HANDOVER',@hash,@handover);
 DECLARE @json nvarchar(max)=(SELECT @no AS HandoverNo,@HolderType AS HolderType,@HolderID AS HolderID,@total AS Amount,JSON_QUERY(@canonical) AS Lines FOR JSON PATH,WITHOUT_ARRAY_WRAPPER);
 INSERT admin.AuditLog(CompanyID,UserID,BranchID,EntityType,EntityID,ActionCode,NewValueJson) VALUES(@CompanyID,@ActorID,@BranchID,N'ops.CashHandover',CONVERT(nvarchar(100),@handover),N'CREATE',@json);
 COMMIT;
 SELECT @handover AS ID,CAST(0 AS bit) AS Replayed;
 END TRY
 BEGIN CATCH
 IF XACT_STATE()<>0 ROLLBACK;
 THROW;
 END CATCH
END;
GO
CREATE OR ALTER PROCEDURE ops.usp_ApiCashHandover_Transition
 @CompanyID bigint,@ActorID bigint,@CashHandoverID bigint,@ExpectedVersion binary(8),@Action nvarchar(20),@ConfirmedAmount decimal(18,2)=NULL
AS
BEGIN
 SET NOCOUNT ON;SET XACT_ABORT ON;
 BEGIN TRY
 IF @Action NOT IN(N'SUBMIT',N'CONFIRM') THROW 59911,'Invalid handover action.',1;
 BEGIN TRAN;
 IF NOT EXISTS(SELECT 1 FROM core.Company WITH(UPDLOCK,HOLDLOCK) WHERE CompanyID=@CompanyID AND IsActive=1) THROW 59912,'Company is inactive.',1;
 IF NOT EXISTS(SELECT 1 FROM sec.AppUser WHERE UserID=@ActorID AND CompanyID=@CompanyID AND IsActive=1) THROW 59910,'Actor not found.',1;
 DECLARE @version binary(8),@branch bigint,@status nvarchar(30);
 SELECT @version=RowVersion,@branch=BranchID,@status=StatusCode FROM ops.CashHandover WITH(UPDLOCK,HOLDLOCK) WHERE CashHandoverID=@CashHandoverID AND CompanyID=@CompanyID;
 IF @branch IS NULL THROW 59910,'Handover not found.',1;
 IF @ExpectedVersion IS NULL OR @version<>@ExpectedVersion THROW 59913,'Handover changed; reload.',1;
 IF NOT EXISTS(SELECT 1 FROM core.Branch WHERE BranchID=@branch AND CompanyID=@CompanyID AND IsActive=1) THROW 59912,'Branch is inactive.',1;
 IF (@Action=N'SUBMIT' AND @status<>N'DRAFT') OR (@Action=N'CONFIRM' AND @status<>N'SUBMITTED') THROW 59912,'Handover is not in the required state.',1;
 IF NOT EXISTS(SELECT 1 FROM ref.CashHandoverStatus WHERE StatusCode=CASE @Action WHEN N'SUBMIT' THEN N'SUBMITTED' ELSE N'CONFIRMED' END AND IsActive=1) THROW 59912,'Target handover status is unavailable.',1;
 IF EXISTS(SELECT 1 FROM ops.CashHandoverLine l JOIN ops.CollectionTransaction c ON c.CollectionID=l.CollectionID JOIN ops.Shipment s ON s.ShipmentID=c.ShipmentID WHERE l.CashHandoverID=@CashHandoverID AND (s.CompanyID<>@CompanyID OR s.BranchID<>@branch OR s.CurrentStatusCode<>N'DELIVERED' OR NOT EXISTS(SELECT 1 FROM fin.LedgerEntry le WHERE le.SourceEventCode=N'MERCHANT_COD_CONFIRMED' AND le.SourceEventID=c.CollectionID AND le.ShipmentID=c.ShipmentID AND le.CreditAmount=c.Amount AND le.DebitAmount=0 AND le.IsReversed=0))) THROW 59912,'Delivered collection and COD ledger posting are required.',1;
 IF EXISTS(SELECT 1 FROM ops.CashHandoverLine l JOIN ops.CollectionTransaction c WITH(UPDLOCK,HOLDLOCK) ON c.CollectionID=l.CollectionID JOIN ops.CashHandover h ON h.CashHandoverID=l.CashHandoverID OUTER APPLY(SELECT COALESCE(SUM(l2.AllocatedAmount),0) AS Allocated FROM ops.CashHandoverLine l2 WITH(UPDLOCK,HOLDLOCK) JOIN ops.CashHandover h2 ON h2.CashHandoverID=l2.CashHandoverID WHERE l2.CollectionID=l.CollectionID AND h2.StatusCode<>N'REJECTED')a WHERE l.CashHandoverID=@CashHandoverID AND (c.StatusCode<>N'CONFIRMED' OR c.PaymentMethodCode<>N'CASH' OR c.CollectedByType<>h.HolderType OR (h.HolderType=N'COURIER' AND (c.CourierID IS NULL OR c.CourierID<>h.CourierID)) OR (h.HolderType=N'AGENT' AND (c.AgentID IS NULL OR c.AgentID<>h.AgentID)) OR a.Allocated>c.Amount OR EXISTS(SELECT 1 FROM ops.CollectionTransaction r WITH(HOLDLOCK) WHERE r.ReversalOfCollectionID=c.CollectionID AND r.StatusCode=N'REVERSED'))) THROW 59912,'Cash collection is no longer eligible or over-allocated.',1;
 IF EXISTS(SELECT 1 FROM ops.CashHandoverShippingFeeLine WHERE CashHandoverID=@CashHandoverID) BEGIN
  DECLARE @total decimal(18,2),@expected decimal(18,2),@handed decimal(18,2);
  SELECT @expected=ExpectedAmount,@handed=HandedOverAmount FROM ops.CashHandover WHERE CashHandoverID=@CashHandoverID;
  SET @total=COALESCE((SELECT SUM(AllocatedAmount) FROM ops.CashHandoverLine WHERE CashHandoverID=@CashHandoverID),0)+COALESCE((SELECT SUM(AllocatedAmount) FROM ops.CashHandoverShippingFeeLine WHERE CashHandoverID=@CashHandoverID),0);
  IF @total<>@expected OR @total<>@handed OR @total<=0 THROW 59912,'COD and shipping fee lines must match handover total.',1;
  IF EXISTS(SELECT 1 FROM ops.CashHandoverShippingFeeLine l JOIN ops.ShippingFeeCollection c WITH(UPDLOCK,HOLDLOCK) ON c.ShippingFeeCollectionID=l.ShippingFeeCollectionID JOIN ops.Shipment s ON s.ShipmentID=c.ShipmentID JOIN ops.CashHandover h ON h.CashHandoverID=l.CashHandoverID OUTER APPLY(SELECT COALESCE(SUM(l2.AllocatedAmount),0) AS Allocated FROM ops.CashHandoverShippingFeeLine l2 JOIN ops.CashHandover h2 ON h2.CashHandoverID=l2.CashHandoverID WHERE l2.ShippingFeeCollectionID=c.ShippingFeeCollectionID AND h2.StatusCode<>N'REJECTED')a WHERE l.CashHandoverID=@CashHandoverID AND (c.CompanyID<>@CompanyID OR s.BranchID<>@branch OR c.HolderType<>h.HolderType OR (h.HolderType=N'COURIER' AND (c.CourierID IS NULL OR c.CourierID<>h.CourierID)) OR (h.HolderType=N'AGENT' AND (c.AgentID IS NULL OR c.AgentID<>h.AgentID)) OR a.Allocated>c.Amount)) THROW 59912,'Shipping fee allocation is inconsistent.',1;
  IF @Action=N'SUBMIT' UPDATE ops.CashHandover SET StatusCode=N'SUBMITTED',SubmittedAmount=@total WHERE CashHandoverID=@CashHandoverID;
  ELSE BEGIN
   IF @ConfirmedAmount IS NULL OR @ConfirmedAmount<>@total THROW 59912,'Confirmed amount must equal total including shipping fees.',1;
   IF EXISTS(SELECT 1 FROM ops.CashHandoverLine l JOIN ops.CollectionTransaction c ON c.CollectionID=l.CollectionID JOIN ops.Shipment s ON s.ShipmentID=c.ShipmentID OUTER APPLY(SELECT COUNT(*) AS AccountCount FROM fin.FinancialAccount a WHERE a.CompanyID=@CompanyID AND a.PartyType=N'MERCHANT' AND a.MerchantID=s.MerchantID AND a.AccountTypeCode=N'MERCHANT_PAYABLE' AND a.StatusCode=N'OPEN' AND a.IsActive=1)a WHERE l.CashHandoverID=@CashHandoverID AND a.AccountCount<>1) THROW 59912,'Open merchant payable account is required for each COD line.',1;
   UPDATE ops.CashHandover SET StatusCode=N'CONFIRMED',ConfirmedAmount=@ConfirmedAmount,ConfirmedAt=SYSUTCDATETIME(),ConfirmationByUserID=@ActorID,ReceivedByUserID=@ActorID,HandoverAt=SYSUTCDATETIME() WHERE CashHandoverID=@CashHandoverID;
   INSERT fin.SettlementEligibilityAllocation(CollectionID,CashHandoverLineID,FinancialAccountID,EligibleAmount,ReservedAmount,SettledAmount) SELECT l.CollectionID,l.CashHandoverLineID,a.FinancialAccountID,l.AllocatedAmount,0,0 FROM ops.CashHandoverLine l JOIN ops.CollectionTransaction c ON c.CollectionID=l.CollectionID JOIN ops.Shipment s ON s.ShipmentID=c.ShipmentID JOIN fin.FinancialAccount a ON a.CompanyID=@CompanyID AND a.MerchantID=s.MerchantID AND a.PartyType=N'MERCHANT' AND a.AccountTypeCode=N'MERCHANT_PAYABLE' AND a.StatusCode=N'OPEN' AND a.IsActive=1 WHERE l.CashHandoverID=@CashHandoverID;
  END;
 END ELSE BEGIN
  IF @Action=N'SUBMIT' EXEC ops.usp_CashHandover_Submit @CashHandoverID=@CashHandoverID,@ActorUserID=@ActorID;
  ELSE EXEC ops.usp_CashHandover_Confirm @CashHandoverID=@CashHandoverID,@ReceiverUserID=@ActorID,@ConfirmedAmount=@ConfirmedAmount;
 END;
 DECLARE @json nvarchar(max)=(SELECT @Action AS ActionCode,@ConfirmedAmount AS ConfirmedAmount FOR JSON PATH,WITHOUT_ARRAY_WRAPPER);
 INSERT admin.AuditLog(CompanyID,UserID,BranchID,EntityType,EntityID,ActionCode,NewValueJson) VALUES(@CompanyID,@ActorID,@branch,N'ops.CashHandover',CONVERT(nvarchar(100),@CashHandoverID),@Action,@json);
 COMMIT;
 SELECT @CashHandoverID AS ID,CAST(0 AS bit) AS Replayed;
 END TRY
 BEGIN CATCH
 DECLARE @error int=ERROR_NUMBER(),@message nvarchar(2048)=ERROR_MESSAGE();
 IF XACT_STATE()<>0 ROLLBACK;
 IF @error BETWEEN 51010 AND 51029 THROW 59912,@message,1;
 THROW;
 END CATCH
END;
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
 IF @Action=N'COMPLETE' EXEC fin.usp_ApiShippingCharge_Ensure @CompanyID,@ActorID,@ShipmentID,1;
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



