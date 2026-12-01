IF DB_NAME()<>N'LogisticsERP_Test' THROW 61007,'Wrong work upgrade target.',1;
GO
SET QUOTED_IDENTIFIER ON;SET ANSI_NULLS ON;SET XACT_ABORT ON;
IF DB_NAME()<>N'LogisticsERP_Test' THROW 60501,'Deploy only to integration database.',1;
BEGIN TRAN;
IF EXISTS(SELECT 1 FROM sys.check_constraints WHERE parent_object_id=OBJECT_ID(N'ops.PostDeliveryReturn') AND name=N'CK_PostDeliveryReturn_Status') ALTER TABLE ops.PostDeliveryReturn DROP CONSTRAINT CK_PostDeliveryReturn_Status;
ALTER TABLE ops.PostDeliveryReturn WITH CHECK ADD CONSTRAINT CK_PostDeliveryReturn_Status CHECK(StatusCode IN(N'REQUESTED',N'APPROVED',N'REJECTED',N'PICKUP_ASSIGNED',N'PICKED_UP',N'AT_WAREHOUSE',N'RETURNED_TO_MERCHANT',N'CLOSED',N'CANCELLED'));
COMMIT;
GO
SET ANSI_NULLS ON;SET QUOTED_IDENTIFIER ON;SET NOCOUNT ON;SET XACT_ABORT ON;
IF DB_NAME()<>N'LogisticsERP_Test' THROW 60401,'Deploy only to integration database.',1;
IF OBJECT_ID(N'ops.ApiPostReturnContext') IS NULL CREATE TABLE ops.ApiPostReturnContext(PostDeliveryReturnID bigint NOT NULL PRIMARY KEY REFERENCES ops.PostDeliveryReturn(PostDeliveryReturnID),SourceAssignmentID bigint NOT NULL REFERENCES ops.Assignment(AssignmentID));
IF OBJECT_ID(N'ops.ApiPostReturnHistory') IS NULL CREATE TABLE ops.ApiPostReturnHistory(ID bigint IDENTITY PRIMARY KEY,PostDeliveryReturnID bigint NOT NULL REFERENCES ops.PostDeliveryReturn(PostDeliveryReturnID),ActionCode nvarchar(20) NOT NULL,FromStatus nvarchar(30) NULL,ToStatus nvarchar(30) NOT NULL,ActorID bigint NOT NULL REFERENCES sec.AppUser(UserID),Notes nvarchar(1000) NULL,OccurredAt datetime2(0) NOT NULL DEFAULT SYSUTCDATETIME());
IF OBJECT_ID(N'ops.CustomerRefund') IS NULL CREATE TABLE ops.CustomerRefund(CustomerRefundID bigint IDENTITY PRIMARY KEY,CompanyID bigint NOT NULL REFERENCES core.Company(CompanyID),PostDeliveryReturnID bigint NOT NULL UNIQUE REFERENCES ops.PostDeliveryReturn(PostDeliveryReturnID),ShipmentID bigint NOT NULL REFERENCES ops.Shipment(ShipmentID),FinancialAccountID bigint NOT NULL REFERENCES fin.FinancialAccount(FinancialAccountID),Amount decimal(18,2) NOT NULL CHECK(Amount>0),Method nvarchar(30) NOT NULL CHECK(Method IN(N'CASH',N'BANK_TRANSFER')),Reference nvarchar(100) NOT NULL,RequestID uniqueidentifier NOT NULL,PayloadHash binary(32) NOT NULL,RefundedByUserID bigint NOT NULL REFERENCES sec.AppUser(UserID),RefundedAt datetime2(0) NOT NULL DEFAULT SYSUTCDATETIME(),CONSTRAINT UQ_CustomerRefund_Request UNIQUE(CompanyID,RequestID));
IF OBJECT_ID(N'fin.ApiCustomerRefundRecovery') IS NULL CREATE TABLE fin.ApiCustomerRefundRecovery(CustomerRefundID bigint NOT NULL PRIMARY KEY REFERENCES ops.CustomerRefund(CustomerRefundID),FinancialAccountID bigint NOT NULL REFERENCES fin.FinancialAccount(FinancialAccountID),Amount decimal(18,2) NOT NULL,CoveredAmount decimal(18,2) NOT NULL DEFAULT 0,ReservedAmount decimal(18,2) NOT NULL DEFAULT 0,RecoveredAmount decimal(18,2) NOT NULL DEFAULT 0,CONSTRAINT CK_CustomerRefundRecovery_Balance CHECK(Amount>0 AND CoveredAmount>=0 AND ReservedAmount>=0 AND RecoveredAmount>=0 AND CoveredAmount+ReservedAmount+RecoveredAmount<=Amount));
IF OBJECT_ID(N'fin.ApiCustomerRefundReservation') IS NULL CREATE TABLE fin.ApiCustomerRefundReservation(CustomerRefundID bigint NOT NULL REFERENCES fin.ApiCustomerRefundRecovery(CustomerRefundID),SettlementID bigint NOT NULL REFERENCES fin.Settlement(SettlementID),Amount decimal(18,2) NOT NULL CHECK(Amount>0),Status nvarchar(20) NOT NULL CHECK(Status IN(N'RESERVED',N'RELEASED',N'FINALISED')),CONSTRAINT PK_CustomerRefundReservation PRIMARY KEY(CustomerRefundID,SettlementID));
IF OBJECT_ID(N'fin.ApiCustomerRefundCoverage') IS NULL CREATE TABLE fin.ApiCustomerRefundCoverage(CustomerRefundID bigint NOT NULL REFERENCES fin.ApiCustomerRefundRecovery(CustomerRefundID),SettlementID bigint NOT NULL REFERENCES fin.Settlement(SettlementID),Amount decimal(18,2) NOT NULL CHECK(Amount>0),CONSTRAINT PK_CustomerRefundCoverage PRIMARY KEY(CustomerRefundID,SettlementID));
GO
CREATE OR ALTER PROCEDURE fin.usp_ApiCustomerRefund_CoverUnpaid @CompanyID bigint,@ActorID bigint,@RefundID bigint
AS
BEGIN
 SET NOCOUNT ON;SET XACT_ABORT ON;IF @@TRANCOUNT=0 THROW 60402,'Coverage requires an ambient transaction.',1;
 DECLARE @shipment bigint,@account bigint,@ledger bigint,@id bigint;
 SELECT @shipment=ShipmentID,@account=FinancialAccountID FROM ops.CustomerRefund WHERE CustomerRefundID=@RefundID AND CompanyID=@CompanyID;
 SELECT @ledger=LedgerEntryID FROM fin.LedgerEntry WHERE FinancialAccountID=@account AND SourceEventCode=N'POST_DELIVERY_CUSTOMER_REFUND' AND SourceEventID=@RefundID AND IsReversed=0;
 IF @shipment IS NULL OR @ledger IS NULL THROW 60402,'Customer refund debit is unavailable.',1;
 -- Reduce unpaid approved claims first. Already paid claims are preserved; debt carries forward.
 DECLARE @remaining decimal(18,2)=(SELECT Amount-CoveredAmount-ReservedAmount-RecoveredAmount FROM fin.ApiCustomerRefundRecovery WHERE CustomerRefundID=@RefundID),@capacity decimal(18,2),@take decimal(18,2),@old nvarchar(30),@next nvarchar(30),@paid decimal(18,2),@grossSource decimal(18,2);
 DECLARE ac CURSOR LOCAL FAST_FORWARD FOR SELECT DISTINCT s.SettlementID FROM fin.Settlement s JOIN fin.SettlementLine sl ON sl.SettlementID=s.SettlementID WHERE sl.ShipmentID=@shipment AND sl.LineTypeCode=N'COD_COLLECTION' AND s.StatusCode IN(N'APPROVED',N'PARTIALLY_PAID') AND s.FinancialAccountID=@account ORDER BY s.SettlementID;
 OPEN ac;FETCH NEXT FROM ac INTO @id;WHILE @@FETCH_STATUS=0 AND @remaining>0 BEGIN
 SELECT @capacity=s.NetAmount-v.PaidAmount,@paid=v.PaidAmount,@old=s.StatusCode FROM fin.Settlement s JOIN fin.vw_Phase4_SettlementPaid v ON v.SettlementID=s.SettlementID WHERE s.SettlementID=@id;
 SELECT @grossSource=SUM(Amount) FROM fin.SettlementLine WHERE SettlementID=@id AND ShipmentID=@shipment AND LineTypeCode=N'COD_COLLECTION';
 SET @take=CASE WHEN @remaining<@capacity THEN @remaining ELSE @capacity END;IF @take>@grossSource SET @take=@grossSource;
 IF @take>0 BEGIN
 IF EXISTS(SELECT 1 FROM fin.ApiCustomerRefundCoverage WHERE CustomerRefundID=@RefundID AND SettlementID=@id) UPDATE fin.ApiCustomerRefundCoverage SET Amount=Amount+@take WHERE CustomerRefundID=@RefundID AND SettlementID=@id;ELSE INSERT fin.ApiCustomerRefundCoverage VALUES(@RefundID,@id,@take);
 IF EXISTS(SELECT 1 FROM fin.SettlementLine WHERE SettlementID=@id AND LedgerEntryID=@ledger) UPDATE fin.SettlementLine SET Amount=Amount+@take WHERE SettlementID=@id AND LedgerEntryID=@ledger;ELSE INSERT fin.SettlementLine(SettlementID,ShipmentID,LedgerEntryID,LineTypeCode,Amount) VALUES(@id,@shipment,@ledger,N'CUSTOMER_REFUND',@take);
 UPDATE fin.Settlement SET AdjustmentAmount=AdjustmentAmount-@take,NetAmount=NetAmount-@take,StatusCode=CASE WHEN NetAmount-@take=@paid THEN N'PAID' WHEN @paid=0 THEN N'APPROVED' ELSE N'PARTIALLY_PAID' END WHERE SettlementID=@id;
 SELECT @next=StatusCode FROM fin.Settlement WHERE SettlementID=@id;
 INSERT fin.SettlementApprovalHistory(SettlementID,FromStatus,ToStatus,ActionCode,ActorUserID,Reason) VALUES(@id,@old,@next,N'CUSTOMER_REFUND',@ActorID,N'Customer refund offset against unpaid merchant claim');
 DECLARE @audit nvarchar(max)=(SELECT @RefundID AS customerRefundId,@take AS deduction FOR JSON PATH,WITHOUT_ARRAY_WRAPPER);
 INSERT admin.AuditLog(CompanyID,UserID,EntityType,EntityID,ActionCode,NewValueJson) VALUES(@CompanyID,@ActorID,N'fin.Settlement',CONVERT(nvarchar(100),@id),N'CUSTOMER_REFUND',@audit);
 UPDATE fin.ApiCustomerRefundRecovery SET CoveredAmount=CoveredAmount+@take WHERE CustomerRefundID=@RefundID;SET @remaining=@remaining-@take;
 END;FETCH NEXT FROM ac INTO @id;END;CLOSE ac;DEALLOCATE ac;
