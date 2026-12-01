IF DB_NAME()<>N'LogisticsERP_Test' THROW 61007,'Wrong work upgrade target.',1;
GO
SET ANSI_NULLS ON;SET QUOTED_IDENTIFIER ON;
IF DB_NAME()<>N'LogisticsERP_Test' THROW 60401,'Deploy only to integration database.',1;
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
 CAST(l.CreditAmount-COALESCE(used.Amount,0) AS decimal(18,2)),CASE WHEN COALESCE(cash.Amount,0)>=q.FeeDue AND cash.ConfirmedAt IS NOT NULL THEN cash.ConfirmedAt WHEN cash.ConfirmedAt>q.FinalizedAt THEN cash.ConfirmedAt ELSE q.FinalizedAt END
 FROM fin.LedgerEntry l JOIN fin.FinancialAccount a ON a.FinancialAccountID=l.FinancialAccountID AND a.AccountTypeCode IN(N'COURIER_PAYABLE',N'AGENT_PAYABLE')
 JOIN fin.ApiShippingCharge q ON q.ShipmentID=l.ShipmentID AND q.CompanyID=a.CompanyID AND q.HolderShare=l.CreditAmount AND ((a.PartyType=N'COURIER' AND q.HolderType=N'COURIER' AND a.CourierID=q.CourierID) OR (a.PartyType=N'AGENT' AND q.HolderType=N'AGENT' AND a.AgentID=q.AgentID))
 OUTER APPLY(SELECT SUM(sl.Amount) AS Amount FROM fin.SettlementLine sl JOIN fin.Settlement s ON s.SettlementID=sl.SettlementID WHERE sl.LedgerEntryID=l.LedgerEntryID AND s.StatusCode<>N'CLOSED')used
 OUTER APPLY(SELECT SUM(fl.AllocatedAmount) AS Amount,MAX(h.ConfirmedAt) AS ConfirmedAt FROM ops.ShippingFeeCollection fc JOIN ops.CashHandoverShippingFeeLine fl ON fl.ShippingFeeCollectionID=fc.ShippingFeeCollectionID JOIN ops.CashHandover h ON h.CashHandoverID=fl.CashHandoverID WHERE fc.ShipmentID=q.ShipmentID AND h.CompanyID=q.CompanyID AND h.StatusCode=N'CONFIRMED')cash
 WHERE l.SourceEventCode=N'SHIPPING_SERVICE_EARNED' AND l.IsReversed=0 AND l.DebitAmount=0 AND l.CreditAmount-COALESCE(used.Amount,0)>0 AND (q.FinalizedAt IS NOT NULL OR cash.ConfirmedAt IS NOT NULL) AND COALESCE(cash.Amount,0)+CASE WHEN q.FinalizedAt IS NOT NULL THEN q.MerchantCharged ELSE 0 END>=q.FeeDue UNION ALL
 SELECT r.FinancialAccountID,N'CUSTOMER_REFUND',r.CustomerRefundID,l.LedgerEntryID,f.ShipmentID,r.Amount-r.CoveredAmount-r.ReservedAmount-r.RecoveredAmount,f.RefundedAt FROM fin.ApiCustomerRefundRecovery r JOIN ops.CustomerRefund f ON f.CustomerRefundID=r.CustomerRefundID JOIN fin.LedgerEntry l ON l.FinancialAccountID=r.FinancialAccountID AND l.SourceEventCode=N'POST_DELIVERY_CUSTOMER_REFUND' AND l.SourceEventID=r.CustomerRefundID AND l.IsReversed=0 WHERE r.Amount-r.CoveredAmount-r.ReservedAmount-r.RecoveredAmount>0;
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
 DECLARE @sources TABLE(Type nvarchar(20),ID bigint,LedgerID bigint,ShipmentID bigint,Amount decimal(18,2));
 INSERT @sources SELECT SourceType,SourceID,LedgerEntryID,ShipmentID,AvailableAmount FROM ops.vw_ApiFinanceAvailable WHERE FinancialAccountID=@AccountID AND SourceType IN(N'COD',N'HOLDER') AND EligibleAt>=@from AND EligibleAt<DATEADD(day,1,@to);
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
CREATE OR ALTER PROCEDURE ops.usp_ApiFinance_Transition
 @CompanyID bigint,@ActorID bigint,@Kind nvarchar(20),@ID bigint,@Action nvarchar(20),@Reason nvarchar(200),@ExpectedVersion binary(8)
