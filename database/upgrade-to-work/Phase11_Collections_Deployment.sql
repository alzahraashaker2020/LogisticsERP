IF DB_NAME()<>N'LogisticsERP_Test' THROW 61007,'Wrong work upgrade target.',1;
GO
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO
IF OBJECT_ID(N'ops.TR_Collection_CODMerchantLedger_Ph3',N'TR') IS NULL OR EXISTS(SELECT 1 FROM sys.triggers WHERE object_id=OBJECT_ID(N'ops.TR_Collection_CODMerchantLedger_Ph3') AND is_disabled=1) THROW 59902,'Active COD ledger trigger is required.',1;
IF OBJECT_ID(N'ops.usp_CashHandover_Confirm',N'P') IS NULL THROW 59912,'Existing cash handover procedures are required.',1;
IF OBJECT_ID(N'ops.ApiCashRequest',N'U') IS NULL
 CREATE TABLE ops.ApiCashRequest(CompanyID bigint NOT NULL,RequestID uniqueidentifier NOT NULL,OperationCode nvarchar(30) NOT NULL,RequestHash binary(32) NOT NULL,CollectionID bigint NULL,CashHandoverID bigint NULL,CreatedAt datetime2(0) NOT NULL CONSTRAINT DF_ApiCashRequest_Created DEFAULT SYSUTCDATETIME(),CONSTRAINT PK_ApiCashRequest PRIMARY KEY(CompanyID,RequestID),CONSTRAINT FK_ApiCashRequest_Company FOREIGN KEY(CompanyID) REFERENCES core.Company(CompanyID),CONSTRAINT FK_ApiCashRequest_Collection FOREIGN KEY(CollectionID) REFERENCES ops.CollectionTransaction(CollectionID),CONSTRAINT FK_ApiCashRequest_Handover FOREIGN KEY(CashHandoverID) REFERENCES ops.CashHandover(CashHandoverID),CONSTRAINT CK_ApiCashRequest_Result CHECK((OperationCode=N'COLLECTION' AND CollectionID IS NOT NULL AND CashHandoverID IS NULL) OR (OperationCode=N'HANDOVER' AND CollectionID IS NULL AND CashHandoverID IS NOT NULL)));
GO
CREATE OR ALTER PROCEDURE ops.usp_ApiCollection_Create
 @CompanyID bigint,@ActorID bigint,@ShipmentID bigint,@ExpectedVersion binary(8),@DeliveryAttemptID bigint,@Amount decimal(18,2),@RequestID uniqueidentifier,@ReferenceNo nvarchar(100)=NULL