END;
GO
CREATE OR ALTER PROCEDURE fin.usp_ApiCustomerRefund_Apply @CompanyID bigint,@ActorID bigint,@RefundID bigint
AS
BEGIN
 SET NOCOUNT ON;SET XACT_ABORT ON;
 IF @@TRANCOUNT=0 THROW 60402,'Refund requires an ambient transaction.',1;
 DECLARE @shipment bigint,@account bigint,@amount decimal(18,2),@ledger bigint;
 SELECT @shipment=ShipmentID,@account=FinancialAccountID,@amount=Amount FROM ops.CustomerRefund WHERE CustomerRefundID=@RefundID AND CompanyID=@CompanyID;
 IF @shipment IS NULL THROW 60400,'Refund not found.',1;
 IF EXISTS(SELECT 1 FROM fin.ApiCustomerRefundRecovery WHERE CustomerRefundID=@RefundID) THROW 60402,'Refund already posted.',1;
 -- Cancel obsolete draft reservations through the existing audited transition.
 DECLARE @id bigint,@version binary(8);
 DECLARE pc CURSOR LOCAL FAST_FORWARD FOR SELECT DISTINCT p.PaymentID FROM fin.Payment p JOIN fin.PaymentAllocation pa ON pa.PaymentID=p.PaymentID JOIN fin.SettlementLine sl ON sl.SettlementID=pa.SettlementID WHERE sl.ShipmentID=@shipment AND sl.LineTypeCode=N'COD_COLLECTION' AND p.StatusCode=N'DRAFT' AND p.FinancialAccountID=@account;
 OPEN pc;FETCH NEXT FROM pc INTO @id;WHILE @@FETCH_STATUS=0 BEGIN
 SELECT @version=RowVersion FROM fin.Payment WHERE PaymentID=@id;
 EXEC ops.usp_ApiFinance_Transition @CompanyID,@ActorID,N'payments',@id,N'cancel',N'Customer return: obsolete draft payment',@version;
 FETCH NEXT FROM pc INTO @id;END;CLOSE pc;DEALLOCATE pc;
 DECLARE sc CURSOR LOCAL FAST_FORWARD FOR SELECT DISTINCT s.SettlementID FROM fin.Settlement s JOIN fin.SettlementLine sl ON sl.SettlementID=s.SettlementID WHERE sl.ShipmentID=@shipment AND sl.LineTypeCode=N'COD_COLLECTION' AND s.StatusCode=N'DRAFT' AND s.FinancialAccountID=@account;
 OPEN sc;FETCH NEXT FROM sc INTO @id;WHILE @@FETCH_STATUS=0 BEGIN
 SELECT @version=RowVersion FROM fin.Settlement WHERE SettlementID=@id;
 EXEC ops.usp_ApiFinance_Transition @CompanyID,@ActorID,N'settlements',@id,N'cancel',N'Customer return: rebuild settlement with refund deduction',@version;
 FETCH NEXT FROM sc INTO @id;END;CLOSE sc;DEALLOCATE sc;
 EXEC sys.sp_set_session_context @key=N'AppUserID',@value=@ActorID;
 INSERT fin.LedgerEntry(FinancialAccountID,ShipmentID,EntryTypeCode,DebitAmount,CreditAmount,ReferenceType,ReferenceID,PostedByUserID,SourceEventCode,SourceEventID) VALUES(@account,@shipment,N'ADJUSTMENT',@amount,0,N'CUSTOMER_REFUND',@RefundID,@ActorID,N'POST_DELIVERY_CUSTOMER_REFUND',@RefundID);SET @ledger=SCOPE_IDENTITY();
 INSERT fin.ApiCustomerRefundRecovery(CustomerRefundID,FinancialAccountID,Amount) VALUES(@RefundID,@account,@amount);
 EXEC fin.usp_ApiCustomerRefund_CoverUnpaid @CompanyID,@ActorID,@RefundID;