AS
BEGIN
 SET NOCOUNT ON; SET XACT_ABORT ON;
 BEGIN TRY
 BEGIN TRAN;
 IF NOT EXISTS(SELECT 1 FROM core.Company WITH(UPDLOCK,HOLDLOCK) WHERE CompanyID=@CompanyID AND IsActive=1) THROW 60202,'Company inactive.',1;
 IF NOT EXISTS(SELECT 1 FROM sec.AppUser WHERE UserID=@ActorID AND CompanyID=@CompanyID AND IsActive=1) THROW 60202,'Actor inactive.',1;
 EXEC sys.sp_set_session_context @key=N'AppUserID',@value=@ActorID;
 DECLARE @account bigint,@status nvarchar(30),@version binary(8),@amount decimal(18,2),@party nvarchar(20),@next nvarchar(30),@reversal bigint;
 IF @Kind=N'settlements' SELECT @account=s.FinancialAccountID,@status=s.StatusCode,@version=s.RowVersion,@amount=s.NetAmount FROM fin.Settlement s WITH(UPDLOCK,HOLDLOCK) JOIN fin.FinancialAccount a ON a.FinancialAccountID=s.FinancialAccountID WHERE s.SettlementID=@ID AND a.CompanyID=@CompanyID;
 ELSE IF @Kind=N'payments' SELECT @account=p.FinancialAccountID,@status=p.StatusCode,@version=p.RowVersion,@amount=p.Amount FROM fin.Payment p WITH(UPDLOCK,HOLDLOCK) JOIN fin.FinancialAccount a ON a.FinancialAccountID=p.FinancialAccountID WHERE p.PaymentID=@ID AND a.CompanyID=@CompanyID AND p.ReversalOfPaymentID IS NULL;
 IF @account IS NULL THROW 60200,'Record not found.',1;
 IF @version<>@ExpectedVersion THROW 60203,'Record version is stale.',1;
 IF NOT EXISTS(SELECT 1 FROM fin.ApiFinanceRequest WHERE CompanyID=@CompanyID AND Operation=@Kind AND EntityID=@ID) THROW 60202,'Legacy records require reviewed migration.',1;
 SELECT @party=PartyType FROM fin.FinancialAccount WHERE FinancialAccountID=@account AND IsActive=1 AND StatusCode=N'OPEN';
 IF @party IS NULL THROW 60202,'Account inactive or closed.',1;
 IF (@Kind=N'settlements' AND @Action=N'approve' AND EXISTS(SELECT 1 FROM fin.SettlementLine l JOIN ops.PostDeliveryReturn r ON r.ShipmentID=l.ShipmentID WHERE l.SettlementID=@ID AND l.LineTypeCode=N'COD_COLLECTION' AND r.StatusCode NOT IN(N'REJECTED',N'CLOSED',N'CANCELLED')))
 OR (@Kind=N'payments' AND @Action=N'confirm' AND EXISTS(SELECT 1 FROM fin.PaymentAllocation a JOIN fin.SettlementLine l ON l.SettlementID=a.SettlementID JOIN ops.PostDeliveryReturn r ON r.ShipmentID=l.ShipmentID WHERE a.PaymentID=@ID AND l.LineTypeCode=N'COD_COLLECTION' AND r.StatusCode NOT IN(N'REJECTED',N'CLOSED',N'CANCELLED'))) THROW 60202,'Customer return is pending: merchant payout is frozen.',1;
 IF NULLIF(LTRIM(RTRIM(@Reason)),N'') IS NULL THROW 60201,'Reason or evidence required.',1;
 IF @Kind=N'settlements' BEGIN
 IF @status<>N'DRAFT' OR @Action NOT IN(N'approve',N'cancel') THROW 60202,'Only draft settlements can be approved or cancelled.',1;
 IF EXISTS(SELECT 1 FROM fin.SettlementSourceReservation r JOIN fin.SettlementEligibilityAllocation e ON e.EligibilityAllocationID=r.EligibilityAllocationID JOIN ops.CollectionTransaction c ON c.CollectionID=e.CollectionID JOIN ops.Shipment sh ON sh.ShipmentID=c.ShipmentID JOIN ops.CashHandoverLine hl ON hl.CashHandoverLineID=e.CashHandoverLineID JOIN ops.CashHandover h ON h.CashHandoverID=hl.CashHandoverID WHERE r.SettlementID=@ID AND r.ReservationStatus=N'RESERVED' AND (e.FinancialAccountID<>@account OR e.ReservedAmount<r.Amount OR (@Action=N'approve' AND (c.StatusCode<>N'CONFIRMED' OR h.StatusCode<>N'CONFIRMED' OR (sh.CurrentStatusCode<>N'DELIVERED' AND NOT EXISTS(SELECT 1 FROM ops.CustomerRefund rf WHERE rf.ShipmentID=sh.ShipmentID)) OR EXISTS(SELECT 1 FROM ops.CollectionTransaction rev WHERE rev.ReversalOfCollectionID=c.CollectionID AND rev.StatusCode=N'REVERSED'))))) THROW 60202,'Reserved COD source is no longer eligible.',1;
 IF EXISTS(SELECT 1 FROM fin.SettlementSourceReservation r JOIN fin.ShippingFeeRecovery f ON f.ShippingFeeRecoveryID=r.ShippingFeeRecoveryID WHERE r.SettlementID=@ID AND r.ReservationStatus=N'RESERVED' AND f.FeeReserved<r.Amount) THROW 60202,'Shipping fee reservation inconsistent.',1;
 IF @Action=N'approve' BEGIN
 IF NOT EXISTS(SELECT 1 FROM fin.SettlementLine WHERE SettlementID=@ID) THROW 60202,'Settlement has no lines.',1;
 IF EXISTS(SELECT 1 FROM fin.SettlementLine sl JOIN fin.LedgerEntry l ON l.LedgerEntryID=sl.LedgerEntryID WHERE sl.SettlementID=@ID AND (l.FinancialAccountID<>@account OR l.IsReversed=1)) THROW 60202,'Settlement entitlement has been reversed.',1;
 UPDATE e SET ReservedAmount=e.ReservedAmount-r.Amount,SettledAmount=e.SettledAmount+r.Amount FROM fin.SettlementEligibilityAllocation e JOIN fin.SettlementSourceReservation r ON r.EligibilityAllocationID=e.EligibilityAllocationID WHERE r.SettlementID=@ID AND r.ReservationStatus=N'RESERVED';
 UPDATE f SET FeeReserved=f.FeeReserved-r.Amount,FeeRecovered=f.FeeRecovered+r.Amount FROM fin.ShippingFeeRecovery f JOIN fin.SettlementSourceReservation r ON r.ShippingFeeRecoveryID=f.ShippingFeeRecoveryID WHERE r.SettlementID=@ID AND r.ReservationStatus=N'RESERVED';
 UPDATE fin.SettlementSourceReservation SET ReservationStatus=N'FINALISED' WHERE SettlementID=@ID AND ReservationStatus=N'RESERVED';
 IF EXISTS(SELECT 1 FROM fin.ApiCustomerRefundReservation x JOIN fin.ApiCustomerRefundRecovery r ON r.CustomerRefundID=x.CustomerRefundID WHERE x.SettlementID=@ID AND x.Status=N'RESERVED' AND r.ReservedAmount<x.Amount) THROW 60202,'Customer refund reservation inconsistent.',1;
 UPDATE r SET ReservedAmount=r.ReservedAmount-x.Amount,RecoveredAmount=r.RecoveredAmount+x.Amount FROM fin.ApiCustomerRefundRecovery r JOIN fin.ApiCustomerRefundReservation x ON x.CustomerRefundID=r.CustomerRefundID WHERE x.SettlementID=@ID AND x.Status=N'RESERVED';
 UPDATE fin.ApiCustomerRefundReservation SET Status=N'FINALISED' WHERE SettlementID=@ID AND Status=N'RESERVED';
 SET @next=IIF(@amount=0,N'PAID',N'APPROVED');
 UPDATE fin.Settlement SET StatusCode=@next,ApprovedByUserID=@ActorID,ApprovedAt=SYSUTCDATETIME() WHERE SettlementID=@ID;
 END ELSE BEGIN
 UPDATE e SET ReservedAmount=e.ReservedAmount-r.Amount FROM fin.SettlementEligibilityAllocation e JOIN fin.SettlementSourceReservation r ON r.EligibilityAllocationID=e.EligibilityAllocationID WHERE r.SettlementID=@ID AND r.ReservationStatus=N'RESERVED';
 UPDATE f SET FeeReserved=f.FeeReserved-r.Amount FROM fin.ShippingFeeRecovery f JOIN fin.SettlementSourceReservation r ON r.ShippingFeeRecoveryID=f.ShippingFeeRecoveryID WHERE r.SettlementID=@ID AND r.ReservationStatus=N'RESERVED';
 UPDATE fin.SettlementSourceReservation SET ReservationStatus=N'RELEASED' WHERE SettlementID=@ID AND ReservationStatus=N'RESERVED';
 UPDATE r SET ReservedAmount=r.ReservedAmount-x.Amount FROM fin.ApiCustomerRefundRecovery r JOIN fin.ApiCustomerRefundReservation x ON x.CustomerRefundID=r.CustomerRefundID WHERE x.SettlementID=@ID AND x.Status=N'RESERVED';
 UPDATE fin.ApiCustomerRefundReservation SET Status=N'RELEASED' WHERE SettlementID=@ID AND Status=N'RESERVED';
 SET @next=N'CLOSED'; UPDATE fin.Settlement SET StatusCode=@next WHERE SettlementID=@ID;
 END;
 INSERT fin.SettlementApprovalHistory(SettlementID,FromStatus,ToStatus,ActionCode,ActorUserID,Reason) VALUES(@ID,@status,@next,UPPER(@Action),@ActorID,@Reason);
 END ELSE BEGIN
 IF @Action=N'cancel' BEGIN
 IF @status<>N'DRAFT' THROW 60202,'Only a draft payment may be cancelled.',1;
 SET @next=N'CANCELLED';UPDATE fin.Payment SET StatusCode=@next WHERE PaymentID=@ID;
 END ELSE IF @Action=N'confirm' BEGIN
 IF @status<>N'DRAFT' THROW 60202,'Only draft payments may be confirmed.',1;
 IF (SELECT COALESCE(SUM(Amount),0) FROM fin.PaymentAllocation WHERE PaymentID=@ID AND ReversalOfPaymentAllocationID IS NULL)<>@amount THROW 60202,'Payment must be fully allocated.',1;
 IF EXISTS(SELECT 1 FROM fin.PaymentAllocation pa JOIN fin.Settlement s ON s.SettlementID=pa.SettlementID JOIN fin.vw_Phase4_SettlementPaid v ON v.SettlementID=s.SettlementID WHERE pa.PaymentID=@ID AND (s.FinancialAccountID<>@account OR s.StatusCode NOT IN(N'APPROVED',N'PARTIALLY_PAID') OR pa.Amount>s.NetAmount-v.PaidAmount)) THROW 60202,'Settlement balance changed or is invalid.',1;
 IF (SELECT COALESCE(SUM(CreditAmount-DebitAmount),0) FROM fin.LedgerEntry WHERE FinancialAccountID=@account)<@amount THROW 60202,'Account payable balance is insufficient.',1;
 INSERT fin.LedgerEntry(FinancialAccountID,EntryTypeCode,DebitAmount,CreditAmount,ReferenceType,ReferenceID,PostedByUserID,SourceEventCode,SourceEventID) VALUES(@account,N'PAYMENT',@amount,0,N'PAYMENT',@ID,@ActorID,CASE WHEN @party=N'MERCHANT' THEN N'MERCHANT_PAYMENT_CONFIRMED' ELSE N'PAYABLE_PAYMENT_CONFIRMED' END,@ID);
 SET @next=N'CONFIRMED';UPDATE fin.Payment SET StatusCode=@next,ConfirmedAt=SYSUTCDATETIME(),ConfirmedByUserID=@ActorID,PaidAt=SYSUTCDATETIME() WHERE PaymentID=@ID;
 END ELSE IF @Action=N'reverse' BEGIN
 IF @status<>N'CONFIRMED' THROW 60202,'Only confirmed payments may be reversed.',1;
 DECLARE @ledger bigint=(SELECT LedgerEntryID FROM fin.LedgerEntry WHERE FinancialAccountID=@account AND ReferenceType=N'PAYMENT' AND ReferenceID=@ID AND SourceEventCode IN(N'MERCHANT_PAYMENT_CONFIRMED',N'PAYABLE_PAYMENT_CONFIRMED') AND EntryTypeCode=N'PAYMENT' AND DebitAmount=@amount AND IsReversed=0);
 IF @ledger IS NULL THROW 60202,'Original payment ledger missing.',1;
 INSERT fin.Payment(FinancialAccountID,PaymentNo,PaymentMethodCode,Amount,ReferenceNo,PaidAt,CreatedByUserID,StatusCode,ConfirmedAt,ConfirmedByUserID,ReversalOfPaymentID) SELECT @account,N'R-'+CONVERT(nvarchar(36),NEWID()),PaymentMethodCode,@amount,@Reason,SYSUTCDATETIME(),@ActorID,N'REVERSED',SYSUTCDATETIME(),@ActorID,@ID FROM fin.Payment WHERE PaymentID=@ID;SET @reversal=SCOPE_IDENTITY();
 INSERT fin.LedgerEntry(FinancialAccountID,EntryTypeCode,DebitAmount,CreditAmount,ReferenceType,ReferenceID,PostedByUserID,ReversalOfLedgerEntryID,SourceEventCode,SourceEventID) VALUES(@account,N'REVERSAL',0,@amount,N'PAYMENT',@reversal,@ActorID,@ledger,CASE WHEN @party=N'MERCHANT' THEN N'MERCHANT_PAYMENT_REVERSED' ELSE N'PAYABLE_PAYMENT_REVERSED' END,@ID);
 UPDATE fin.LedgerEntry SET IsReversed=1 WHERE LedgerEntryID=@ledger;
 SET @next=N'REVERSED';UPDATE fin.Payment SET StatusCode=@next WHERE PaymentID=@ID;
 INSERT fin.PaymentStatusHistory(PaymentID,ToStatus,ActorUserID,EvidenceReference) VALUES(@reversal,N'REVERSED',@ActorID,@Reason);
 END ELSE THROW 60201,'Invalid payment action.',1;
 INSERT fin.PaymentStatusHistory(PaymentID,FromStatus,ToStatus,ActorUserID,EvidenceReference) VALUES(@ID,@status,@next,@ActorID,@Reason);
 IF @Action IN(N'confirm',N'reverse')
 UPDATE s SET StatusCode=CASE WHEN v.PaidAmount=0 THEN N'APPROVED' WHEN v.PaidAmount=s.NetAmount THEN N'PAID' ELSE N'PARTIALLY_PAID' END FROM fin.Settlement s JOIN fin.vw_Phase4_SettlementPaid v ON v.SettlementID=s.SettlementID WHERE s.SettlementID IN(SELECT SettlementID FROM fin.PaymentAllocation WHERE PaymentID=@ID);
 END;
 IF @Kind=N'payments' AND @Action=N'reverse' BEGIN
 DECLARE @refundToCover bigint;
 DECLARE rc CURSOR LOCAL FAST_FORWARD FOR SELECT DISTINCT r.CustomerRefundID FROM ops.CustomerRefund r JOIN fin.ApiCustomerRefundRecovery q ON q.CustomerRefundID=r.CustomerRefundID JOIN fin.SettlementLine sl ON sl.ShipmentID=r.ShipmentID AND sl.LineTypeCode=N'COD_COLLECTION' JOIN fin.PaymentAllocation pa ON pa.SettlementID=sl.SettlementID WHERE pa.PaymentID=@ID AND r.CompanyID=@CompanyID AND q.Amount>q.CoveredAmount+q.ReservedAmount+q.RecoveredAmount;
 OPEN rc;FETCH NEXT FROM rc INTO @refundToCover;WHILE @@FETCH_STATUS=0 BEGIN EXEC fin.usp_ApiCustomerRefund_CoverUnpaid @CompanyID,@ActorID,@refundToCover;FETCH NEXT FROM rc INTO @refundToCover;END;CLOSE rc;DEALLOCATE rc;
 END;
 DECLARE @json nvarchar(max)=(SELECT @ID AS id,@account AS accountId,@status AS previousStatus,@next AS status,@Reason AS reason,@reversal AS reversalPaymentId FOR JSON PATH,WITHOUT_ARRAY_WRAPPER);
 INSERT admin.AuditLog(CompanyID,UserID,EntityType,EntityID,ActionCode,NewValueJson) VALUES(@CompanyID,@ActorID,CASE WHEN @Kind=N'settlements' THEN N'fin.Settlement' ELSE N'fin.Payment' END,CONVERT(nvarchar(100),@ID),UPPER(@Action),@json);
 COMMIT;EXEC sys.sp_set_session_context @key=N'AppUserID',@value=NULL;
 END TRY BEGIN CATCH IF XACT_STATE()<>0 ROLLBACK;EXEC sys.sp_set_session_context @key=N'AppUserID',@value=NULL;THROW;END CATCH