AS
BEGIN
 SET NOCOUNT ON;SET XACT_ABORT ON;
 BEGIN TRY
 EXEC sys.sp_set_session_context @key=N'AppUserID',@value=NULL;
 IF @Amount IS NULL OR @Amount<=0 OR @RequestID IS NULL OR @RequestID='00000000-0000-0000-0000-000000000000' THROW 59901,'Positive amount and request ID are required.',1;
 BEGIN TRAN;
 IF NOT EXISTS(SELECT 1 FROM core.Company WITH(UPDLOCK,HOLDLOCK) WHERE CompanyID=@CompanyID AND IsActive=1) THROW 59902,'Company is inactive.',1;
 IF NOT EXISTS(SELECT 1 FROM sec.AppUser WHERE CompanyID=@CompanyID AND UserID=@ActorID AND IsActive=1) THROW 59900,'Actor not found.',1;
 DECLARE @branch bigint,@merchant bigint,@order decimal(18,2),@version binary(8),@status nvarchar(40);
 SELECT @branch=BranchID,@merchant=MerchantID,@order=OrderAmount,@version=RowVersion,@status=CurrentStatusCode FROM ops.Shipment WITH(UPDLOCK,HOLDLOCK) WHERE ShipmentID=@ShipmentID AND CompanyID=@CompanyID;
 IF @branch IS NULL THROW 59900,'Shipment not found.',1;
 DECLARE @hash binary(32)=HASHBYTES('SHA2_256',(SELECT @ShipmentID AS ShipmentID,@DeliveryAttemptID AS AttemptID,@Amount AS Amount,@ReferenceNo AS ReferenceNo FOR JSON PATH,WITHOUT_ARRAY_WRAPPER)),@collection bigint,@oldhash binary(32),@operation nvarchar(30);
 SELECT @collection=CollectionID,@oldhash=RequestHash,@operation=OperationCode FROM ops.ApiCashRequest WITH(UPDLOCK,HOLDLOCK) WHERE CompanyID=@CompanyID AND RequestID=@RequestID;
 IF @operation IS NOT NULL BEGIN
  IF @operation<>N'COLLECTION' OR @hash<>@oldhash THROW 59902,'Request ID has already been used with different fields.',1;
  COMMIT;
  SELECT @collection AS ID,@version AS RowVersion,CAST(1 AS bit) AS Replayed;
  RETURN;
 END;
 IF @ExpectedVersion IS NULL OR @version<>@ExpectedVersion THROW 59903,'Shipment changed; reload.',1;
 IF @status<>N'DELIVERED' THROW 59902,'Collection requires a delivered shipment.',1;
 IF NOT EXISTS(SELECT 1 FROM core.Branch WHERE BranchID=@branch AND CompanyID=@CompanyID AND IsActive=1) THROW 59902,'Branch is inactive.',1;
 DECLARE @assignment bigint,@type nvarchar(20),@courier bigint,@agent bigint;
 SELECT @assignment=a.AssignmentID,@type=a.AssigneeType,@courier=a.CourierID,@agent=a.AgentID FROM ops.DeliveryAttempt d JOIN ops.Assignment a ON a.AssignmentID=d.AssignmentID AND a.ShipmentID=d.ShipmentID WHERE d.DeliveryAttemptID=@DeliveryAttemptID AND d.ShipmentID=@ShipmentID AND d.ResultCode=N'DELIVERED' AND a.StatusCode=N'CONFIRMED' AND a.ReceiptConfirmedAt IS NOT NULL;
 IF @assignment IS NULL THROW 59902,'Successful delivery attempt with confirmed assignment is required.',1;
 IF NOT EXISTS(SELECT 1 FROM ops.CustodyHistory WHERE ShipmentID=@ShipmentID AND AssignmentID=@assignment AND HolderType=N'CUSTOMER' AND ToAt IS NULL) THROW 59902,'Delivered customer custody is inconsistent.',1;
 IF EXISTS(SELECT 1 FROM ops.CollectionTransaction WHERE ShipmentID=@ShipmentID AND (StatusCode<>N'CONFIRMED' OR ReversalOfCollectionID IS NOT NULL)) THROW 59902,'Existing collection adjustments require reconciliation.',1;
 DECLARE @total decimal(18,2),@snapshot bigint,@recorded decimal(18,2),@snapshotOrder decimal(18,2),@account bigint,@accounts int;
 SELECT @total=COALESCE(SUM(Amount),0) FROM ops.CollectionTransaction WITH(UPDLOCK,HOLDLOCK) WHERE ShipmentID=@ShipmentID AND StatusCode=N'CONFIRMED';
 SELECT @snapshot=FinancialSnapshotID,@recorded=CollectedAmount,@snapshotOrder=OrderAmount FROM fin.FinancialSnapshot WITH(UPDLOCK,HOLDLOCK) WHERE ShipmentID=@ShipmentID;
 IF @snapshot IS NULL OR @recorded<>@total OR @snapshotOrder<>@order THROW 59902,'Collection and financial snapshot balances are inconsistent.',1;
 IF @Amount>@order-@total THROW 59902,'Amount exceeds outstanding order value; shipping fee is excluded.',1;
 IF NOT EXISTS(SELECT 1 FROM ref.CollectionStatus WHERE StatusCode=N'CONFIRMED' AND IsActive=1) OR NOT EXISTS(SELECT 1 FROM ref.LookupValue WHERE LookupTypeCode=N'PAYMENT_METHOD' AND ValueCode=N'CASH' AND IsActive=1) THROW 59902,'Confirmed cash lookup is unavailable.',1;
 IF NOT EXISTS(SELECT 1 FROM sys.triggers WHERE object_id=OBJECT_ID(N'ops.TR_Collection_CODMerchantLedger_Ph3') AND is_disabled=0) THROW 59902,'COD ledger protection is unavailable.',1;
 SELECT @accounts=COUNT(*),@account=MAX(FinancialAccountID) FROM fin.FinancialAccount WITH(UPDLOCK,HOLDLOCK) WHERE CompanyID=@CompanyID AND MerchantID=@merchant AND PartyType=N'MERCHANT' AND AccountTypeCode=N'MERCHANT_PAYABLE';
 IF @accounts=0 BEGIN
  IF NOT EXISTS(SELECT 1 FROM ref.FinancialAccountStatus WHERE StatusCode=N'OPEN' AND IsActive=1) THROW 59902,'Open account status is unavailable.',1;
  DECLARE @accountIDs TABLE(ID bigint);
  INSERT fin.FinancialAccount(CompanyID,PartyType,MerchantID,AccountCode,StatusCode,IsActive,AccountTypeCode) OUTPUT inserted.FinancialAccountID INTO @accountIDs VALUES(@CompanyID,N'MERCHANT',@merchant,N'API_MP_'+CONVERT(nvarchar(20),@merchant),N'OPEN',1,N'MERCHANT_PAYABLE');
  SELECT @account=ID FROM @accountIDs;
  INSERT admin.AuditLog(CompanyID,UserID,BranchID,EntityType,EntityID,ActionCode,NewValueJson) VALUES(@CompanyID,@ActorID,@branch,N'fin.FinancialAccount',CONVERT(nvarchar(100),@account),N'CREATE',N'{"AccountTypeCode":"MERCHANT_PAYABLE"}');
 END ELSE IF @accounts<>1 OR NOT EXISTS(SELECT 1 FROM fin.FinancialAccount WHERE FinancialAccountID=@account AND IsActive=1 AND StatusCode=N'OPEN') THROW 59902,'An existing merchant payable account is closed or inactive.',1;
 DECLARE @clock datetime2(7)=SYSUTCDATETIME(),@now datetime2(0);
 SET @now=DATEADD(NANOSECOND,-DATEPART(NANOSECOND,@clock),@clock);
 DECLARE @ids TABLE(ID bigint);
 EXEC sys.sp_set_session_context @key=N'AppUserID',@value=@ActorID;
 INSERT ops.CollectionTransaction(ShipmentID,DeliveryAttemptID,Amount,CollectedByType,CourierID,AgentID,PaymentMethodCode,ReferenceNo,CollectionAt,StatusCode,CreatedByUserID) OUTPUT inserted.CollectionID INTO @ids VALUES(@ShipmentID,@DeliveryAttemptID,@Amount,@type,@courier,@agent,N'CASH',@ReferenceNo,@now,N'CONFIRMED',@ActorID);
 EXEC sys.sp_set_session_context @key=N'AppUserID',@value=NULL;
 SELECT @collection=ID FROM @ids;
 IF NOT EXISTS(SELECT 1 FROM fin.LedgerEntry WHERE FinancialAccountID=@account AND SourceEventCode=N'MERCHANT_COD_CONFIRMED' AND SourceEventID=@collection AND CreditAmount=@Amount AND DebitAmount=0 AND IsReversed=0) THROW 59902,'Atomic merchant COD posting is missing.',1;
 UPDATE fin.FinancialSnapshot SET CollectedAmount=@total+@Amount WHERE FinancialSnapshotID=@snapshot;
 UPDATE ops.Shipment SET CurrentStatusCode=CurrentStatusCode WHERE ShipmentID=@ShipmentID AND RowVersion=@ExpectedVersion;
 IF @@ROWCOUNT<>1 THROW 59903,'Shipment changed; reload.',1;
 SELECT @version=RowVersion FROM ops.Shipment WHERE ShipmentID=@ShipmentID;
 INSERT ops.ApiCashRequest(CompanyID,RequestID,OperationCode,RequestHash,CollectionID) VALUES(@CompanyID,@RequestID,N'COLLECTION',@hash,@collection);
 DECLARE @json nvarchar(max)=(SELECT @ShipmentID AS ShipmentID,@Amount AS Amount,@DeliveryAttemptID AS DeliveryAttemptID,@type AS HolderType,@RequestID AS RequestID FOR JSON PATH,WITHOUT_ARRAY_WRAPPER);
 INSERT admin.AuditLog(CompanyID,UserID,BranchID,EntityType,EntityID,ActionCode,NewValueJson) VALUES(@CompanyID,@ActorID,@branch,N'ops.CollectionTransaction',CONVERT(nvarchar(100),@collection),N'CONFIRM',@json);
 COMMIT;
 SELECT @collection AS ID,@version AS RowVersion,CAST(0 AS bit) AS Replayed;
 END TRY
 BEGIN CATCH
 IF XACT_STATE()<>0 ROLLBACK;
 EXEC sys.sp_set_session_context @key=N'AppUserID',@value=NULL;
 THROW;
 END CATCH