END;
GO
CREATE OR ALTER PROCEDURE ops.usp_ApiPostReturn_Mutate
 @CompanyID bigint,@ActorID bigint,@ShipmentID bigint,@ReturnID bigint=NULL,@ExpectedVersion binary(8),@Action nvarchar(20),@ReasonCode nvarchar(50)=NULL,@Notes nvarchar(1000)=NULL,@HolderType nvarchar(20)=NULL,@HolderID bigint=NULL,@WarehouseID bigint=NULL,@Amount decimal(18,2)=NULL,@Method nvarchar(30)=NULL,@Reference nvarchar(100)=NULL,@RequestID uniqueidentifier=NULL
AS
BEGIN
 SET NOCOUNT ON;SET XACT_ABORT ON;
 BEGIN TRY BEGIN TRAN;
 IF NOT EXISTS(SELECT 1 FROM core.Company WITH(UPDLOCK,HOLDLOCK) WHERE CompanyID=@CompanyID AND IsActive=1) THROW 60402,'Company inactive.',1;
 IF NOT EXISTS(SELECT 1 FROM sec.AppUser WHERE CompanyID=@CompanyID AND UserID=@ActorID AND IsActive=1) THROW 60400,'Actor not found.',1;
 EXEC sys.sp_set_session_context @key=N'AppUserID',@value=@ActorID;
 DECLARE @branch bigint,@merchant bigint,@shipStatus nvarchar(40),@version binary(8),@location nvarchar(30),@status nvarchar(30),@next nvarchar(30),@newShip nvarchar(40),@source bigint,@pickup bigint,@courier bigint,@agent bigint,@now datetime2(0)=SYSUTCDATETIME(),@replay bit=0;
 SELECT @branch=BranchID,@merchant=MerchantID,@shipStatus=CurrentStatusCode,@version=RowVersion,@location=CurrentLocationType FROM ops.Shipment WITH(UPDLOCK,HOLDLOCK) WHERE ShipmentID=@ShipmentID AND CompanyID=@CompanyID;
 IF @branch IS NULL THROW 60400,'Shipment not found.',1;
 IF @Action<>N'REQUEST' BEGIN
 SELECT @status=StatusCode FROM ops.PostDeliveryReturn WITH(UPDLOCK,HOLDLOCK) WHERE PostDeliveryReturnID=@ReturnID AND ShipmentID=@ShipmentID;
 IF @status IS NULL THROW 60400,'Return not found.',1;
 IF NOT EXISTS(SELECT 1 FROM ops.ApiPostReturnContext WHERE PostDeliveryReturnID=@ReturnID) THROW 60402,'Legacy returns require migration.',1;END;
 DECLARE @hash binary(32)=HASHBYTES('SHA2_256',(SELECT @ShipmentID AS shipmentId,@ReturnID AS returnId,@Amount AS amount,@Method AS method,@Reference AS reference FOR JSON PATH,WITHOUT_ARRAY_WRAPPER));
 IF @Action=N'REFUND' AND EXISTS(SELECT 1 FROM ops.CustomerRefund WHERE CompanyID=@CompanyID AND RequestID=@RequestID) BEGIN
 IF NOT EXISTS(SELECT 1 FROM ops.CustomerRefund WHERE CompanyID=@CompanyID AND RequestID=@RequestID AND PayloadHash=@hash) THROW 60402,'Refund request key conflicts.',1;
 COMMIT;EXEC sys.sp_set_session_context @key=N'AppUserID',@value=NULL;SELECT @ReturnID AS ID,CAST(1 AS bit) AS Replayed;RETURN;END;
 IF @version<>@ExpectedVersion THROW 60403,'Shipment version is stale.',1;
 IF NOT EXISTS(SELECT 1 FROM core.Branch WHERE CompanyID=@CompanyID AND BranchID=@branch AND IsActive=1) THROW 60402,'Branch inactive.',1;
 SET @newShip=@shipStatus;
 IF @Action=N'REQUEST' BEGIN
 IF @shipStatus<>N'DELIVERED' OR @location<>N'CUSTOMER' OR NOT EXISTS(SELECT 1 FROM ops.CustodyHistory WHERE ShipmentID=@ShipmentID AND ToAt IS NULL AND HolderType=N'CUSTOMER') THROW 60402,'Only delivered customer-held shipments can be returned.',1;
 IF EXISTS(SELECT 1 FROM ops.PostDeliveryReturn WHERE ShipmentID=@ShipmentID AND StatusCode NOT IN(N'REJECTED',N'CANCELLED')) THROW 60402,'A return already exists.',1;
 IF NULLIF(LTRIM(RTRIM(@ReasonCode)),N'') IS NULL OR NULLIF(LTRIM(RTRIM(@Notes)),N'') IS NULL THROW 60401,'Reason and notes required.',1;
 SELECT @source=AssignmentID FROM ops.Assignment WHERE ShipmentID=@ShipmentID AND StatusCode=N'CONFIRMED';IF @source IS NULL THROW 60402,'Original confirmed assignment missing.',1;
 INSERT ops.PostDeliveryReturn(ShipmentID,ReasonCode,ReasonNotes,StatusCode,RequestedByUserID) VALUES(@ShipmentID,@ReasonCode,@Notes,N'REQUESTED',@ActorID);SET @ReturnID=SCOPE_IDENTITY();
 INSERT ops.ApiPostReturnContext VALUES(@ReturnID,@source);SET @next=N'REQUESTED';
 END ELSE IF @Action IN(N'CANCEL',N'CANCEL_PICKUP') BEGIN
 IF NULLIF(LTRIM(RTRIM(@Notes)),N'') IS NULL THROW 60401,'Cancellation reason required.',1;
 IF @shipStatus<>N'DELIVERED' OR @location<>N'CUSTOMER' OR NOT EXISTS(SELECT 1 FROM ops.CustodyHistory WHERE ShipmentID=@ShipmentID AND HolderType=N'CUSTOMER' AND ToAt IS NULL) THROW 60402,'Only customer-held returns before physical pickup can be cancelled.',1;
 IF (@Action=N'CANCEL_PICKUP' AND @status<>N'PICKUP_ASSIGNED') OR (@Action=N'CANCEL' AND @status NOT IN(N'REQUESTED',N'APPROVED',N'PICKUP_ASSIGNED')) THROW 60402,'Return is not eligible for cancellation.',1;
 IF @status=N'PICKUP_ASSIGNED' BEGIN
 UPDATE ops.ReturnPickupAssignment SET StatusCode=N'CANCELLED' WHERE PostDeliveryReturnID=@ReturnID AND StatusCode=N'ASSIGNED' AND ReceivedAt IS NULL;IF @@ROWCOUNT<>1 THROW 60402,'Pending pickup assignment is inconsistent.',1;
 END;
 SET @next=IIF(@Action=N'CANCEL_PICKUP',N'APPROVED',N'CANCELLED');UPDATE ops.PostDeliveryReturn SET StatusCode=@next,ClosedAt=CASE WHEN @next=N'CANCELLED' THEN @now END WHERE PostDeliveryReturnID=@ReturnID;
 END ELSE IF @Action IN(N'APPROVE',N'REJECT') BEGIN
 IF @status<>N'REQUESTED' THROW 60402,'Only requested returns can be reviewed.',1;
 IF @Action=N'REJECT' AND NULLIF(LTRIM(RTRIM(@Notes)),N'') IS NULL THROW 60401,'Rejection reason required.',1;
 SET @next=IIF(@Action=N'APPROVE',N'APPROVED',N'REJECTED');UPDATE ops.PostDeliveryReturn SET StatusCode=@next,ApprovedByUserID=@ActorID,ApprovedAt=@now WHERE PostDeliveryReturnID=@ReturnID;
 END ELSE IF @Action=N'ASSIGN' BEGIN
 IF @status<>N'APPROVED' THROW 60402,'Return must be approved.',1;
 IF @HolderType=N'COURIER' BEGIN
 IF NOT EXISTS(SELECT 1 FROM party.Courier c WHERE c.CourierID=@HolderID AND c.CompanyID=@CompanyID AND c.BranchID=@branch AND c.IsActive=1) THROW 60402,'Courier is not active in this branch.',1;
 IF NOT EXISTS(SELECT 1 FROM party.CourierCoverage c JOIN ops.Shipment s ON s.GovernorateID=c.GovernorateID AND (c.AreaID IS NULL OR c.AreaID=s.AreaID) WHERE s.ShipmentID=@ShipmentID AND c.CourierID=@HolderID AND c.IsActive=1) THROW 60402,'Courier does not cover the shipment region.',1;SET @courier=@HolderID;
 END ELSE IF @HolderType=N'AGENT' BEGIN
 IF NOT EXISTS(SELECT 1 FROM party.Agent a JOIN party.AgentBranch b ON b.AgentID=a.AgentID WHERE a.AgentID=@HolderID AND a.CompanyID=@CompanyID AND a.IsActive=1 AND b.BranchID=@branch AND b.IsActive=1) THROW 60402,'Agent is not active in this branch.',1;
 IF NOT EXISTS(SELECT 1 FROM party.AgentCoverage c JOIN ops.Shipment s ON s.GovernorateID=c.GovernorateID AND (c.AreaID IS NULL OR c.AreaID=s.AreaID) WHERE s.ShipmentID=@ShipmentID AND c.AgentID=@HolderID AND c.IsActive=1) THROW 60402,'Agent does not cover the shipment region.',1;SET @agent=@HolderID;
 END ELSE THROW 60401,'Invalid pickup holder.',1;
 INSERT ops.ReturnPickupAssignment(PostDeliveryReturnID,CourierID,AgentID,StatusCode,AssignedByUserID) VALUES(@ReturnID,@courier,@agent,N'ASSIGNED',@ActorID);SET @next=N'PICKUP_ASSIGNED';UPDATE ops.PostDeliveryReturn SET StatusCode=@next WHERE PostDeliveryReturnID=@ReturnID;
 END ELSE IF @Action=N'PICKUP' BEGIN
 IF @status<>N'PICKUP_ASSIGNED' OR @location<>N'CUSTOMER' THROW 60402,'Pickup requires assigned return with customer custody.',1;
 SELECT @pickup=ReturnPickupAssignmentID,@courier=CourierID,@agent=AgentID FROM ops.ReturnPickupAssignment WHERE PostDeliveryReturnID=@ReturnID AND StatusCode=N'ASSIGNED';IF @pickup IS NULL THROW 60402,'Pickup assignment missing.',1;
 IF @courier IS NOT NULL AND NOT EXISTS(SELECT 1 FROM party.Courier WHERE CourierID=@courier AND CompanyID=@CompanyID AND BranchID=@branch AND IsActive=1) THROW 60402,'Pickup courier is inactive or changed branch.',1;
 IF @agent IS NOT NULL AND NOT EXISTS(SELECT 1 FROM party.Agent a JOIN party.AgentBranch b ON b.AgentID=a.AgentID WHERE a.AgentID=@agent AND a.CompanyID=@CompanyID AND a.IsActive=1 AND b.BranchID=@branch AND b.IsActive=1) THROW 60402,'Pickup agent is inactive or changed branch.',1;
 IF @courier IS NOT NULL AND NOT EXISTS(SELECT 1 FROM party.CourierCoverage c JOIN ops.Shipment s ON s.GovernorateID=c.GovernorateID AND (c.AreaID IS NULL OR c.AreaID=s.AreaID) WHERE s.ShipmentID=@ShipmentID AND c.CourierID=@courier AND c.IsActive=1) THROW 60402,'Pickup courier coverage changed.',1;
 IF @agent IS NOT NULL AND NOT EXISTS(SELECT 1 FROM party.AgentCoverage c JOIN ops.Shipment s ON s.GovernorateID=c.GovernorateID AND (c.AreaID IS NULL OR c.AreaID=s.AreaID) WHERE s.ShipmentID=@ShipmentID AND c.AgentID=@agent AND c.IsActive=1) THROW 60402,'Pickup agent coverage changed.',1;
 UPDATE ops.CustodyHistory SET ToAt=@now WHERE ShipmentID=@ShipmentID AND ToAt IS NULL AND HolderType=N'CUSTOMER';IF @@ROWCOUNT<>1 THROW 60402,'Customer custody inconsistent.',1;
 INSERT ops.CustodyHistory(ShipmentID,HolderType,CourierID,AgentID,FromAt,ConfirmedByUserID) VALUES(@ShipmentID,IIF(@courier IS NULL,N'AGENT',N'COURIER'),@courier,@agent,@now,@ActorID);
 UPDATE ops.ReturnPickupAssignment SET StatusCode=N'RECEIVED',ReceivedAt=@now WHERE ReturnPickupAssignmentID=@pickup;SET @next=N'PICKED_UP';SET @newShip=N'RETURN_IN_PROGRESS';SET @location=IIF(@courier IS NULL,N'AGENT',N'COURIER');UPDATE ops.PostDeliveryReturn SET StatusCode=@next WHERE PostDeliveryReturnID=@ReturnID;
 END ELSE IF @Action=N'RECEIVE' BEGIN
 IF @status<>N'PICKED_UP' OR @location NOT IN(N'COURIER',N'AGENT') THROW 60402,'Pickup required before warehouse receipt.',1;
 IF NOT EXISTS(SELECT 1 FROM core.Warehouse WHERE WarehouseID=@WarehouseID AND BranchID=@branch AND IsActive=1) THROW 60402,'Warehouse must be active in the shipment branch.',1;
 IF NOT EXISTS(SELECT 1 FROM ops.CustodyHistory c JOIN ops.ReturnPickupAssignment p ON p.PostDeliveryReturnID=@ReturnID AND p.StatusCode=N'RECEIVED' WHERE c.ShipmentID=@ShipmentID AND c.ToAt IS NULL AND ((c.HolderType=N'COURIER' AND c.CourierID=p.CourierID) OR (c.HolderType=N'AGENT' AND c.AgentID=p.AgentID))) THROW 60402,'Pickup assignee and custody mismatch.',1;
 UPDATE ops.CustodyHistory SET ToAt=@now WHERE ShipmentID=@ShipmentID AND ToAt IS NULL AND HolderType IN(N'COURIER',N'AGENT');IF @@ROWCOUNT<>1 THROW 60402,'Pickup custody inconsistent.',1;
 INSERT ops.CustodyHistory(ShipmentID,HolderType,WarehouseID,FromAt,ConfirmedByUserID) VALUES(@ShipmentID,N'WAREHOUSE',@WarehouseID,@now,@ActorID);SET @next=N'AT_WAREHOUSE';SET @newShip=N'RETURNED_TO_WAREHOUSE';SET @location=N'WAREHOUSE';UPDATE ops.PostDeliveryReturn SET StatusCode=@next WHERE PostDeliveryReturnID=@ReturnID;
 END ELSE IF @Action=N'COMPLETE' BEGIN
 IF @status<>N'AT_WAREHOUSE' OR @location<>N'WAREHOUSE' THROW 60402,'Warehouse receipt required before merchant return.',1;
 IF NOT EXISTS(SELECT 1 FROM ops.CustodyHistory c JOIN core.Warehouse w ON w.WarehouseID=c.WarehouseID WHERE c.ShipmentID=@ShipmentID AND c.ToAt IS NULL AND c.HolderType=N'WAREHOUSE' AND w.BranchID=@branch AND w.IsActive=1) THROW 60402,'Return warehouse is inactive or inconsistent.',1;
 UPDATE ops.CustodyHistory SET ToAt=@now WHERE ShipmentID=@ShipmentID AND ToAt IS NULL AND HolderType=N'WAREHOUSE';IF @@ROWCOUNT<>1 THROW 60402,'Warehouse custody inconsistent.',1;
 INSERT ops.CustodyHistory(ShipmentID,HolderType,FromAt,ConfirmedByUserID) VALUES(@ShipmentID,N'RETURNED_TO_MERCHANT',@now,@ActorID);SET @next=N'RETURNED_TO_MERCHANT';SET @newShip=N'RETURNED_TO_MERCHANT';SET @location=N'RETURNED_TO_MERCHANT';
 IF NOT EXISTS(SELECT 1 FROM ops.CollectionTransaction WHERE ShipmentID=@ShipmentID AND StatusCode=N'CONFIRMED' AND Amount>0 AND ReversalOfCollectionID IS NULL) SET @next=N'CLOSED';
 UPDATE ops.PostDeliveryReturn SET StatusCode=@next,ClosedAt=CASE WHEN @next=N'CLOSED' THEN @now END WHERE PostDeliveryReturnID=@ReturnID;
 END ELSE IF @Action=N'REFUND' BEGIN
 IF @status<>N'RETURNED_TO_MERCHANT' OR @shipStatus<>N'RETURNED_TO_MERCHANT' THROW 60402,'Physical return must be completed before customer refund.',1;
 DECLARE @actual decimal(18,2)=(SELECT SUM(Amount) FROM ops.CollectionTransaction WHERE ShipmentID=@ShipmentID AND StatusCode=N'CONFIRMED' AND PaymentMethodCode=N'CASH' AND ReversalOfCollectionID IS NULL),@snapshot decimal(18,2)=(SELECT CollectedAmount FROM fin.FinancialSnapshot WHERE ShipmentID=@ShipmentID),@account bigint;
 IF @Amount IS NULL OR @Amount<=0 OR @Amount<>COALESCE(@actual,0) OR @snapshot<>@actual THROW 60402,'Refund must equal actual confirmed goods collections; reconcile differences first.',1;
 IF @Method NOT IN(N'CASH',N'BANK_TRANSFER') OR NULLIF(LTRIM(RTRIM(@Reference)),N'') IS NULL OR @RequestID IS NULL OR @RequestID='00000000-0000-0000-0000-000000000000' THROW 60401,'Refund method, evidence and key required.',1;
 SELECT @account=FinancialAccountID FROM fin.FinancialAccount WHERE CompanyID=@CompanyID AND MerchantID=@merchant AND AccountTypeCode=N'MERCHANT_PAYABLE' AND IsActive=1 AND StatusCode=N'OPEN';IF @account IS NULL THROW 60402,'Merchant account unavailable.',1;
 INSERT ops.CustomerRefund(CompanyID,PostDeliveryReturnID,ShipmentID,FinancialAccountID,Amount,Method,Reference,RequestID,PayloadHash,RefundedByUserID) VALUES(@CompanyID,@ReturnID,@ShipmentID,@account,@Amount,@Method,@Reference,@RequestID,@hash,@ActorID);DECLARE @refund bigint=SCOPE_IDENTITY();
 EXEC fin.usp_ApiCustomerRefund_Apply @CompanyID,@ActorID,@refund;
 SET @next=N'CLOSED';UPDATE ops.PostDeliveryReturn SET StatusCode=@next,ClosedAt=@now WHERE PostDeliveryReturnID=@ReturnID;
 END ELSE THROW 60401,'Invalid return action.',1;
 UPDATE ops.Shipment SET CurrentStatusCode=@newShip,CurrentLocationType=@location WHERE ShipmentID=@ShipmentID;
 IF @Action=N'COMPLETE' EXEC fin.usp_ApiShippingCharge_Ensure @CompanyID=@CompanyID,@ActorID=@ActorID,@ShipmentID=@ShipmentID,@FinalizeMerchant=1;
 INSERT ops.ApiPostReturnHistory(PostDeliveryReturnID,ActionCode,FromStatus,ToStatus,ActorID,Notes) VALUES(@ReturnID,@Action,@status,@next,@ActorID,@Notes);
 IF @newShip<>@shipStatus INSERT ops.ShipmentStatusHistory(ShipmentID,FromStatusCode,ToStatusCode,ChangedByUserID,BranchID,Notes) VALUES(@ShipmentID,@shipStatus,@newShip,@ActorID,@branch,N'Post-delivery return: '+@Action);
 DECLARE @json nvarchar(max)=(SELECT @ShipmentID AS shipmentId,@ReturnID AS returnId,@next AS status,@Amount AS refundAmount FOR JSON PATH,WITHOUT_ARRAY_WRAPPER);
 INSERT admin.AuditLog(CompanyID,UserID,BranchID,EntityType,EntityID,ActionCode,NewValueJson) VALUES(@CompanyID,@ActorID,@branch,N'ops.PostDeliveryReturn',CONVERT(nvarchar(100),@ReturnID),@Action,@json);
 COMMIT;EXEC sys.sp_set_session_context @key=N'AppUserID',@value=NULL;SELECT @ReturnID AS ID,@replay AS Replayed;
 END TRY BEGIN CATCH IF XACT_STATE()<>0 ROLLBACK;EXEC sys.sp_set_session_context @key=N'AppUserID',@value=NULL;THROW;END CATCH