END;
GO
CREATE OR ALTER PROCEDURE ops.usp_ApiFinance_Read
 @CompanyID bigint,@Kind nvarchar(20),@ID bigint=NULL,@Page int=1,@PageSize int=25
AS
BEGIN
 SET NOCOUNT ON;SET XACT_ABORT ON;
 BEGIN TRY BEGIN TRAN;
 DECLARE @lock bigint;SELECT @lock=CompanyID FROM core.Company WITH(UPDLOCK,HOLDLOCK) WHERE CompanyID=@CompanyID;
 DECLARE @json nvarchar(max),@version binary(8),@offset bigint=(CONVERT(bigint,@Page)-1)*@PageSize,@total bigint;
 IF @Kind=N'accounts' BEGIN
 IF @ID IS NOT NULL BEGIN
 SELECT @json=(SELECT a.FinancialAccountID AS id,a.PartyType AS partyType,a.MerchantID AS merchantId,a.CourierID AS courierId,a.AgentID AS agentId,a.AccountTypeCode AS accountType,a.StatusCode AS status,a.IsActive AS isActive,
 (SELECT COALESCE(SUM(CreditAmount-DebitAmount),0) FROM fin.LedgerEntry WHERE FinancialAccountID=a.FinancialAccountID) AS balance,
 JSON_QUERY(COALESCE((SELECT SourceType AS sourceType,SourceID AS sourceId,ShipmentID AS shipmentId,AvailableAmount AS availableAmount,EligibleAt AS eligibleAt FROM ops.vw_ApiFinanceAvailable WHERE FinancialAccountID=a.FinancialAccountID ORDER BY EligibleAt,SourceID FOR JSON PATH),N'[]')) AS availableSources
 FOR JSON PATH,WITHOUT_ARRAY_WRAPPER) FROM fin.FinancialAccount a WHERE a.FinancialAccountID=@ID AND a.CompanyID=@CompanyID AND a.AccountTypeCode IN(N'MERCHANT_PAYABLE',N'COURIER_PAYABLE',N'AGENT_PAYABLE');
 END ELSE BEGIN
 SELECT @total=COUNT_BIG(*) FROM fin.FinancialAccount WHERE CompanyID=@CompanyID AND AccountTypeCode IN(N'MERCHANT_PAYABLE',N'COURIER_PAYABLE',N'AGENT_PAYABLE');
 SELECT @json=(SELECT @total AS totalCount,@Page AS page,@PageSize AS pageSize,JSON_QUERY(COALESCE((SELECT FinancialAccountID AS id,PartyType AS partyType,MerchantID AS merchantId,CourierID AS courierId,AgentID AS agentId,AccountTypeCode AS accountType,StatusCode AS status,IsActive AS isActive FROM fin.FinancialAccount WHERE CompanyID=@CompanyID AND AccountTypeCode IN(N'MERCHANT_PAYABLE',N'COURIER_PAYABLE',N'AGENT_PAYABLE') ORDER BY FinancialAccountID OFFSET @offset ROWS FETCH NEXT @PageSize ROWS ONLY FOR JSON PATH),N'[]')) AS items FOR JSON PATH,WITHOUT_ARRAY_WRAPPER);END;
 END ELSE IF @Kind=N'settlements' BEGIN
 IF @ID IS NOT NULL BEGIN
 SELECT @version=s.RowVersion,@json=(SELECT s.SettlementID AS id,s.FinancialAccountID AS accountId,s.SettlementNo AS number,s.PeriodFrom AS periodFrom,s.PeriodTo AS periodTo,s.StatusCode AS status,s.GrossAmount AS grossAmount,(SELECT COALESCE(SUM(Amount),0) FROM fin.SettlementLine WHERE SettlementID=s.SettlementID AND LineTypeCode=N'SHIPPING_FEE') AS shippingFeeDeduction,(SELECT COALESCE(SUM(Amount),0) FROM fin.SettlementLine WHERE SettlementID=s.SettlementID AND LineTypeCode=N'CUSTOMER_REFUND') AS customerRefundDeduction,s.NetAmount AS netAmount,v.PaidAmount AS paidAmount,s.NetAmount-v.PaidAmount AS unpaidAmount,
 (SELECT COALESCE(SUM(pa.Amount),0) FROM fin.PaymentAllocation pa JOIN fin.Payment p ON p.PaymentID=pa.PaymentID WHERE pa.SettlementID=s.SettlementID AND p.StatusCode=N'DRAFT' AND p.ReversalOfPaymentID IS NULL) AS reservedPaymentAmount,
 JSON_QUERY(COALESCE((SELECT SettlementLineID AS id,ShipmentID AS shipmentId,LedgerEntryID AS ledgerEntryId,LineTypeCode AS type,Amount AS amount FROM fin.SettlementLine WHERE SettlementID=s.SettlementID ORDER BY SettlementLineID FOR JSON PATH),N'[]')) AS lines,
 JSON_QUERY(COALESCE((SELECT FromStatus AS previousStatus,ToStatus AS status,ActionCode AS action,ActorUserID AS actorId,Reason AS reason,OccurredAt AS occurredAt FROM fin.SettlementApprovalHistory WHERE SettlementID=s.SettlementID ORDER BY SettlementApprovalHistoryID FOR JSON PATH),N'[]')) AS history FOR JSON PATH,WITHOUT_ARRAY_WRAPPER)
 FROM fin.Settlement s JOIN fin.FinancialAccount a ON a.FinancialAccountID=s.FinancialAccountID JOIN fin.vw_Phase4_SettlementPaid v ON v.SettlementID=s.SettlementID WHERE s.SettlementID=@ID AND a.CompanyID=@CompanyID;
 END ELSE BEGIN
 SELECT @total=COUNT_BIG(*) FROM fin.Settlement s JOIN fin.FinancialAccount a ON a.FinancialAccountID=s.FinancialAccountID WHERE a.CompanyID=@CompanyID;
 SELECT @json=(SELECT @total AS totalCount,@Page AS page,@PageSize AS pageSize,JSON_QUERY(COALESCE((SELECT s.SettlementID AS id,s.FinancialAccountID AS accountId,s.SettlementNo AS number,s.StatusCode AS status,s.GrossAmount AS grossAmount,(SELECT COALESCE(SUM(Amount),0) FROM fin.SettlementLine WHERE SettlementID=s.SettlementID AND LineTypeCode=N'SHIPPING_FEE') AS shippingFeeDeduction,(SELECT COALESCE(SUM(Amount),0) FROM fin.SettlementLine WHERE SettlementID=s.SettlementID AND LineTypeCode=N'CUSTOMER_REFUND') AS customerRefundDeduction,s.NetAmount AS netAmount FROM fin.Settlement s JOIN fin.FinancialAccount a ON a.FinancialAccountID=s.FinancialAccountID WHERE a.CompanyID=@CompanyID ORDER BY s.SettlementID DESC OFFSET @offset ROWS FETCH NEXT @PageSize ROWS ONLY FOR JSON PATH),N'[]')) AS items FOR JSON PATH,WITHOUT_ARRAY_WRAPPER);END;
 END ELSE IF @Kind=N'payments' BEGIN
 IF @ID IS NOT NULL BEGIN
 SELECT @version=p.RowVersion,@json=(SELECT p.PaymentID AS id,p.FinancialAccountID AS accountId,p.PaymentNo AS number,p.PaymentMethodCode AS method,p.Amount AS amount,p.ReferenceNo AS reference,p.StatusCode AS status,CASE WHEN p.StatusCode IN(N'CONFIRMED',N'REVERSED',N'PARTIALLY_ALLOCATED',N'FULLY_ALLOCATED') THEN p.PaidAt END AS paidAt,p.ConfirmedAt AS confirmedAt,p.ConfirmedByUserID AS confirmedBy,p.ReversalOfPaymentID AS reversalOfPaymentId,
 (SELECT PaymentID FROM fin.Payment WHERE ReversalOfPaymentID=p.PaymentID) AS reversalPaymentId,
 JSON_QUERY(COALESCE((SELECT PaymentAllocationID AS id,SettlementID AS settlementId,Amount AS amount FROM fin.PaymentAllocation WHERE PaymentID=p.PaymentID ORDER BY PaymentAllocationID FOR JSON PATH),N'[]')) AS lines,
 JSON_QUERY(COALESCE((SELECT FromStatus AS previousStatus,ToStatus AS status,ActorUserID AS actorId,EvidenceReference AS evidence,OccurredAt AS occurredAt FROM fin.PaymentStatusHistory WHERE PaymentID=p.PaymentID ORDER BY PaymentStatusHistoryID FOR JSON PATH),N'[]')) AS history FOR JSON PATH,WITHOUT_ARRAY_WRAPPER)
 FROM fin.Payment p JOIN fin.FinancialAccount a ON a.FinancialAccountID=p.FinancialAccountID WHERE p.PaymentID=@ID AND a.CompanyID=@CompanyID;
 END ELSE BEGIN
 SELECT @total=COUNT_BIG(*) FROM fin.Payment p JOIN fin.FinancialAccount a ON a.FinancialAccountID=p.FinancialAccountID WHERE a.CompanyID=@CompanyID;
 SELECT @json=(SELECT @total AS totalCount,@Page AS page,@PageSize AS pageSize,JSON_QUERY(COALESCE((SELECT p.PaymentID AS id,p.FinancialAccountID AS accountId,p.PaymentNo AS number,p.StatusCode AS status,p.Amount AS amount,p.PaymentMethodCode AS method,p.ReversalOfPaymentID AS reversalOfPaymentId FROM fin.Payment p JOIN fin.FinancialAccount a ON a.FinancialAccountID=p.FinancialAccountID WHERE a.CompanyID=@CompanyID ORDER BY p.PaymentID DESC OFFSET @offset ROWS FETCH NEXT @PageSize ROWS ONLY FOR JSON PATH),N'[]')) AS items FOR JSON PATH,WITHOUT_ARRAY_WRAPPER);END;
 END;
 COMMIT;IF @json IS NOT NULL SELECT @json AS Json,@version AS RowVersion;
 END TRY BEGIN CATCH IF XACT_STATE()<>0 ROLLBACK;THROW;END CATCH
