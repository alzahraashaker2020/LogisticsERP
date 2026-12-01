SET ANSI_NULLS ON; SET QUOTED_IDENTIFIER ON;
IF DB_NAME() NOT IN(N'LogisticsERP_UpgradeValidation',N'LogisticsERP_Test') THROW 60401,'Approved logistics database required.',1;
GO
CREATE OR ALTER PROCEDURE ops.usp_ApiFinance_Create
 @CompanyID bigint,@ActorID bigint,@Kind nvarchar(20),@AccountID bigint,@RequestID uniqueidentifier,@Hash binary(32),@Payload nvarchar(max)
AS
BEGIN
 SET NOCOUNT ON; SET XACT_ABORT ON;
 BEGIN TRY
 BEGIN TRAN;
 IF NOT EXISTS(SELECT 1 FROM core.Company WITH(UPDLOCK,HOLDLOCK) WHERE CompanyID=@CompanyID AND IsActive=1) THROW 60202,'Company inactive.',1;
 IF NOT EXISTS(SELECT 1 FROM sec.AppUser WHERE UserID=@ActorID AND CompanyID=@CompanyID AND IsActive=1) THROW 60202,'Actor inactive.',1;
 EXEC sys.sp_set_session_context @key=N'AppUserID',@value=@ActorID;
 DECLARE @party nvarchar(20),@id bigint,@replay bit=0;
 SELECT @party=PartyType FROM fin.FinancialAccount WITH(UPDLOCK,HOLDLOCK) WHERE FinancialAccountID=@AccountID AND CompanyID=@CompanyID AND AccountTypeCode IN(N'MERCHANT_PAYABLE',N'COURIER_PAYABLE',N'AGENT_PAYABLE');
 IF @party IS NULL THROW 60200,'Payable account not found.',1;
 SELECT @id=EntityID FROM fin.ApiFinanceRequest WHERE CompanyID=@CompanyID AND Operation=@Kind AND RequestID=@RequestID;
 IF @id IS NOT NULL BEGIN
 IF NOT EXISTS(SELECT 1 FROM fin.ApiFinanceRequest WHERE CompanyID=@CompanyID AND Operation=@Kind AND RequestID=@RequestID AND PayloadHash=@Hash) THROW 60202,'Request key conflicts with existing payload.',1;
 COMMIT; EXEC sys.sp_set_session_context @key=N'AppUserID',@value=NULL; SELECT @id AS ID,CAST(1 AS bit) AS Replayed; RETURN; END;
 IF NOT EXISTS(SELECT 1 FROM fin.FinancialAccount WHERE FinancialAccountID=@AccountID AND StatusCode=N'OPEN' AND IsActive=1) THROW 60202,'Account must be active and open.',1;
 IF @Kind=N'settlements' BEGIN
 DECLARE @from date=TRY_CONVERT(date,JSON_VALUE(@Payload,'$.PeriodFrom')),@to date=TRY_CONVERT(date,JSON_VALUE(@Payload,'$.PeriodTo'));
 IF @from IS NULL OR @to IS NULL OR @from>@to OR YEAR(@to)>=9999 THROW 60201,'Invalid period.',1;
 DECLARE @selected TABLE(ID bigint PRIMARY KEY);
 IF JSON_QUERY(@Payload,'$.ShipmentIds') IS NOT NULL BEGIN
 INSERT @selected SELECT TRY_CONVERT(bigint,[value]) FROM OPENJSON(@Payload,'$.ShipmentIds');
 IF (SELECT COUNT(*) FROM @selected) NOT BETWEEN 1 AND 100 OR EXISTS(SELECT 1 FROM @selected WHERE ID<=0) THROW 60201,'Invalid shipment selection.',1;
 IF EXISTS(SELECT 1 FROM @selected s WHERE NOT EXISTS(SELECT 1 FROM ops.Shipment sh WHERE sh.ShipmentID=s.ID AND sh.CompanyID=@CompanyID)) THROW 60200,'Selected shipment not found.',1;
 IF EXISTS(SELECT 1 FROM @selected s WHERE NOT EXISTS(SELECT 1 FROM ops.vw_ApiFinanceAvailable v WHERE v.ShipmentID=s.ID AND v.FinancialAccountID=@AccountID AND v.SourceType IN(N'COD',N'HOLDER') AND v.EligibleAt>=@from AND v.EligibleAt<DATEADD(day,1,@to))) THROW 60202,'Selected shipment has no eligible earnings for this account and period.',1;
 END;
 DECLARE @sources TABLE(Type nvarchar(20),ID bigint,LedgerID bigint,ShipmentID bigint,Amount decimal(18,2));
 INSERT @sources SELECT SourceType,SourceID,LedgerEntryID,ShipmentID,AvailableAmount FROM ops.vw_ApiFinanceAvailable WHERE FinancialAccountID=@AccountID AND SourceType IN(N'COD',N'HOLDER') AND EligibleAt>=@from AND EligibleAt<DATEADD(day,1,@to) AND (JSON_QUERY(@Payload,'$.ShipmentIds') IS NULL OR ShipmentID IN(SELECT ID FROM @selected));
 DECLARE @gross decimal(18,2)=(SELECT COALESCE(SUM(Amount),0) FROM @sources),@deduct decimal(18,2)=0;
 IF @gross<=0 THROW 60202,'No unreserved eligible earnings in this period.',1;
 IF @party=N'MERCHANT' BEGIN
 -- Carry all prior unpaid shipping fees forward; never allow a negative payout.
 ;WITH due AS(SELECT *,COALESCE(SUM(AvailableAmount) OVER(ORDER BY EligibleAt,SourceType,SourceID ROWS BETWEEN UNBOUNDED PRECEDING AND 1 PRECEDING),0) AS PreviousAmount FROM ops.vw_ApiFinanceAvailable WHERE FinancialAccountID=@AccountID AND SourceType IN(N'SHIPPING_FEE',N'CUSTOMER_REFUND') AND EligibleAt<DATEADD(day,1,@to))
 INSERT @sources SELECT SourceType,SourceID,LedgerEntryID,ShipmentID,CASE WHEN AvailableAmount<@gross-PreviousAmount THEN AvailableAmount ELSE @gross-PreviousAmount END FROM due WHERE PreviousAmount<@gross;
 SELECT @deduct=COALESCE(SUM(Amount),0) FROM @sources WHERE Type IN(N'SHIPPING_FEE',N'CUSTOMER_REFUND'); END;
 INSERT fin.Settlement(FinancialAccountID,SettlementNo,PeriodFrom,PeriodTo,StatusCode,GrossAmount,AdjustmentAmount,NetAmount,CreatedByUserID)
 VALUES(@AccountID,N'S-'+CONVERT(nvarchar(36),NEWID()),@from,@to,N'DRAFT',@gross,-@deduct,@gross-@deduct,@ActorID);SET @id=SCOPE_IDENTITY();
 INSERT fin.SettlementLine(SettlementID,ShipmentID,LedgerEntryID,LineTypeCode,Amount) SELECT @id,ShipmentID,LedgerID,CASE WHEN Type IN(N'SHIPPING_FEE',N'CUSTOMER_REFUND') THEN Type WHEN Type=N'COD' THEN N'COD_COLLECTION' ELSE N'SHIPPING_SERVICE_EARNED' END,SUM(Amount) FROM @sources GROUP BY ShipmentID,LedgerID,Type;
 INSERT fin.SettlementSourceReservation(SettlementID,EligibilityAllocationID,ShippingFeeRecoveryID,Amount,ReservationStatus) SELECT @id,CASE WHEN Type=N'COD' THEN ID END,CASE WHEN Type=N'SHIPPING_FEE' THEN ID END,Amount,N'RESERVED' FROM @sources WHERE Type IN(N'COD',N'SHIPPING_FEE');
 UPDATE e SET ReservedAmount=e.ReservedAmount+x.Amount FROM fin.SettlementEligibilityAllocation e JOIN @sources x ON x.ID=e.EligibilityAllocationID AND x.Type=N'COD';
 UPDATE f SET FeeReserved=f.FeeReserved+x.Amount FROM fin.ShippingFeeRecovery f JOIN @sources x ON x.ID=f.ShippingFeeRecoveryID AND x.Type=N'SHIPPING_FEE';
 INSERT fin.ApiCustomerRefundReservation(CustomerRefundID,SettlementID,Amount,Status) SELECT ID,@id,Amount,N'RESERVED' FROM @sources WHERE Type=N'CUSTOMER_REFUND';
 UPDATE r SET ReservedAmount=r.ReservedAmount+x.Amount FROM fin.ApiCustomerRefundRecovery r JOIN @sources x ON x.ID=r.CustomerRefundID AND x.Type=N'CUSTOMER_REFUND';
 INSERT fin.SettlementApprovalHistory(SettlementID,ToStatus,ActionCode,ActorUserID,Reason) VALUES(@id,N'DRAFT',N'CREATE',@ActorID,N'Eligible sources reserved');
 END ELSE IF @Kind=N'payments' BEGIN
 DECLARE @amount decimal(18,2)=TRY_CONVERT(decimal(18,2),JSON_VALUE(@Payload,'$.Amount')),@method nvarchar(30)=JSON_VALUE(@Payload,'$.Method'),@reference nvarchar(100)=JSON_VALUE(@Payload,'$.Reference');
 DECLARE @lines TABLE(ID bigint PRIMARY KEY,Amount decimal(18,2));
 INSERT @lines SELECT SettlementId,Amount FROM OPENJSON(@Payload,'$.Lines') WITH(SettlementId bigint '$.SettlementId',Amount decimal(18,2) '$.Amount');
 IF @amount<=0 OR @method NOT IN(N'CASH',N'BANK_TRANSFER') OR NULLIF(LTRIM(RTRIM(@reference)),N'') IS NULL OR (SELECT COUNT(*) FROM @lines) NOT BETWEEN 1 AND 100 OR EXISTS(SELECT 1 FROM @lines WHERE Amount<=0) OR (SELECT SUM(Amount) FROM @lines)<>@amount THROW 60201,'Invalid payment fields.',1;
 IF EXISTS(SELECT 1 FROM @lines l WHERE NOT EXISTS(SELECT 1 FROM fin.Settlement s WHERE s.SettlementID=l.ID AND s.FinancialAccountID=@AccountID AND s.StatusCode IN(N'APPROVED',N'PARTIALLY_PAID'))) THROW 60202,'All allocations must belong to approved settlements of this account.',1;
 IF EXISTS(SELECT 1 FROM @lines l JOIN fin.Settlement s ON s.SettlementID=l.ID OUTER APPLY(SELECT COALESCE(SUM(pa.Amount),0) AS Used FROM fin.PaymentAllocation pa JOIN fin.Payment p ON p.PaymentID=pa.PaymentID WHERE pa.SettlementID=l.ID AND p.ReversalOfPaymentID IS NULL AND p.StatusCode IN(N'DRAFT',N'PENDING_CONFIRMATION',N'CONFIRMED',N'PARTIALLY_ALLOCATED',N'FULLY_ALLOCATED') AND pa.ReversalOfPaymentAllocationID IS NULL)used WHERE l.Amount>s.NetAmount-used.Used) THROW 60202,'Payment exceeds unreserved settlement balance.',1;
 INSERT fin.Payment(FinancialAccountID,PaymentNo,PaymentMethodCode,Amount,ReferenceNo,PaidAt,CreatedByUserID,StatusCode) VALUES(@AccountID,N'P-'+CONVERT(nvarchar(36),NEWID()),@method,@amount,@reference,SYSUTCDATETIME(),@ActorID,N'DRAFT');SET @id=SCOPE_IDENTITY();
 INSERT fin.PaymentAllocation(PaymentID,SettlementID,Amount) SELECT @id,ID,Amount FROM @lines;
 INSERT fin.PaymentStatusHistory(PaymentID,ToStatus,ActorUserID,EvidenceReference) VALUES(@id,N'DRAFT',@ActorID,@reference);
 END ELSE THROW 60201,'Invalid resource.',1;
 INSERT fin.ApiFinanceRequest VALUES(@CompanyID,@Kind,@RequestID,@Hash,@id);
 DECLARE @json nvarchar(max)=(SELECT @AccountID AS accountId,@id AS id,@RequestID AS requestId FOR JSON PATH,WITHOUT_ARRAY_WRAPPER);
 INSERT admin.AuditLog(CompanyID,UserID,EntityType,EntityID,ActionCode,NewValueJson) VALUES(@CompanyID,@ActorID,CASE WHEN @Kind=N'settlements' THEN N'fin.Settlement' ELSE N'fin.Payment' END,CONVERT(nvarchar(100),@id),N'CREATE',@json);
 COMMIT;EXEC sys.sp_set_session_context @key=N'AppUserID',@value=NULL;SELECT @id AS ID,@replay AS Replayed;
 END TRY BEGIN CATCH IF XACT_STATE()<>0 ROLLBACK;EXEC sys.sp_set_session_context @key=N'AppUserID',@value=NULL;THROW;END CATCH
END;


GO
