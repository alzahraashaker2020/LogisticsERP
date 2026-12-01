IF DB_NAME()<>N'LogisticsERP_Test' THROW 61007,'Wrong work upgrade target.',1;
GO
SET ANSI_NULLS ON;SET QUOTED_IDENTIFIER ON;SET NOCOUNT ON;
IF DB_NAME()<>N'LogisticsERP_Test' THROW 60801,'Deploy only to isolated integration database.',1;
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
 IF EXISTS(SELECT 1 FROM @lines l JOIN ops.CollectionTransaction c ON c.CollectionID=l.CollectionID JOIN ops.Shipment s ON s.ShipmentID=c.ShipmentID WHERE s.BranchID<>@BranchID OR NOT EXISTS(SELECT 1 FROM ops.DeliveryAttempt d JOIN ops.Assignment a ON a.AssignmentID=d.AssignmentID AND a.ShipmentID=d.ShipmentID WHERE d.DeliveryAttemptID=c.DeliveryAttemptID AND d.ShipmentID=c.ShipmentID AND d.ResultCode=N'DELIVERED' AND a.ReceiptConfirmedAt IS NOT NULL AND a.AssigneeType=c.CollectedByType AND ((a.AssigneeType=N'COURIER' AND a.CourierID=c.CourierID) OR (a.AssigneeType=N'AGENT' AND a.AgentID=c.AgentID))) OR c.StatusCode<>N'CONFIRMED' OR c.PaymentMethodCode<>N'CASH' OR c.CollectedByType<>@HolderType OR (@HolderType=N'COURIER' AND (c.CourierID IS NULL OR c.CourierID<>@HolderID)) OR (@HolderType=N'AGENT' AND (c.AgentID IS NULL OR c.AgentID<>@HolderID)) OR EXISTS(SELECT 1 FROM ops.CollectionTransaction r WHERE r.ReversalOfCollectionID=c.CollectionID AND r.StatusCode=N'REVERSED')) THROW 59912,'Collection holder, branch or cash status is ineligible.',1;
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
 IF EXISTS(SELECT 1 FROM ops.CashHandoverLine l JOIN ops.CollectionTransaction c ON c.CollectionID=l.CollectionID JOIN ops.Shipment s ON s.ShipmentID=c.ShipmentID WHERE l.CashHandoverID=@CashHandoverID AND (s.CompanyID<>@CompanyID OR s.BranchID<>@branch OR NOT EXISTS(SELECT 1 FROM ops.DeliveryAttempt d JOIN ops.Assignment a ON a.AssignmentID=d.AssignmentID AND a.ShipmentID=d.ShipmentID WHERE d.DeliveryAttemptID=c.DeliveryAttemptID AND d.ShipmentID=c.ShipmentID AND d.ResultCode=N'DELIVERED' AND a.ReceiptConfirmedAt IS NOT NULL AND a.AssigneeType=c.CollectedByType AND ((a.AssigneeType=N'COURIER' AND a.CourierID=c.CourierID) OR (a.AssigneeType=N'AGENT' AND a.AgentID=c.AgentID))) OR NOT EXISTS(SELECT 1 FROM fin.LedgerEntry le WHERE le.SourceEventCode=N'MERCHANT_COD_CONFIRMED' AND le.SourceEventID=c.CollectionID AND le.ShipmentID=c.ShipmentID AND le.CreditAmount=c.Amount AND le.DebitAmount=0 AND le.IsReversed=0))) THROW 59912,'Successful historical delivery collection and COD ledger posting are required.',1;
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
 IF @ResultCode IN(N'DELIVERED',N'CUSTOMER_REFUSED') BEGIN
  EXEC sys.sp_set_session_context @key=N'AppUserID',@value=@ActorID;
  EXEC fin.usp_ApiShippingCharge_Ensure @CompanyID,@ActorID,@ShipmentID,0;
  EXEC sys.sp_set_session_context @key=N'AppUserID',@value=NULL;
 END;
 DECLARE @json nvarchar(max)=(SELECT @assignment AS AssignmentID,@attempt AS DeliveryAttemptID,@number AS AttemptNo,@ResultCode AS ResultCode,@target AS StatusCode,@ScheduledAt AS ScheduledAt FOR JSON PATH,WITHOUT_ARRAY_WRAPPER);
 INSERT admin.AuditLog(CompanyID,UserID,BranchID,EntityType,EntityID,ActionCode,NewValueJson) VALUES(@CompanyID,@ActorID,@branch,N'ops.Shipment',CONVERT(nvarchar(100),@ShipmentID),CASE WHEN @ResultCode IS NULL THEN N'OUT_FOR_DELIVERY' ELSE N'DELIVERY_ATTEMPT' END,@json);
 COMMIT;
 SELECT @attempt AS AttemptID,@number AS AttemptNo,@target AS StatusCode,RowVersion FROM ops.Shipment WHERE ShipmentID=@ShipmentID;
 END TRY
 BEGIN CATCH
 IF XACT_STATE()<>0 ROLLBACK;
 EXEC sys.sp_set_session_context @key=N'AppUserID',@value=NULL;
 THROW;
 END CATCH