END;
GO
INSERT sec.Permission(PermissionCode,Description) SELECT v.code,v.code FROM(VALUES(N'FIN_ACCOUNTS_READ'),(N'FIN_SETTLEMENTS_READ'),(N'FIN_SETTLEMENTS_CREATE'),(N'FIN_SETTLEMENTS_APPROVE'),(N'FIN_SETTLEMENTS_CANCEL'),(N'FIN_PAYMENTS_READ'),(N'FIN_PAYMENTS_CREATE'),(N'FIN_PAYMENTS_CONFIRM'),(N'FIN_PAYMENTS_CANCEL'),(N'FIN_PAYMENTS_REVERSE'))v(code) WHERE NOT EXISTS(SELECT 1 FROM sec.Permission p WHERE p.PermissionCode=v.code);
GRANT EXECUTE ON ops.usp_ApiFinance_Read TO logistics_auth_runtime;
GRANT EXECUTE ON ops.usp_ApiFinance_Create TO logistics_auth_runtime;
GRANT EXECUTE ON ops.usp_ApiFinance_Transition TO logistics_auth_runtime;
DENY SELECT,INSERT,UPDATE,DELETE ON fin.ApiFinanceRequest TO logistics_auth_runtime;
DENY SELECT ON ops.vw_ApiFinanceAvailable TO logistics_auth_runtime;
GO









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
 IF EXISTS(SELECT 1 FROM ops.PostDeliveryReturn WHERE ShipmentID=@ShipmentID AND StatusCode NOT IN(N'REJECTED',N'CLOSED',N'CANCELLED')) THROW 59902,'Goods collection is blocked during an active post-delivery return.',1;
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