END;
GO
CREATE OR ALTER PROCEDURE ops.usp_ApiCollection_Read
 @CompanyID bigint,@ShipmentID bigint
AS
BEGIN
 SET NOCOUNT ON;SET XACT_ABORT ON;
 BEGIN TRY
 BEGIN TRAN;
 DECLARE @lock bigint;
 SELECT @lock=CompanyID FROM core.Company WITH(UPDLOCK,HOLDLOCK) WHERE CompanyID=@CompanyID;
 SELECT s.OrderAmount,f.CollectedAmount,s.OrderAmount-f.CollectedAmount AS RemainingAmount FROM ops.Shipment s JOIN fin.FinancialSnapshot f ON f.ShipmentID=s.ShipmentID WHERE s.CompanyID=@CompanyID AND s.ShipmentID=@ShipmentID;
 SELECT c.CollectionID,c.ShipmentID,c.DeliveryAttemptID,c.Amount,c.CollectedByType,c.CourierID,c.AgentID,c.PaymentMethodCode,c.ReferenceNo,c.CollectionAt,c.StatusCode,c.CreatedByUserID,COALESCE(a.Allocated,0) AS AllocatedAmount,CASE WHEN c.StatusCode=N'CONFIRMED' AND c.PaymentMethodCode=N'CASH' AND NOT EXISTS(SELECT 1 FROM ops.CollectionTransaction r WHERE r.ReversalOfCollectionID=c.CollectionID AND r.StatusCode=N'REVERSED') THEN c.Amount-COALESCE(a.Allocated,0) ELSE CONVERT(decimal(18,2),0) END AS AvailableAmount
 FROM ops.CollectionTransaction c JOIN ops.Shipment s ON s.ShipmentID=c.ShipmentID OUTER APPLY(SELECT SUM(l.AllocatedAmount) AS Allocated FROM ops.CashHandoverLine l JOIN ops.CashHandover h ON h.CashHandoverID=l.CashHandoverID WHERE l.CollectionID=c.CollectionID AND h.StatusCode<>N'REJECTED')a WHERE s.CompanyID=@CompanyID AND s.ShipmentID=@ShipmentID ORDER BY c.CollectionID;
 COMMIT;
 END TRY
 BEGIN CATCH
 IF XACT_STATE()<>0 ROLLBACK;
 THROW;
 END CATCH