END;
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
 IF @status NOT IN(N'CREATED',N'MISSING_FROM_MERCHANT') OR @location<>N'MERCHANT' OR @received IS NOT NULL OR @warehouse IS NOT NULL OR EXISTS(SELECT 1 FROM ops.Assignment WHERE ShipmentID=@ShipmentID) OR EXISTS(SELECT 1 FROM ops.CollectionTransaction WHERE ShipmentID=@ShipmentID) OR EXISTS(SELECT 1 FROM fin.ApiShippingCharge WHERE ShipmentID=@ShipmentID) OR EXISTS(SELECT 1 FROM ops.CustodyHistory WHERE ShipmentID=@ShipmentID AND HolderType<>N'MERCHANT') THROW 60502,'Shipment cancellation is limited to shipments not yet physically received.',1;
 IF NOT EXISTS(SELECT 1 FROM ops.CustodyHistory WHERE ShipmentID=@ShipmentID AND HolderType=N'MERCHANT' AND ToAt IS NULL) THROW 60502,'Merchant custody is inconsistent.',1;
 IF NOT EXISTS(SELECT 1 FROM fin.FinancialSnapshot WHERE ShipmentID=@ShipmentID AND CollectedAmount=0 AND ApprovedAt IS NULL AND CourierPriceID IS NULL AND AgentPriceID IS NULL AND CourierCost=0 AND AgentCost=0) OR EXISTS(SELECT 1 FROM fin.LedgerEntry WHERE ShipmentID=@ShipmentID) THROW 60502,'Cancellation financial state requires reconciliation.',1;
 IF NOT EXISTS(SELECT 1 FROM ref.ShipmentStatus WHERE StatusCode=N'CANCELLED' AND IsActive=1) THROW 60502,'Cancelled status unavailable.',1;
 UPDATE ops.Shipment SET CurrentStatusCode=N'CANCELLED' WHERE ShipmentID=@ShipmentID;
 INSERT ops.ShipmentStatusHistory(ShipmentID,FromStatusCode,ToStatusCode,ChangedByUserID,BranchID,Notes) VALUES(@ShipmentID,@status,N'CANCELLED',@ActorID,@branch,@Reason);
 END ELSE IF @Action=N'CONTACT' BEGIN
 IF @status NOT IN(N'CREATED',N'MISSING_FROM_MERCHANT',N'RECEIVED_FROM_MERCHANT',N'SORTED',N'ASSIGNED_TO_COURIER',N'ASSIGNED_TO_AGENT',N'RECEIVED_BY_COURIER',N'RECEIVED_BY_AGENT') OR EXISTS(SELECT 1 FROM ops.PostDeliveryReturn WHERE ShipmentID=@ShipmentID AND StatusCode NOT IN(N'REJECTED',N'CANCELLED')) THROW 60502,'Contact cannot change during departure, delivery or a return.',1;
 IF NULLIF(LTRIM(RTRIM(@CustomerName)),N'') IS NULL OR NULLIF(LTRIM(RTRIM(@CustomerMobile)),N'') IS NULL OR NULLIF(LTRIM(RTRIM(@CustomerAddress)),N'') IS NULL THROW 60501,'Customer contact fields required.',1;
 UPDATE ops.Shipment SET CustomerName=@CustomerName,CustomerMobile=@CustomerMobile,CustomerAddress=@CustomerAddress WHERE ShipmentID=@ShipmentID;
 END ELSE THROW 60501,'Unknown operation.',1;
 SELECT @version=RowVersion,@json=(SELECT ShipmentID AS id,CurrentStatusCode AS status,CurrentLocationType AS location,CustomerName AS customerName,CustomerMobile AS customerMobile,CustomerAddress AS customerAddress FOR JSON PATH,WITHOUT_ARRAY_WRAPPER) FROM ops.Shipment WHERE ShipmentID=@ShipmentID;
 INSERT admin.AuditLog(CompanyID,UserID,BranchID,EntityType,EntityID,ActionCode,OldValueJson,NewValueJson) VALUES(@CompanyID,@ActorID,@branch,N'ops.Shipment',CONVERT(nvarchar(100),@ShipmentID),@Action,@old,(SELECT JSON_QUERY(@json) AS shipment,@Reason AS reason FOR JSON PATH,WITHOUT_ARRAY_WRAPPER));
 COMMIT;SELECT @json AS Json,@version AS RowVersion;
 END TRY BEGIN CATCH IF XACT_STATE()<>0 ROLLBACK;THROW;END CATCH