END;
GO
CREATE OR ALTER PROCEDURE ops.usp_ApiPostReturn_Read @CompanyID bigint,@ShipmentID bigint,@ReturnID bigint=NULL
AS
BEGIN
 SET NOCOUNT ON;SET XACT_ABORT ON;
 BEGIN TRY BEGIN TRAN;
 DECLARE @lock bigint,@version binary(8),@json nvarchar(max);SELECT @lock=CompanyID FROM core.Company WITH(UPDLOCK,HOLDLOCK) WHERE CompanyID=@CompanyID;
 SELECT @version=RowVersion FROM ops.Shipment WHERE CompanyID=@CompanyID AND ShipmentID=@ShipmentID;IF @version IS NULL BEGIN COMMIT;RETURN;END;
 IF @ReturnID IS NOT NULL AND NOT EXISTS(SELECT 1 FROM ops.PostDeliveryReturn WHERE PostDeliveryReturnID=@ReturnID AND ShipmentID=@ShipmentID) BEGIN COMMIT;RETURN;END;
 SELECT @json=(SELECT r.PostDeliveryReturnID AS id,r.ShipmentID AS shipmentId,r.StatusCode AS status,r.ReasonCode AS reasonCode,r.ReasonNotes AS notes,r.RequestedByUserID AS requestedBy,r.RequestedAt AS requestedAt,r.ApprovedByUserID AS reviewedBy,r.ApprovedAt AS reviewedAt,r.ClosedAt AS closedAt,
 JSON_QUERY(COALESCE((SELECT ReturnPickupAssignmentID AS id,CourierID AS courierId,AgentID AS agentId,StatusCode AS status,AssignedByUserID AS assignedBy,AssignedAt AS assignedAt,ReceivedAt AS receivedAt FROM ops.ReturnPickupAssignment WHERE PostDeliveryReturnID=r.PostDeliveryReturnID ORDER BY ReturnPickupAssignmentID FOR JSON PATH),N'[]')) AS pickups,
 JSON_QUERY(COALESCE((SELECT ActionCode AS action,FromStatus AS previousStatus,ToStatus AS status,ActorID AS actorId,Notes AS notes,OccurredAt AS occurredAt FROM ops.ApiPostReturnHistory WHERE PostDeliveryReturnID=r.PostDeliveryReturnID ORDER BY ID FOR JSON PATH),N'[]')) AS history,
 JSON_QUERY((SELECT f.CustomerRefundID AS id,f.Amount AS amount,f.Method AS method,f.Reference AS reference,f.RefundedByUserID AS refundedBy,f.RefundedAt AS refundedAt,q.CoveredAmount AS deductedFromUnpaidSettlements,q.ReservedAmount AS reservedRecovery,q.RecoveredAmount AS recoveredFromFutureSettlements,q.Amount-q.CoveredAmount-q.ReservedAmount-q.RecoveredAmount AS remainingRecovery FROM ops.CustomerRefund f JOIN fin.ApiCustomerRefundRecovery q ON q.CustomerRefundID=f.CustomerRefundID WHERE f.PostDeliveryReturnID=r.PostDeliveryReturnID FOR JSON PATH,WITHOUT_ARRAY_WRAPPER)) AS refund
 FROM ops.PostDeliveryReturn r WHERE r.ShipmentID=@ShipmentID AND (@ReturnID IS NULL OR r.PostDeliveryReturnID=@ReturnID) ORDER BY r.PostDeliveryReturnID FOR JSON PATH);
 IF @ReturnID IS NOT NULL SET @json=JSON_QUERY(@json,'$[0]');
 COMMIT;SELECT COALESCE(@json,N'[]') AS Json,@version AS RowVersion;
 END TRY BEGIN CATCH IF XACT_STATE()<>0 ROLLBACK;THROW;END CATCH