END;
GO
CREATE OR ALTER PROCEDURE ops.usp_ApiCashHandover_Create
 @CompanyID bigint,@ActorID bigint,@BranchID bigint,@HolderType nvarchar(20),@HolderID bigint,@RequestID uniqueidentifier,@LinesJson nvarchar(max)
AS
BEGIN
 SET NOCOUNT ON;SET XACT_ABORT ON;
 BEGIN TRY
 IF @HolderType NOT IN(N'COURIER',N'AGENT') OR @HolderID<=0 OR @RequestID IS NULL OR @RequestID='00000000-0000-0000-0000-000000000000' OR ISJSON(@LinesJson)<>1 THROW 59911,'Invalid handover fields.',1;
 DECLARE @lines TABLE(CollectionID bigint,Amount decimal(18,2));
 INSERT @lines SELECT CollectionID,Amount FROM OPENJSON(@LinesJson) WITH(CollectionID bigint '$.CollectionId',Amount decimal(18,2) '$.Amount');
 IF (SELECT COUNT(*) FROM @lines) NOT BETWEEN 1 AND 100 OR EXISTS(SELECT 1 FROM @lines WHERE CollectionID IS NULL OR CollectionID<=0 OR Amount IS NULL OR Amount<=0) OR EXISTS(SELECT CollectionID FROM @lines GROUP BY CollectionID HAVING COUNT(*)>1) THROW 59911,'One to 100 distinct positive collection lines are required.',1;
 BEGIN TRAN;
 IF NOT EXISTS(SELECT 1 FROM core.Company WITH(UPDLOCK,HOLDLOCK) WHERE CompanyID=@CompanyID AND IsActive=1) THROW 59912,'Company is inactive.',1;
 IF NOT EXISTS(SELECT 1 FROM sec.AppUser WHERE UserID=@ActorID AND CompanyID=@CompanyID AND IsActive=1) THROW 59910,'Actor not found.',1;
 DECLARE @canonical nvarchar(max)=(SELECT CollectionID,Amount FROM @lines ORDER BY CollectionID FOR JSON PATH),@hash binary(32),@handover bigint,@oldhash binary(32),@operation nvarchar(30);
 SET @hash=HASHBYTES('SHA2_256',(SELECT @BranchID AS BranchID,@HolderType AS HolderType,@HolderID AS HolderID,JSON_QUERY(@canonical) AS Lines FOR JSON PATH,WITHOUT_ARRAY_WRAPPER));
 SELECT @handover=CashHandoverID,@oldhash=RequestHash,@operation=OperationCode FROM ops.ApiCashRequest WITH(UPDLOCK,HOLDLOCK) WHERE CompanyID=@CompanyID AND RequestID=@RequestID;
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
 DECLARE @total decimal(38,2)=(SELECT SUM(Amount) FROM @lines);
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
 IF @Action=N'SUBMIT' EXEC ops.usp_CashHandover_Submit @CashHandoverID=@CashHandoverID,@ActorUserID=@ActorID;
 ELSE EXEC ops.usp_CashHandover_Confirm @CashHandoverID=@CashHandoverID,@ReceiverUserID=@ActorID,@ConfirmedAmount=@ConfirmedAmount;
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
BEGIN TRAN;
INSERT sec.Permission(PermissionCode,Description) SELECT code,code FROM(VALUES(N'OPS_COLLECTIONS_READ'),(N'OPS_COLLECTIONS_CREATE'),(N'OPS_CASH_HANDOVERS_READ'),(N'OPS_CASH_HANDOVERS_CREATE'),(N'OPS_CASH_HANDOVERS_SUBMIT'),(N'OPS_CASH_HANDOVERS_CONFIRM'))p(code) WHERE NOT EXISTS(SELECT 1 FROM sec.Permission WHERE PermissionCode=p.code);
IF DATABASE_PRINCIPAL_ID(N'logistics_auth_runtime') IS NOT NULL BEGIN
 GRANT SELECT ON OBJECT::ops.CollectionTransaction TO logistics_auth_runtime;
 GRANT SELECT ON OBJECT::ops.CashHandover TO logistics_auth_runtime;
 GRANT SELECT ON OBJECT::ops.CashHandoverLine TO logistics_auth_runtime;
 GRANT EXECUTE ON OBJECT::ops.usp_ApiCollection_Create TO logistics_auth_runtime;
 GRANT EXECUTE ON OBJECT::ops.usp_ApiCollection_Read TO logistics_auth_runtime;
 GRANT EXECUTE ON OBJECT::ops.usp_ApiCashHandover_Create TO logistics_auth_runtime;
 GRANT EXECUTE ON OBJECT::ops.usp_ApiCashHandover_Transition TO logistics_auth_runtime;
 DENY INSERT,UPDATE,DELETE ON OBJECT::ops.CollectionTransaction TO logistics_auth_runtime;
 DENY INSERT,UPDATE,DELETE ON OBJECT::ops.CashHandover TO logistics_auth_runtime;
 DENY INSERT,UPDATE,DELETE ON OBJECT::ops.CashHandoverLine TO logistics_auth_runtime;
 DENY SELECT,INSERT,UPDATE,DELETE ON OBJECT::ops.ApiCashRequest TO logistics_auth_runtime;
END;
COMMIT;