END;
GO
CREATE OR ALTER VIEW ops.vw_ApiFinanceAvailable AS
 SELECT e.FinancialAccountID,N'COD' AS SourceType,e.EligibilityAllocationID AS SourceID,l.LedgerEntryID,c.ShipmentID,
 CAST(e.EligibleAmount-e.ReservedAmount-e.SettledAmount AS decimal(18,2)) AS AvailableAmount,h.ConfirmedAt AS EligibleAt
 FROM fin.SettlementEligibilityAllocation e JOIN ops.CollectionTransaction c ON c.CollectionID=e.CollectionID
 JOIN ops.CashHandoverLine hl ON hl.CashHandoverLineID=e.CashHandoverLineID AND hl.CollectionID=c.CollectionID
 JOIN ops.CashHandover h ON h.CashHandoverID=hl.CashHandoverID
 JOIN ops.Shipment sh ON sh.ShipmentID=c.ShipmentID
 JOIN fin.FinancialAccount a ON a.FinancialAccountID=e.FinancialAccountID AND a.CompanyID=sh.CompanyID AND a.MerchantID=sh.MerchantID AND a.AccountTypeCode=N'MERCHANT_PAYABLE'
 JOIN fin.LedgerEntry l ON l.FinancialAccountID=a.FinancialAccountID AND l.SourceEventCode=N'MERCHANT_COD_CONFIRMED' AND l.SourceEventID=c.CollectionID AND l.IsReversed=0 AND l.CreditAmount=c.Amount AND l.DebitAmount=0
 WHERE c.StatusCode=N'CONFIRMED' AND c.PaymentMethodCode=N'CASH' AND h.StatusCode=N'CONFIRMED' AND (sh.CurrentStatusCode=N'DELIVERED' OR (sh.CurrentStatusCode=N'RETURNED_TO_MERCHANT' AND EXISTS(SELECT 1 FROM ops.CustomerRefund rf WHERE rf.ShipmentID=sh.ShipmentID))) AND NOT EXISTS(SELECT 1 FROM ops.PostDeliveryReturn pr WHERE pr.ShipmentID=sh.ShipmentID AND pr.StatusCode NOT IN(N'REJECTED',N'CLOSED',N'CANCELLED')) AND e.EligibleAmount-e.ReservedAmount-e.SettledAmount>0
 AND NOT EXISTS(SELECT 1 FROM ops.CollectionTransaction rev WHERE rev.ReversalOfCollectionID=c.CollectionID AND rev.StatusCode=N'REVERSED')
 UNION ALL
 SELECT a.FinancialAccountID,N'SHIPPING_FEE',r.ShippingFeeRecoveryID,l.LedgerEntryID,r.ShipmentID,
 CAST(r.FeeDue-r.FeeReserved-r.FeeRecovered AS decimal(18,2)),q.FinalizedAt
 FROM fin.ShippingFeeRecovery r JOIN ops.Shipment sh ON sh.ShipmentID=r.ShipmentID
 JOIN fin.ApiShippingCharge q ON q.ShipmentID=sh.ShipmentID AND q.MerchantCharged=r.FeeDue AND q.FinalizedAt IS NOT NULL
 JOIN fin.FinancialAccount a ON a.CompanyID=sh.CompanyID AND a.MerchantID=sh.MerchantID AND a.AccountTypeCode=N'MERCHANT_PAYABLE'
 JOIN fin.LedgerEntry l ON l.FinancialAccountID=a.FinancialAccountID AND l.ShipmentID=sh.ShipmentID AND l.SourceEventCode=N'REFUSED_RETURN_SHIPPING_FEE' AND l.SourceEventID=sh.ShipmentID AND l.DebitAmount=r.FeeDue AND l.CreditAmount=0 AND l.IsReversed=0
 WHERE sh.CurrentStatusCode=N'RETURNED_TO_MERCHANT' AND r.FeeDue-r.FeeReserved-r.FeeRecovered>0
 UNION ALL
 SELECT l.FinancialAccountID,N'HOLDER',l.LedgerEntryID,l.LedgerEntryID,l.ShipmentID,
 CAST(l.CreditAmount-COALESCE(used.Amount,0) AS decimal(18,2)),CASE WHEN q.FeeDue=0 THEN l.PostedAt WHEN COALESCE(cash.Amount,0)>=q.FeeDue AND cash.ConfirmedAt IS NOT NULL THEN cash.ConfirmedAt WHEN cash.ConfirmedAt>q.FinalizedAt THEN cash.ConfirmedAt ELSE q.FinalizedAt END
 FROM fin.LedgerEntry l JOIN fin.FinancialAccount a ON a.FinancialAccountID=l.FinancialAccountID AND a.AccountTypeCode IN(N'COURIER_PAYABLE',N'AGENT_PAYABLE')
 JOIN fin.ApiShippingCharge q ON q.ShipmentID=l.ShipmentID AND q.CompanyID=a.CompanyID AND q.HolderShare=l.CreditAmount AND ((a.PartyType=N'COURIER' AND q.HolderType=N'COURIER' AND a.CourierID=q.CourierID) OR (a.PartyType=N'AGENT' AND q.HolderType=N'AGENT' AND a.AgentID=q.AgentID))
 OUTER APPLY(SELECT SUM(sl.Amount) AS Amount FROM fin.SettlementLine sl JOIN fin.Settlement s ON s.SettlementID=sl.SettlementID WHERE sl.LedgerEntryID=l.LedgerEntryID AND s.StatusCode<>N'CLOSED')used
 OUTER APPLY(SELECT SUM(fl.AllocatedAmount) AS Amount,MAX(h.ConfirmedAt) AS ConfirmedAt FROM ops.ShippingFeeCollection fc JOIN ops.CashHandoverShippingFeeLine fl ON fl.ShippingFeeCollectionID=fc.ShippingFeeCollectionID JOIN ops.CashHandover h ON h.CashHandoverID=fl.CashHandoverID WHERE fc.ShipmentID=q.ShipmentID AND h.CompanyID=q.CompanyID AND h.StatusCode=N'CONFIRMED')cash
 WHERE l.SourceEventCode=N'SHIPPING_SERVICE_EARNED' AND l.IsReversed=0 AND l.DebitAmount=0 AND l.CreditAmount-COALESCE(used.Amount,0)>0 AND (q.FeeDue=0 OR q.FinalizedAt IS NOT NULL OR cash.ConfirmedAt IS NOT NULL) AND COALESCE(cash.Amount,0)+CASE WHEN q.FinalizedAt IS NOT NULL THEN q.MerchantCharged ELSE 0 END>=q.FeeDue UNION ALL
 SELECT r.FinancialAccountID,N'CUSTOMER_REFUND',r.CustomerRefundID,l.LedgerEntryID,f.ShipmentID,r.Amount-r.CoveredAmount-r.ReservedAmount-r.RecoveredAmount,f.RefundedAt FROM fin.ApiCustomerRefundRecovery r JOIN ops.CustomerRefund f ON f.CustomerRefundID=r.CustomerRefundID JOIN fin.LedgerEntry l ON l.FinancialAccountID=r.FinancialAccountID AND l.SourceEventCode=N'POST_DELIVERY_CUSTOMER_REFUND' AND l.SourceEventID=r.CustomerRefundID AND l.IsReversed=0 WHERE r.Amount-r.CoveredAmount-r.ReservedAmount-r.RecoveredAmount>0;
GO
CREATE OR ALTER PROCEDURE ops.usp_ApiFinancialReport
 @CompanyID bigint,@Report nvarchar(20),@AccountID bigint=NULL,@From date=NULL,@To date=NULL,@Page int=1,@PageSize int=25