END;
GO
INSERT sec.Permission(PermissionCode,Description) SELECT p.code,p.code FROM(VALUES(N'OPS_POST_RETURNS_READ'),(N'OPS_POST_RETURNS_REQUEST'),(N'OPS_POST_RETURNS_REVIEW'),(N'OPS_POST_RETURNS_ASSIGN'),(N'OPS_POST_RETURNS_PICKUP'),(N'OPS_POST_RETURNS_RECEIVE'),(N'OPS_POST_RETURNS_COMPLETE'),(N'FIN_CUSTOMER_REFUNDS_CREATE'),(N'OPS_POST_RETURNS_CANCEL'),(N'OPS_POST_RETURNS_CANCEL_PICKUP'))p(code) WHERE NOT EXISTS(SELECT 1 FROM sec.Permission WHERE PermissionCode=p.code);
GRANT EXECUTE ON ops.usp_ApiPostReturn_Read TO logistics_auth_runtime;
GRANT EXECUTE ON ops.usp_ApiPostReturn_Mutate TO logistics_auth_runtime;
DENY SELECT,INSERT,UPDATE,DELETE ON ops.CustomerRefund TO logistics_auth_runtime;
DENY SELECT,INSERT,UPDATE,DELETE ON ops.ApiPostReturnContext TO logistics_auth_runtime;
DENY SELECT,INSERT,UPDATE,DELETE ON ops.ApiPostReturnHistory TO logistics_auth_runtime;
DENY INSERT,UPDATE,DELETE ON ops.PostDeliveryReturn TO logistics_auth_runtime;
DENY INSERT,UPDATE,DELETE ON ops.ReturnPickupAssignment TO logistics_auth_runtime;
GO