AS
BEGIN
 SET NOCOUNT ON;SET XACT_ABORT ON;
 BEGIN TRY BEGIN TRAN;
 DECLARE @company bigint,@json nvarchar(max),@offset bigint=(CONVERT(bigint,@Page)-1)*@PageSize;
 SELECT @company=CompanyID FROM core.Company WITH(UPDLOCK,HOLDLOCK) WHERE CompanyID=@CompanyID;
 DECLARE @end datetime2(0)=DATEADD(day,1,CONVERT(datetime2(0),@To));
 IF @Report=N'statement' BEGIN
 IF NOT EXISTS(SELECT 1 FROM fin.FinancialAccount WHERE CompanyID=@CompanyID AND FinancialAccountID=@AccountID AND AccountTypeCode IN(N'MERCHANT_PAYABLE',N'COURIER_PAYABLE',N'AGENT_PAYABLE')) BEGIN COMMIT;RETURN;END;
 DECLARE @opening decimal(38,2)=(SELECT COALESCE(SUM(CreditAmount-DebitAmount),0) FROM fin.LedgerEntry WHERE FinancialAccountID=@AccountID AND PostedAt<@From),@credits decimal(38,2),@debits decimal(38,2),@count bigint;
 SELECT @credits=COALESCE(SUM(CreditAmount),0),@debits=COALESCE(SUM(DebitAmount),0),@count=COUNT_BIG(*) FROM fin.LedgerEntry WHERE FinancialAccountID=@AccountID AND PostedAt>=@From AND PostedAt<@end;
 ;WITH movements AS(SELECT *,@opening+SUM(CreditAmount-DebitAmount) OVER(ORDER BY PostedAt,LedgerEntryID ROWS UNBOUNDED PRECEDING) AS RunningBalance FROM fin.LedgerEntry WHERE FinancialAccountID=@AccountID AND PostedAt>=@From AND PostedAt<@end)
 SELECT @json=(SELECT @AccountID AS accountId,@From AS [from],@To AS [to],N'UTC' AS timeZone,@opening AS openingBalance,@credits AS credits,@debits AS debits,@opening+@credits-@debits AS closingBalance,@count AS totalCount,@Page AS page,@PageSize AS pageSize,
 JSON_QUERY(COALESCE((SELECT LedgerEntryID AS id,ShipmentID AS shipmentId,EntryTypeCode AS type,DebitAmount AS debit,CreditAmount AS credit,PostedAt AS postedAt,PostedByUserID AS actorId,SourceEventCode AS sourceEvent,SourceEventID AS sourceId,IsReversed AS isReversed,ReversalOfLedgerEntryID AS reversalOfLedgerEntryId,RunningBalance AS runningBalance FROM movements ORDER BY PostedAt,LedgerEntryID OFFSET @offset ROWS FETCH NEXT @PageSize ROWS ONLY FOR JSON PATH),N'[]')) AS items FOR JSON PATH,WITHOUT_ARRAY_WRAPPER);
 END ELSE IF @Report=N'cash' BEGIN
 DECLARE @goods decimal(38,2),@fees decimal(38,2),@goodsReceived decimal(38,2),@feesReceived decimal(38,2),@goodsOpen decimal(38,2),@feesOpen decimal(38,2),@cashPaid decimal(38,2),@bankPaid decimal(38,2);
 SELECT @goods=COALESCE(SUM(c.Amount),0) FROM ops.CollectionTransaction c JOIN ops.Shipment s ON s.ShipmentID=c.ShipmentID WHERE s.CompanyID=@CompanyID AND c.StatusCode=N'CONFIRMED' AND c.PaymentMethodCode=N'CASH' AND c.ReversalOfCollectionID IS NULL AND c.CollectionAt>=@From AND c.CollectionAt<@end;
 SELECT @fees=COALESCE(SUM(Amount),0) FROM ops.ShippingFeeCollection WHERE CompanyID=@CompanyID AND CollectionAt>=@From AND CollectionAt<@end;
 SELECT @goodsReceived=COALESCE(SUM(l.AllocatedAmount),0) FROM ops.CashHandoverLine l JOIN ops.CashHandover h ON h.CashHandoverID=l.CashHandoverID WHERE h.CompanyID=@CompanyID AND h.StatusCode=N'CONFIRMED' AND h.ConfirmedAt>=@From AND h.ConfirmedAt<@end;
 SELECT @feesReceived=COALESCE(SUM(l.AllocatedAmount),0) FROM ops.CashHandoverShippingFeeLine l JOIN ops.CashHandover h ON h.CashHandoverID=l.CashHandoverID WHERE h.CompanyID=@CompanyID AND h.StatusCode=N'CONFIRMED' AND h.ConfirmedAt>=@From AND h.ConfirmedAt<@end;
 SELECT @goodsOpen=COALESCE(SUM(c.Amount-COALESCE(paid.Amount,0)),0) FROM ops.CollectionTransaction c JOIN ops.Shipment s ON s.ShipmentID=c.ShipmentID OUTER APPLY(SELECT SUM(l.AllocatedAmount) AS Amount FROM ops.CashHandoverLine l JOIN ops.CashHandover h ON h.CashHandoverID=l.CashHandoverID WHERE l.CollectionID=c.CollectionID AND h.StatusCode=N'CONFIRMED' AND h.CompanyID=@CompanyID)paid WHERE s.CompanyID=@CompanyID AND c.StatusCode=N'CONFIRMED' AND c.PaymentMethodCode=N'CASH' AND c.ReversalOfCollectionID IS NULL;
 SELECT @feesOpen=COALESCE(SUM(c.Amount-COALESCE(paid.Amount,0)),0) FROM ops.ShippingFeeCollection c OUTER APPLY(SELECT SUM(l.AllocatedAmount) AS Amount FROM ops.CashHandoverShippingFeeLine l JOIN ops.CashHandover h ON h.CashHandoverID=l.CashHandoverID WHERE l.ShippingFeeCollectionID=c.ShippingFeeCollectionID AND h.StatusCode=N'CONFIRMED' AND h.CompanyID=@CompanyID)paid WHERE c.CompanyID=@CompanyID;
 SELECT @cashPaid=COALESCE(SUM(CASE WHEN p.PaymentMethodCode=N'CASH' THEN l.DebitAmount-l.CreditAmount ELSE 0 END),0),@bankPaid=COALESCE(SUM(CASE WHEN p.PaymentMethodCode=N'BANK_TRANSFER' THEN l.DebitAmount-l.CreditAmount ELSE 0 END),0) FROM fin.LedgerEntry l JOIN fin.FinancialAccount a ON a.FinancialAccountID=l.FinancialAccountID JOIN fin.Payment p ON p.PaymentID=l.ReferenceID AND p.FinancialAccountID=a.FinancialAccountID WHERE a.CompanyID=@CompanyID AND l.ReferenceType=N'PAYMENT' AND l.EntryTypeCode IN(N'PAYMENT',N'REVERSAL') AND l.PostedAt>=@From AND l.PostedAt<@end;
 DECLARE @cashRefund decimal(18,2),@bankRefund decimal(18,2);SELECT @cashRefund=COALESCE(SUM(CASE WHEN Method=N'CASH' THEN Amount ELSE 0 END),0),@bankRefund=COALESCE(SUM(CASE WHEN Method=N'BANK_TRANSFER' THEN Amount ELSE 0 END),0) FROM ops.CustomerRefund WHERE CompanyID=@CompanyID AND RefundedAt>=@From AND RefundedAt<@end;
 SELECT @json=(SELECT @cashRefund AS cashCustomerRefunds,@bankRefund AS bankCustomerRefunds,@From AS [from],@To AS [to],N'UTC' AS timeZone,SYSUTCDATETIME() AS generatedAt,@goods AS goodsCollected,@fees AS shippingFeesCollected,@goodsReceived AS goodsHandedOver,@feesReceived AS shippingFeesHandedOver,@cashPaid AS netCashPayments,@bankPaid AS netBankPayments,@goodsReceived+@feesReceived-@cashPaid-@cashRefund AS recordedCashMovement,@goodsOpen AS currentUnhandedGoods,@feesOpen AS currentUnhandedShipping,
 (SELECT COALESCE(SUM(ExpectedAmount),0) FROM ops.CashHandover WHERE CompanyID=@CompanyID AND StatusCode IN(N'DRAFT',N'SUBMITTED')) AS currentPendingHandoverAmount FOR JSON PATH,WITHOUT_ARRAY_WRAPPER);
 END ELSE IF @Report=N'reconciliation' BEGIN
 DECLARE @issues TABLE(Code nvarchar(60),EntityType nvarchar(60),EntityID bigint,Expected decimal(38,2),Actual decimal(38,2),Explanation nvarchar(300));
 DECLARE @shipments TABLE(ID bigint PRIMARY KEY);
 INSERT @shipments SELECT DISTINCT s.ShipmentID FROM ops.Shipment s JOIN ops.ApiCashRequest k ON k.CompanyID=s.CompanyID JOIN ops.CollectionTransaction c ON c.CollectionID=k.CollectionID AND c.ShipmentID=s.ShipmentID WHERE s.CompanyID=@CompanyID AND k.OperationCode=N'COLLECTION';
 INSERT @issues SELECT N'COD_SNAPSHOT',N'Shipment',s.ID,COALESCE(c.Amount,0),f.CollectedAmount,N'Snapshot goods total differs from confirmed goods collections.' FROM @shipments s JOIN fin.FinancialSnapshot f ON f.ShipmentID=s.ID OUTER APPLY(SELECT SUM(Amount) AS Amount FROM ops.CollectionTransaction WHERE ShipmentID=s.ID AND StatusCode=N'CONFIRMED' AND ReversalOfCollectionID IS NULL)c WHERE f.CollectedAmount<>COALESCE(c.Amount,0);
 INSERT @issues SELECT N'COD_LEDGER',N'Collection',c.CollectionID,c.Amount,COALESCE(l.Amount,0),N'Merchant entitlement ledger differs from confirmed COD collection.' FROM ops.ApiCashRequest k JOIN ops.CollectionTransaction c ON c.CollectionID=k.CollectionID JOIN ops.Shipment s ON s.ShipmentID=c.ShipmentID LEFT JOIN fin.FinancialAccount a ON a.CompanyID=s.CompanyID AND a.MerchantID=s.MerchantID AND a.AccountTypeCode=N'MERCHANT_PAYABLE' OUTER APPLY(SELECT SUM(CreditAmount-DebitAmount) AS Amount FROM fin.LedgerEntry WHERE FinancialAccountID=a.FinancialAccountID AND SourceEventCode=N'MERCHANT_COD_CONFIRMED' AND SourceEventID=c.CollectionID AND IsReversed=0)l WHERE k.CompanyID=@CompanyID AND c.StatusCode=N'CONFIRMED' AND c.ReversalOfCollectionID IS NULL AND COALESCE(l.Amount,0)<>c.Amount;
 INSERT @issues SELECT N'SHIPPING_CUSTOMER_CASH',N'Shipment',q.ShipmentID,COALESCE(c.Amount,0),q.CustomerCollected,N'Shipping charge cash total differs from shipping fee collections.' FROM fin.ApiShippingCharge q OUTER APPLY(SELECT SUM(Amount) AS Amount FROM ops.ShippingFeeCollection WHERE ShipmentID=q.ShipmentID AND CompanyID=@CompanyID)c WHERE q.CompanyID=@CompanyID AND q.CustomerCollected<>COALESCE(c.Amount,0);
 INSERT @issues SELECT N'SHIPPING_MERCHANT_CHARGE',N'Shipment',q.ShipmentID,q.MerchantCharged,COALESCE(l.Amount,0),N'Return fee charged to merchant differs from the financial ledger.' FROM fin.ApiShippingCharge q JOIN ops.Shipment s ON s.ShipmentID=q.ShipmentID LEFT JOIN fin.FinancialAccount a ON a.CompanyID=s.CompanyID AND a.MerchantID=s.MerchantID AND a.AccountTypeCode=N'MERCHANT_PAYABLE' OUTER APPLY(SELECT SUM(DebitAmount-CreditAmount) AS Amount FROM fin.LedgerEntry WHERE FinancialAccountID=a.FinancialAccountID AND SourceEventCode=N'REFUSED_RETURN_SHIPPING_FEE' AND SourceEventID=q.ShipmentID AND IsReversed=0)l WHERE q.CompanyID=@CompanyID AND q.MerchantCharged<>COALESCE(l.Amount,0);
 -- Start from managed service events as well as charges so an absent charge
 -- cannot disappear from reconciliation merely because its entire row is missing.
 INSERT @issues SELECT N'SHIPPING_CHARGE_MISSING',N'Shipment',s.ShipmentID,1,0,N'A completed delivery/refusal service is missing its shipping charge and entitlement.'
 FROM ops.Shipment s JOIN ops.Assignment a ON a.ShipmentID=s.ShipmentID
 JOIN ops.ApiAssignmentPricing p ON p.AssignmentID=a.AssignmentID
 WHERE s.CompanyID=@CompanyID AND EXISTS(SELECT 1 FROM ops.DeliveryAttempt d WHERE d.ShipmentID=s.ShipmentID AND d.AssignmentID=a.AssignmentID AND d.ResultCode IN(N'DELIVERED',N'CUSTOMER_REFUSED'))
 AND NOT EXISTS(SELECT 1 FROM fin.ApiShippingCharge q WHERE q.ShipmentID=s.ShipmentID);
 INSERT @issues SELECT N'HOLDER_ENTITLEMENT',N'Shipment',q.ShipmentID,q.HolderShare,COALESCE(l.Amount,0),N'Fixed regional holder entitlement differs from the ledger.' FROM fin.ApiShippingCharge q LEFT JOIN fin.FinancialAccount a ON a.CompanyID=q.CompanyID AND ((a.AccountTypeCode=N'COURIER_PAYABLE' AND a.CourierID=q.CourierID) OR (a.AccountTypeCode=N'AGENT_PAYABLE' AND a.AgentID=q.AgentID)) OUTER APPLY(SELECT SUM(CreditAmount-DebitAmount) AS Amount FROM fin.LedgerEntry WHERE FinancialAccountID=a.FinancialAccountID AND SourceEventCode=N'SHIPPING_SERVICE_EARNED' AND SourceEventID=q.ShipmentID AND IsReversed=0)l WHERE q.CompanyID=@CompanyID AND q.HolderShare<>COALESCE(l.Amount,0);
 INSERT @issues SELECT N'HANDOVER_TOTAL',N'CashHandover',h.CashHandoverID,COALESCE(c.Amount,0)+COALESCE(f.Amount,0),h.ExpectedAmount,N'Handover expected total differs from goods plus shipping allocations.' FROM ops.ApiCashRequest k JOIN ops.CashHandover h ON h.CashHandoverID=k.CashHandoverID OUTER APPLY(SELECT SUM(AllocatedAmount) AS Amount FROM ops.CashHandoverLine WHERE CashHandoverID=h.CashHandoverID)c OUTER APPLY(SELECT SUM(AllocatedAmount) AS Amount FROM ops.CashHandoverShippingFeeLine WHERE CashHandoverID=h.CashHandoverID)f WHERE k.CompanyID=@CompanyID AND h.ExpectedAmount<>COALESCE(c.Amount,0)+COALESCE(f.Amount,0);
 INSERT @issues SELECT N'HANDOVER_CONFIRMED',N'CashHandover',h.CashHandoverID,h.ExpectedAmount,COALESCE(h.ConfirmedAmount,0),N'Confirmed cash differs from expected handover amount.' FROM ops.ApiCashRequest k JOIN ops.CashHandover h ON h.CashHandoverID=k.CashHandoverID WHERE k.CompanyID=@CompanyID AND h.StatusCode=N'CONFIRMED' AND (h.ConfirmedAmount IS NULL OR h.ConfirmedAmount<>h.ExpectedAmount);
 INSERT @issues SELECT N'COD_RESERVED',N'Eligibility',e.EligibilityAllocationID,COALESCE(r.Amount,0),e.ReservedAmount,N'COD reserved balance differs from live source reservations.' FROM fin.SettlementEligibilityAllocation e JOIN fin.FinancialAccount a ON a.FinancialAccountID=e.FinancialAccountID OUTER APPLY(SELECT SUM(Amount) AS Amount FROM fin.SettlementSourceReservation WHERE EligibilityAllocationID=e.EligibilityAllocationID AND ReservationStatus=N'RESERVED')r WHERE a.CompanyID=@CompanyID AND e.ReservedAmount<>COALESCE(r.Amount,0);
 INSERT @issues SELECT N'COD_SETTLED',N'Eligibility',e.EligibilityAllocationID,COALESCE(r.Amount,0),e.SettledAmount,N'COD consumed balance differs from finalised reservations.' FROM fin.SettlementEligibilityAllocation e JOIN fin.FinancialAccount a ON a.FinancialAccountID=e.FinancialAccountID OUTER APPLY(SELECT SUM(Amount) AS Amount FROM fin.SettlementSourceReservation WHERE EligibilityAllocationID=e.EligibilityAllocationID AND ReservationStatus=N'FINALISED')r WHERE a.CompanyID=@CompanyID AND e.SettledAmount<>COALESCE(r.Amount,0);
 INSERT @issues SELECT N'SHIPPING_RESERVED',N'ShippingFeeRecovery',f.ShippingFeeRecoveryID,COALESCE(r.Amount,0),f.FeeReserved,N'Shipping fee reserved balance differs from reservations.' FROM fin.ShippingFeeRecovery f JOIN ops.Shipment s ON s.ShipmentID=f.ShipmentID OUTER APPLY(SELECT SUM(Amount) AS Amount FROM fin.SettlementSourceReservation WHERE ShippingFeeRecoveryID=f.ShippingFeeRecoveryID AND ReservationStatus=N'RESERVED')r WHERE s.CompanyID=@CompanyID AND f.FeeReserved<>COALESCE(r.Amount,0);
 INSERT @issues SELECT N'SHIPPING_RECOVERED',N'ShippingFeeRecovery',f.ShippingFeeRecoveryID,COALESCE(r.Amount,0),f.FeeRecovered,N'Shipping fee recovered balance differs from finalised reservations.' FROM fin.ShippingFeeRecovery f JOIN ops.Shipment s ON s.ShipmentID=f.ShipmentID OUTER APPLY(SELECT SUM(Amount) AS Amount FROM fin.SettlementSourceReservation WHERE ShippingFeeRecoveryID=f.ShippingFeeRecoveryID AND ReservationStatus=N'FINALISED')r WHERE s.CompanyID=@CompanyID AND f.FeeRecovered<>COALESCE(r.Amount,0);
 INSERT @issues SELECT N'SETTLEMENT_GROSS',N'Settlement',s.SettlementID,COALESCE(l.Gross,0),s.GrossAmount,N'Settlement gross differs from income lines.' FROM fin.ApiFinanceRequest k JOIN fin.Settlement s ON s.SettlementID=k.EntityID OUTER APPLY(SELECT SUM(CASE WHEN LineTypeCode NOT IN(N'SHIPPING_FEE',N'CUSTOMER_REFUND') THEN Amount ELSE 0 END) AS Gross FROM fin.SettlementLine WHERE SettlementID=s.SettlementID)l WHERE k.CompanyID=@CompanyID AND k.Operation=N'settlements' AND s.GrossAmount<>COALESCE(l.Gross,0);
 INSERT @issues SELECT N'SETTLEMENT_NET',N'Settlement',s.SettlementID,s.GrossAmount-COALESCE(l.Fee,0),s.NetAmount,N'Settlement net differs from gross less shipping deduction.' FROM fin.ApiFinanceRequest k JOIN fin.Settlement s ON s.SettlementID=k.EntityID OUTER APPLY(SELECT SUM(Amount) AS Fee FROM fin.SettlementLine WHERE SettlementID=s.SettlementID AND LineTypeCode IN(N'SHIPPING_FEE',N'CUSTOMER_REFUND'))l WHERE k.CompanyID=@CompanyID AND k.Operation=N'settlements' AND (s.NetAmount<>s.GrossAmount-COALESCE(l.Fee,0) OR s.AdjustmentAmount<>-COALESCE(l.Fee,0));
 INSERT @issues SELECT N'PAYMENT_ALLOCATIONS',N'Payment',p.PaymentID,p.Amount,COALESCE(l.Amount,0),N'Payment is not fully allocated to settlements.' FROM fin.ApiFinanceRequest k JOIN fin.Payment p ON p.PaymentID=k.EntityID OUTER APPLY(SELECT SUM(Amount) AS Amount FROM fin.PaymentAllocation WHERE PaymentID=p.PaymentID AND ReversalOfPaymentAllocationID IS NULL)l WHERE k.CompanyID=@CompanyID AND k.Operation=N'payments' AND p.Amount<>COALESCE(l.Amount,0);
 INSERT @issues SELECT N'PAYMENT_LEDGER',N'Payment',p.PaymentID,p.Amount,COALESCE(l.Amount,0),N'Confirmed payment debit differs from the payment amount.' FROM fin.ApiFinanceRequest k JOIN fin.Payment p ON p.PaymentID=k.EntityID OUTER APPLY(SELECT SUM(DebitAmount-CreditAmount) AS Amount FROM fin.LedgerEntry WHERE FinancialAccountID=p.FinancialAccountID AND ReferenceType=N'PAYMENT' AND ReferenceID=p.PaymentID AND EntryTypeCode=N'PAYMENT' AND IsReversed=0)l WHERE k.CompanyID=@CompanyID AND k.Operation=N'payments' AND p.StatusCode=N'CONFIRMED' AND p.Amount<>COALESCE(l.Amount,0);
 INSERT @issues SELECT N'PAYMENT_REVERSAL',N'Payment',p.PaymentID,p.Amount,COALESCE(l.Amount,0),N'Reversed payment is missing or mismatches its compensating credit.' FROM fin.ApiFinanceRequest k JOIN fin.Payment p ON p.PaymentID=k.EntityID OUTER APPLY(SELECT SUM(le.CreditAmount-le.DebitAmount) AS Amount FROM fin.Payment rev JOIN fin.LedgerEntry le ON le.ReferenceID=rev.PaymentID AND le.ReferenceType=N'PAYMENT' AND le.EntryTypeCode=N'REVERSAL' AND le.FinancialAccountID=p.FinancialAccountID WHERE rev.ReversalOfPaymentID=p.PaymentID AND rev.StatusCode=N'REVERSED' AND le.IsReversed=0)l WHERE k.CompanyID=@CompanyID AND k.Operation=N'payments' AND p.StatusCode=N'REVERSED' AND p.Amount<>COALESCE(l.Amount,0);
 INSERT @issues SELECT N'SHIPPING_FROZEN_PRICE',N'Shipment',q.ShipmentID,f.AppliedShippingFee,q.FeeDue,N'Shipping charge differs from the price frozen when the shipment was created.' FROM fin.ApiShippingCharge q JOIN fin.FinancialSnapshot f ON f.ShipmentID=q.ShipmentID WHERE q.CompanyID=@CompanyID AND q.FeeDue<>f.AppliedShippingFee;
 INSERT @issues SELECT N'HOLDER_FROZEN_COST',N'Shipment',q.ShipmentID,CASE WHEN q.HolderType=N'COURIER' THEN f.CourierCost ELSE f.AgentCost END,q.HolderShare,N'Holder entitlement differs from the regional cost frozen at assignment.' FROM fin.ApiShippingCharge q JOIN fin.FinancialSnapshot f ON f.ShipmentID=q.ShipmentID WHERE q.CompanyID=@CompanyID AND q.HolderShare<>CASE WHEN q.HolderType=N'COURIER' THEN f.CourierCost ELSE f.AgentCost END;
 INSERT @issues SELECT N'SHIPPING_RECOVERY_DUE',N'Shipment',q.ShipmentID,q.MerchantCharged,COALESCE(f.FeeDue,0),N'Merchant shipping charge differs from its fee recovery record.' FROM fin.ApiShippingCharge q LEFT JOIN fin.ShippingFeeRecovery f ON f.ShipmentID=q.ShipmentID WHERE q.CompanyID=@CompanyID AND q.MerchantCharged<>COALESCE(f.FeeDue,0);
 INSERT @issues SELECT N'COD_ELIGIBILITY',N'Eligibility',e.EligibilityAllocationID,l.AllocatedAmount,e.EligibleAmount,N'Settlement eligibility differs from confirmed goods handover allocation.' FROM fin.SettlementEligibilityAllocation e JOIN fin.FinancialAccount a ON a.FinancialAccountID=e.FinancialAccountID JOIN ops.CashHandoverLine l ON l.CashHandoverLineID=e.CashHandoverLineID JOIN ops.CashHandover h ON h.CashHandoverID=l.CashHandoverID WHERE a.CompanyID=@CompanyID AND (h.StatusCode<>N'CONFIRMED' OR l.CollectionID<>e.CollectionID OR e.EligibleAmount<>l.AllocatedAmount OR h.CompanyID<>a.CompanyID);
 INSERT @issues SELECT N'SETTLEMENT_SOURCES',N'Settlement',s.SettlementID,s.GrossAmount,COALESCE(r.Amount,0),N'Merchant settlement gross differs from its COD source reservations.' FROM fin.ApiFinanceRequest k JOIN fin.Settlement s ON s.SettlementID=k.EntityID JOIN fin.FinancialAccount a ON a.FinancialAccountID=s.FinancialAccountID OUTER APPLY(SELECT SUM(Amount) AS Amount FROM fin.SettlementSourceReservation WHERE SettlementID=s.SettlementID AND EligibilityAllocationID IS NOT NULL)r WHERE k.CompanyID=@CompanyID AND k.Operation=N'settlements' AND a.AccountTypeCode=N'MERCHANT_PAYABLE' AND s.GrossAmount<>COALESCE(r.Amount,0);
 INSERT @issues SELECT N'PAYMENT_ACCOUNT',N'Payment',p.PaymentID,0,invalid.Count,N'Payment allocations reference another account or company.' FROM fin.ApiFinanceRequest k JOIN fin.Payment p ON p.PaymentID=k.EntityID OUTER APPLY(SELECT COUNT_BIG(*) AS Count FROM fin.PaymentAllocation pa JOIN fin.Settlement s ON s.SettlementID=pa.SettlementID WHERE pa.PaymentID=p.PaymentID AND s.FinancialAccountID<>p.FinancialAccountID)invalid WHERE k.CompanyID=@CompanyID AND k.Operation=N'payments' AND invalid.Count>0;
 INSERT @issues SELECT N'SETTLEMENT_OVERPAYMENT',N'Settlement',s.SettlementID,s.NetAmount,COALESCE(used.Amount,0),N'Confirmed payments and live draft reservations exceed settlement net.' FROM fin.ApiFinanceRequest k JOIN fin.Settlement s ON s.SettlementID=k.EntityID OUTER APPLY(SELECT SUM(pa.Amount) AS Amount FROM fin.PaymentAllocation pa JOIN fin.Payment p ON p.PaymentID=pa.PaymentID WHERE pa.SettlementID=s.SettlementID AND p.ReversalOfPaymentID IS NULL AND pa.ReversalOfPaymentAllocationID IS NULL AND p.StatusCode IN(N'DRAFT',N'PENDING_CONFIRMATION',N'CONFIRMED',N'PARTIALLY_ALLOCATED',N'FULLY_ALLOCATED'))used WHERE k.CompanyID=@CompanyID AND k.Operation=N'settlements' AND COALESCE(used.Amount,0)>s.NetAmount;
 INSERT @issues SELECT N'CUSTOMER_REFUND_LEDGER',N'CustomerRefund',f.CustomerRefundID,f.Amount,COALESCE(l.Amount,0),N'Customer goods refund differs from its merchant debit.' FROM ops.CustomerRefund f OUTER APPLY(SELECT SUM(DebitAmount-CreditAmount) AS Amount FROM fin.LedgerEntry WHERE FinancialAccountID=f.FinancialAccountID AND SourceEventCode=N'POST_DELIVERY_CUSTOMER_REFUND' AND SourceEventID=f.CustomerRefundID AND IsReversed=0)l WHERE f.CompanyID=@CompanyID AND COALESCE(l.Amount,0)<>f.Amount;
 INSERT @issues SELECT N'CUSTOMER_REFUND_COVERED',N'CustomerRefund',r.CustomerRefundID,COALESCE(c.Amount,0),r.CoveredAmount,N'Refund covered balance differs from unpaid settlement deductions.' FROM fin.ApiCustomerRefundRecovery r JOIN ops.CustomerRefund f ON f.CustomerRefundID=r.CustomerRefundID OUTER APPLY(SELECT SUM(Amount) AS Amount FROM fin.ApiCustomerRefundCoverage WHERE CustomerRefundID=r.CustomerRefundID)c WHERE f.CompanyID=@CompanyID AND r.CoveredAmount<>COALESCE(c.Amount,0);
 INSERT @issues SELECT N'CUSTOMER_REFUND_RESERVED',N'CustomerRefund',r.CustomerRefundID,COALESCE(c.Amount,0),r.ReservedAmount,N'Refund reserved balance differs from draft deductions.' FROM fin.ApiCustomerRefundRecovery r JOIN ops.CustomerRefund f ON f.CustomerRefundID=r.CustomerRefundID OUTER APPLY(SELECT SUM(Amount) AS Amount FROM fin.ApiCustomerRefundReservation WHERE CustomerRefundID=r.CustomerRefundID AND Status=N'RESERVED')c WHERE f.CompanyID=@CompanyID AND r.ReservedAmount<>COALESCE(c.Amount,0);
 INSERT @issues SELECT N'CUSTOMER_REFUND_RECOVERED',N'CustomerRefund',r.CustomerRefundID,COALESCE(c.Amount,0),r.RecoveredAmount,N'Refund recovered balance differs from approved deductions.' FROM fin.ApiCustomerRefundRecovery r JOIN ops.CustomerRefund f ON f.CustomerRefundID=r.CustomerRefundID OUTER APPLY(SELECT SUM(Amount) AS Amount FROM fin.ApiCustomerRefundReservation WHERE CustomerRefundID=r.CustomerRefundID AND Status=N'FINALISED')c WHERE f.CompanyID=@CompanyID AND r.RecoveredAmount<>COALESCE(c.Amount,0);
 SELECT @json=(SELECT SYSUTCDATETIME() AS checkedAt,N'CURRENT' AS scope,N'API transactions plus source reservation balances' AS coverage,CAST(IIF(EXISTS(SELECT 1 FROM @issues),0,1) AS bit) AS isConsistent,(SELECT COUNT_BIG(*) FROM @issues) AS totalCount,@Page AS page,@PageSize AS pageSize,
 JSON_QUERY(COALESCE((SELECT Code AS code,EntityType AS entityType,EntityID AS entityId,Expected AS expected,Actual AS actual,Actual-Expected AS difference,Explanation AS explanation FROM @issues ORDER BY Code,EntityType,EntityID OFFSET @offset ROWS FETCH NEXT @PageSize ROWS ONLY FOR JSON PATH),N'[]')) AS items FOR JSON PATH,WITHOUT_ARRAY_WRAPPER);
 END;
 COMMIT;IF @json IS NOT NULL SELECT @json AS Json;
 END TRY BEGIN CATCH IF XACT_STATE()<>0 ROLLBACK;THROW;END CATCH
END;
GO
