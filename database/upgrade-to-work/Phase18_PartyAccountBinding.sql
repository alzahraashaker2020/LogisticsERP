IF DB_NAME()<>N'LogisticsERP_Test' THROW 61007,'Wrong work upgrade target.',1;
GO
SET QUOTED_IDENTIFIER ON;SET ANSI_NULLS ON;SET XACT_ABORT ON;
IF DB_NAME()<>N'LogisticsERP_Test' THROW 60601,'Deploy only to integration database.',1;
IF OBJECT_ID(N'sec.ApiUserPartyAccess') IS NULL BEGIN
 CREATE TABLE sec.ApiUserPartyAccess(UserID bigint NOT NULL PRIMARY KEY REFERENCES sec.AppUser(UserID),CompanyID bigint NOT NULL REFERENCES core.Company(CompanyID),PartyType nvarchar(20) NOT NULL CHECK(PartyType IN(N'COURIER',N'AGENT')),CourierID bigint NULL REFERENCES party.Courier(CourierID),AgentID bigint NULL REFERENCES party.Agent(AgentID),IsActive bit NOT NULL DEFAULT 1,CreatedBy bigint NOT NULL REFERENCES sec.AppUser(UserID),CreatedAt datetime2(7) NOT NULL DEFAULT SYSUTCDATETIME(),ModifiedBy bigint NOT NULL REFERENCES sec.AppUser(UserID),ModifiedAt datetime2(7) NOT NULL DEFAULT SYSUTCDATETIME(),RowVersion rowversion,CONSTRAINT CK_UserPartyAccess_Party CHECK((PartyType=N'COURIER' AND CourierID IS NOT NULL AND AgentID IS NULL) OR (PartyType=N'AGENT' AND AgentID IS NOT NULL AND CourierID IS NULL)));
 CREATE UNIQUE INDEX UX_UserPartyAccess_Courier ON sec.ApiUserPartyAccess(CourierID) WHERE CourierID IS NOT NULL AND IsActive=1;
 CREATE UNIQUE INDEX UX_UserPartyAccess_Agent ON sec.ApiUserPartyAccess(AgentID) WHERE AgentID IS NOT NULL AND IsActive=1;
END;
GO
CREATE OR ALTER PROCEDURE sec.usp_ApiPartyScope_Read @CompanyID bigint,@UserID bigint
AS
BEGIN
 SET NOCOUNT ON;
 SELECT b.UserID,b.CompanyID,b.PartyType,COALESCE(b.CourierID,b.AgentID) AS PartyID,b.IsActive,CAST(CASE WHEN b.PartyType=N'COURIER' THEN COALESCE(c.IsActive,0) ELSE COALESCE(a.IsActive,0) END AS bit) AS PartyActive,b.RowVersion FROM sec.ApiUserPartyAccess b LEFT JOIN party.Courier c ON c.CourierID=b.CourierID AND c.CompanyID=b.CompanyID LEFT JOIN party.Agent a ON a.AgentID=b.AgentID AND a.CompanyID=b.CompanyID WHERE b.CompanyID=@CompanyID AND b.UserID=@UserID;
END;
GO
CREATE OR ALTER PROCEDURE sec.usp_ApiPartyBinding_Admin @CompanyID bigint,@ActorID bigint,@UserID bigint,@PartyType nvarchar(20)=NULL,@PartyID bigint=NULL,@IsActive bit=NULL,@ExpectedVersion binary(8)=NULL
AS
BEGIN
 SET NOCOUNT ON;SET XACT_ABORT ON;
 BEGIN TRY BEGIN TRAN;
 IF NOT EXISTS(SELECT 1 FROM core.Company WITH(UPDLOCK,HOLDLOCK) WHERE CompanyID=@CompanyID AND IsActive=1) THROW 60602,'Company inactive.',1;
 IF NOT EXISTS(SELECT 1 FROM sec.AppUser WHERE UserID=@ActorID AND CompanyID=@CompanyID AND IsActive=1) THROW 60600,'Actor not found.',1;
 IF EXISTS(SELECT 1 FROM sec.ApiUserPartyAccess WHERE UserID=@ActorID) THROW 60604,'Party accounts cannot administer bindings.',1;
 IF NOT EXISTS(SELECT 1 FROM sec.AppUser WITH(UPDLOCK,HOLDLOCK) WHERE UserID=@UserID AND CompanyID=@CompanyID) THROW 60600,'User not found.',1;
 DECLARE @version binary(8),@old nvarchar(max),@json nvarchar(max);
 SELECT @version=RowVersion,@old=(SELECT PartyType,COALESCE(CourierID,AgentID) AS partyId,IsActive FOR JSON PATH,WITHOUT_ARRAY_WRAPPER) FROM sec.ApiUserPartyAccess WITH(UPDLOCK,HOLDLOCK) WHERE UserID=@UserID AND CompanyID=@CompanyID;
 IF @PartyType IS NOT NULL OR @IsActive IS NOT NULL BEGIN
 IF @ActorID=@UserID THROW 60602,'Cannot change your own access mode.',1;
 IF @PartyType IS NOT NULL BEGIN
 IF @version IS NOT NULL THROW 60602,'User already has a party binding; identity reassignment is not enabled.',1;
 IF @PartyType NOT IN(N'COURIER',N'AGENT') OR @PartyID IS NULL OR @PartyID<=0 THROW 60601,'Invalid party binding.',1;
 IF @PartyType=N'COURIER' AND NOT EXISTS(SELECT 1 FROM party.Courier WHERE CourierID=@PartyID AND CompanyID=@CompanyID) OR @PartyType=N'AGENT' AND NOT EXISTS(SELECT 1 FROM party.Agent WHERE AgentID=@PartyID AND CompanyID=@CompanyID) THROW 60600,'Party not found.',1;
 IF NOT EXISTS(SELECT 1 FROM sec.AppUser WHERE UserID=@UserID AND IsActive=1) OR NOT EXISTS(SELECT 1 FROM sec.AuthCredential WHERE UserID=@UserID) THROW 60602,'Target user must be active with credentials.',1;
 IF @PartyType=N'COURIER' AND NOT EXISTS(SELECT 1 FROM party.Courier WHERE CourierID=@PartyID AND IsActive=1) OR @PartyType=N'AGENT' AND NOT EXISTS(SELECT 1 FROM party.Agent WHERE AgentID=@PartyID AND IsActive=1) THROW 60602,'Party inactive.',1;
 INSERT sec.ApiUserPartyAccess(UserID,CompanyID,PartyType,CourierID,AgentID,CreatedBy,ModifiedBy) VALUES(@UserID,@CompanyID,@PartyType,CASE WHEN @PartyType=N'COURIER' THEN @PartyID END,CASE WHEN @PartyType=N'AGENT' THEN @PartyID END,@ActorID,@ActorID);
 END ELSE BEGIN
 IF @version IS NULL THROW 60600,'Binding not found.',1;
 IF @ExpectedVersion IS NULL OR @version<>@ExpectedVersion THROW 60603,'Binding changed; reload.',1;
 IF @IsActive=1 AND (NOT EXISTS(SELECT 1 FROM sec.AppUser WHERE UserID=@UserID AND IsActive=1) OR NOT EXISTS(SELECT 1 FROM sec.ApiUserPartyAccess b LEFT JOIN party.Courier c ON c.CourierID=b.CourierID LEFT JOIN party.Agent a ON a.AgentID=b.AgentID WHERE b.UserID=@UserID AND CASE b.PartyType WHEN N'COURIER' THEN c.IsActive ELSE a.IsActive END=1)) THROW 60602,'User or party inactive.',1;
 UPDATE sec.ApiUserPartyAccess SET IsActive=@IsActive,ModifiedBy=@ActorID,ModifiedAt=SYSUTCDATETIME() WHERE UserID=@UserID;
 END;
 UPDATE sec.AuthCredential SET SecurityStamp=NEWID() WHERE UserID=@UserID;
 UPDATE sec.AuthRefreshToken SET RevokedAt=COALESCE(RevokedAt,SYSUTCDATETIME()) WHERE UserID=@UserID AND RevokedAt IS NULL;
 SELECT @json=(SELECT PartyType AS partyType,COALESCE(CourierID,AgentID) AS partyId,IsActive AS isActive FOR JSON PATH,WITHOUT_ARRAY_WRAPPER) FROM sec.ApiUserPartyAccess WHERE UserID=@UserID;
 INSERT admin.AuditLog(CompanyID,UserID,EntityType,EntityID,ActionCode,OldValueJson,NewValueJson) VALUES(@CompanyID,@ActorID,N'sec.UserPartyAccess',CONVERT(nvarchar(100),@UserID),IIF(@PartyType IS NULL,N'ACTIVE',N'BIND'),@old,@json);
 END;
 SELECT @json=(SELECT @UserID AS userId,CAST(IIF(b.UserID IS NULL,0,1) AS bit) AS linked,b.PartyType AS partyType,COALESCE(b.CourierID,b.AgentID) AS partyId,b.IsActive AS isActive,b.CreatedBy AS createdBy,b.CreatedAt AS createdAt,b.ModifiedBy AS modifiedBy,b.ModifiedAt AS modifiedAt FOR JSON PATH,WITHOUT_ARRAY_WRAPPER),@version=b.RowVersion FROM (SELECT @UserID AS UserID)x LEFT JOIN sec.ApiUserPartyAccess b ON b.UserID=x.UserID;
 COMMIT;SELECT @json AS Json,@version AS RowVersion;
 END TRY BEGIN CATCH IF XACT_STATE()<>0 ROLLBACK;IF ERROR_NUMBER() IN(2601,2627) THROW 60602,'Party already has an active account.',1;THROW;END CATCH
END;
GO
CREATE OR ALTER PROCEDURE ops.usp_ApiPartyPortal_Read @CompanyID bigint,@ActorID bigint,@Kind nvarchar(20),@ID bigint=NULL,@Page int=1,@PageSize int=25
AS
BEGIN
 SET NOCOUNT ON;SET XACT_ABORT ON;
 BEGIN TRY BEGIN TRAN;
 DECLARE @lock bigint,@type nvarchar(20),@party bigint,@json nvarchar(max),@version binary(8),@offset bigint=(CONVERT(bigint,@Page)-1)*@PageSize;
 SELECT @lock=CompanyID FROM core.Company WITH(UPDLOCK,HOLDLOCK) WHERE CompanyID=@CompanyID AND IsActive=1;
 SELECT @type=b.PartyType,@party=COALESCE(b.CourierID,b.AgentID) FROM sec.ApiUserPartyAccess b JOIN sec.AppUser u ON u.UserID=b.UserID AND u.CompanyID=b.CompanyID LEFT JOIN party.Courier c ON c.CourierID=b.CourierID AND c.CompanyID=b.CompanyID LEFT JOIN party.Agent a ON a.AgentID=b.AgentID AND a.CompanyID=b.CompanyID WHERE b.CompanyID=@CompanyID AND b.UserID=@ActorID AND b.IsActive=1 AND u.IsActive=1 AND CASE b.PartyType WHEN N'COURIER' THEN c.IsActive ELSE a.IsActive END=1;
 IF @lock IS NULL OR @party IS NULL THROW 60604,'An active linked party account is required.',1;
 IF @Page<1 OR @PageSize NOT BETWEEN 1 AND 100 THROW 60601,'Invalid paging.',1;
 IF @Kind=N'profile' SELECT @json=(SELECT @ActorID AS userId,@CompanyID AS companyId,@type AS partyType,@party AS partyId,N'PARTY_PORTAL' AS accessMode FOR JSON PATH,WITHOUT_ARRAY_WRAPPER);
 ELSE IF @Kind=N'shipments' BEGIN
 DECLARE @ships TABLE(ID bigint PRIMARY KEY);
 INSERT @ships SELECT s.ShipmentID FROM ops.Shipment s WHERE s.CompanyID=@CompanyID AND (EXISTS(SELECT 1 FROM ops.Assignment a WHERE a.ShipmentID=s.ShipmentID AND a.StatusCode IN(N'PENDING',N'CONFIRMED') AND a.AssigneeType=@type AND COALESCE(a.CourierID,a.AgentID)=@party) OR EXISTS(SELECT 1 FROM ops.PostDeliveryReturn r JOIN ops.ReturnPickupAssignment p ON p.PostDeliveryReturnID=r.PostDeliveryReturnID WHERE r.ShipmentID=s.ShipmentID AND r.StatusCode IN(N'PICKUP_ASSIGNED',N'PICKED_UP') AND p.StatusCode IN(N'ASSIGNED',N'RECEIVED') AND ((@type=N'COURIER' AND p.CourierID=@party) OR (@type=N'AGENT' AND p.AgentID=@party))));
 IF @ID IS NOT NULL BEGIN
 IF NOT EXISTS(SELECT 1 FROM @ships WHERE ID=@ID) THROW 60600,'Shipment not found.',1;
 SELECT @version=RowVersion,@json=(SELECT ShipmentID AS id,TrackingNo AS trackingNo,BranchID AS branchId,CustomerName AS customerName,CustomerMobile AS customerMobile,CustomerAddress AS customerAddress,OrderAmount AS orderAmount,ItemCount AS itemCount,CurrentStatusCode AS status,CurrentLocationType AS location,(SELECT TOP(1) AssignmentID FROM ops.Assignment a WHERE a.ShipmentID=s.ShipmentID AND a.StatusCode IN(N'PENDING',N'CONFIRMED') AND a.AssigneeType=@type AND COALESCE(a.CourierID,a.AgentID)=@party ORDER BY AssignmentID DESC) AS assignmentId,(SELECT TOP(1) r.PostDeliveryReturnID FROM ops.PostDeliveryReturn r JOIN ops.ReturnPickupAssignment p ON p.PostDeliveryReturnID=r.PostDeliveryReturnID WHERE r.ShipmentID=s.ShipmentID AND r.StatusCode IN(N'PICKUP_ASSIGNED',N'PICKED_UP') AND p.StatusCode IN(N'ASSIGNED',N'RECEIVED') AND ((@type=N'COURIER' AND p.CourierID=@party) OR (@type=N'AGENT' AND p.AgentID=@party)) ORDER BY r.PostDeliveryReturnID DESC) AS pickupReturnId FOR JSON PATH,WITHOUT_ARRAY_WRAPPER) FROM ops.Shipment s WHERE ShipmentID=@ID;
 END ELSE SELECT @json=(SELECT (SELECT COUNT_BIG(*) FROM @ships) AS totalCount,@Page AS page,@PageSize AS pageSize,JSON_QUERY(COALESCE((SELECT s.ShipmentID AS id,s.TrackingNo AS trackingNo,s.CurrentStatusCode AS status,s.BranchID AS branchId FROM @ships x JOIN ops.Shipment s ON s.ShipmentID=x.ID ORDER BY s.ShipmentID DESC OFFSET @offset ROWS FETCH NEXT @PageSize ROWS ONLY FOR JSON PATH),N'[]')) AS items FOR JSON PATH,WITHOUT_ARRAY_WRAPPER);
 END ELSE IF @Kind=N'custody' SELECT @json=(SELECT @Page AS page,@PageSize AS pageSize,(SELECT COUNT_BIG(*) FROM ops.CustodyHistory c JOIN ops.Shipment s ON s.ShipmentID=c.ShipmentID WHERE s.CompanyID=@CompanyID AND c.ToAt IS NULL AND c.HolderType=@type AND COALESCE(c.CourierID,c.AgentID)=@party) AS totalCount,JSON_QUERY(COALESCE((SELECT c.CustodyHistoryID AS id,c.ShipmentID AS shipmentId,s.TrackingNo AS trackingNo,c.FromAt AS fromAt FROM ops.CustodyHistory c JOIN ops.Shipment s ON s.ShipmentID=c.ShipmentID WHERE s.CompanyID=@CompanyID AND c.ToAt IS NULL AND c.HolderType=@type AND COALESCE(c.CourierID,c.AgentID)=@party ORDER BY c.CustodyHistoryID DESC OFFSET @offset ROWS FETCH NEXT @PageSize ROWS ONLY FOR JSON PATH),N'[]')) AS items FOR JSON PATH,WITHOUT_ARRAY_WRAPPER);
 ELSE IF @Kind=N'handovers' BEGIN
 IF @ID IS NOT NULL BEGIN
 SELECT @version=RowVersion,@json=(SELECT CashHandoverID AS id,BranchID AS branchId,HandoverNo AS number,ExpectedAmount AS expectedAmount,StatusCode AS status,JSON_QUERY(COALESCE((SELECT CollectionID AS collectionId,AllocatedAmount AS amount FROM ops.CashHandoverLine WHERE CashHandoverID=h.CashHandoverID FOR JSON PATH),N'[]')) AS lines,JSON_QUERY(COALESCE((SELECT ShippingFeeCollectionID AS shippingFeeCollectionId,AllocatedAmount AS amount FROM ops.CashHandoverShippingFeeLine WHERE CashHandoverID=h.CashHandoverID FOR JSON PATH),N'[]')) AS shippingFeeLines FOR JSON PATH,WITHOUT_ARRAY_WRAPPER) FROM ops.CashHandover h WHERE h.CompanyID=@CompanyID AND h.CashHandoverID=@ID AND h.HolderType=@type AND COALESCE(h.CourierID,h.AgentID)=@party;
 IF @json IS NULL THROW 60600,'Handover not found.',1;
 END ELSE SELECT @json=(SELECT @Page AS page,@PageSize AS pageSize,(SELECT COUNT_BIG(*) FROM ops.CashHandover WHERE CompanyID=@CompanyID AND HolderType=@type AND COALESCE(CourierID,AgentID)=@party) AS totalCount,JSON_QUERY(COALESCE((SELECT CashHandoverID AS id,HandoverNo AS number,ExpectedAmount AS expectedAmount,StatusCode AS status FROM ops.CashHandover WHERE CompanyID=@CompanyID AND HolderType=@type AND COALESCE(CourierID,AgentID)=@party ORDER BY CashHandoverID DESC OFFSET @offset ROWS FETCH NEXT @PageSize ROWS ONLY FOR JSON PATH),N'[]')) AS items FOR JSON PATH,WITHOUT_ARRAY_WRAPPER);
 END ELSE THROW 60601,'Unknown portal resource.',1;
 COMMIT;SELECT @json AS Json,@version AS RowVersion;
 END TRY BEGIN CATCH IF XACT_STATE()<>0 ROLLBACK;THROW;END CATCH
END;
GO
CREATE OR ALTER PROCEDURE ops.usp_ApiPartyPortal_Mutate @CompanyID bigint,@ActorID bigint,@ID bigint,@Action nvarchar(30),@Payload nvarchar(max)=NULL,@ExpectedVersion binary(8)=NULL
AS
BEGIN
 SET NOCOUNT ON;SET XACT_ABORT ON;
 BEGIN TRY BEGIN TRAN;
 DECLARE @lock bigint,@type nvarchar(20),@party bigint,@version binary(8),@result bigint=@ID,@replay bit=0,@json nvarchar(max),@key uniqueidentifier=TRY_CONVERT(uniqueidentifier,JSON_VALUE(@Payload,'$.requestId'));
 SELECT @lock=CompanyID FROM core.Company WITH(UPDLOCK,HOLDLOCK) WHERE CompanyID=@CompanyID AND IsActive=1;
 SELECT @type=b.PartyType,@party=COALESCE(b.CourierID,b.AgentID) FROM sec.ApiUserPartyAccess b JOIN sec.AppUser u ON u.UserID=b.UserID AND u.CompanyID=b.CompanyID LEFT JOIN party.Courier c ON c.CourierID=b.CourierID AND c.CompanyID=b.CompanyID LEFT JOIN party.Agent a ON a.AgentID=b.AgentID AND a.CompanyID=b.CompanyID WHERE b.CompanyID=@CompanyID AND b.UserID=@ActorID AND b.IsActive=1 AND u.IsActive=1 AND CASE b.PartyType WHEN N'COURIER' THEN c.IsActive ELSE a.IsActive END=1;
 IF @lock IS NULL OR @party IS NULL THROW 60604,'An active linked party account is required.',1;
 IF @Action=N'HANDOVER_CREATE' BEGIN
 DECLARE @branch bigint=TRY_CONVERT(bigint,JSON_VALUE(@Payload,'$.branchId')),@lines nvarchar(max)=(SELECT CollectionId,Amount FROM OPENJSON(@Payload,'$.lines') WITH(CollectionId bigint '$.collectionId',Amount decimal(18,2) '$.amount') FOR JSON PATH),@fees nvarchar(max)=(SELECT ShippingFeeCollectionId,Amount FROM OPENJSON(@Payload,'$.shippingFeeLines') WITH(ShippingFeeCollectionId bigint '$.shippingFeeCollectionId',Amount decimal(18,2) '$.amount') FOR JSON PATH);
 SET @replay=IIF(EXISTS(SELECT 1 FROM ops.ApiCashRequest WHERE CompanyID=@CompanyID AND RequestID=@key),1,0);
 EXEC ops.usp_ApiCashHandover_Create @CompanyID,@ActorID,@branch,@type,@party,@key,@lines,@fees;
 SELECT @result=CashHandoverID FROM ops.ApiCashRequest WHERE CompanyID=@CompanyID AND RequestID=@key;
 SELECT @version=RowVersion FROM ops.CashHandover WHERE CashHandoverID=@result;
 END ELSE IF @Action=N'SUBMIT' BEGIN
 IF NOT EXISTS(SELECT 1 FROM ops.CashHandover WHERE CashHandoverID=@ID AND CompanyID=@CompanyID AND HolderType=@type AND COALESCE(CourierID,AgentID)=@party) THROW 60600,'Handover not found.',1;
 EXEC ops.usp_ApiCashHandover_Transition @CompanyID,@ActorID,@ID,@ExpectedVersion,N'SUBMIT',NULL;
 SELECT @version=RowVersion FROM ops.CashHandover WHERE CashHandoverID=@ID;
 END ELSE BEGIN
 IF NOT EXISTS(SELECT 1 FROM ops.Shipment WHERE ShipmentID=@ID AND CompanyID=@CompanyID) THROW 60600,'Shipment not found.',1;
 DECLARE @assignment bigint=TRY_CONVERT(bigint,JSON_VALUE(@Payload,'$.assignmentId')),@return bigint=TRY_CONVERT(bigint,JSON_VALUE(@Payload,'$.returnId'));
 IF @Action=N'PICKUP' BEGIN
 IF NOT EXISTS(SELECT 1 FROM ops.PostDeliveryReturn r JOIN ops.ReturnPickupAssignment p ON p.PostDeliveryReturnID=r.PostDeliveryReturnID WHERE r.PostDeliveryReturnID=@return AND r.ShipmentID=@ID AND p.StatusCode=N'ASSIGNED' AND ((@type=N'COURIER' AND p.CourierID=@party) OR (@type=N'AGENT' AND p.AgentID=@party))) THROW 60600,'Pickup assignment not found.',1;
 EXEC ops.usp_ApiPostReturn_Mutate @CompanyID=@CompanyID,@ActorID=@ActorID,@ShipmentID=@ID,@ReturnID=@return,@ExpectedVersion=@ExpectedVersion,@Action=N'PICKUP';SET @result=@return;
 END ELSE BEGIN
 IF NOT EXISTS(SELECT 1 FROM ops.Assignment WHERE ShipmentID=@ID AND AssigneeType=@type AND COALESCE(CourierID,AgentID)=@party AND StatusCode=IIF(@Action=N'CONFIRM',N'PENDING',N'CONFIRMED') AND (@Action<>N'CONFIRM' OR AssignmentID=@assignment)) THROW 60600,'Assigned shipment not found.',1;
 IF @Action=N'CONFIRM' BEGIN EXEC ops.usp_ApiAssignment_Confirm @CompanyID,@ActorID,@ID,@ExpectedVersion,@assignment;SET @result=@assignment;END;
 ELSE IF @Action IN(N'DISPATCH',N'ATTEMPT') BEGIN
 DECLARE @code nvarchar(40)=JSON_VALUE(@Payload,'$.resultCode'),@receiver nvarchar(200)=JSON_VALUE(@Payload,'$.receiverName'),@notes nvarchar(1000)=JSON_VALUE(@Payload,'$.notes'),@scheduled datetimeoffset(7)=TRY_CONVERT(datetimeoffset(7),JSON_VALUE(@Payload,'$.scheduledAt')),@utc datetime2(7);
 SET @utc=CONVERT(datetime2(7),SWITCHOFFSET(@scheduled,'+00:00'));
 IF @Action=N'DISPATCH' BEGIN SET @code=NULL;SET @receiver=NULL;SET @notes=NULL;SET @utc=NULL;END;
 EXEC ops.usp_ApiDelivery_Mutate @CompanyID,@ActorID,@ID,@ExpectedVersion,@code,@receiver,@notes,@utc;
 IF @Action=N'ATTEMPT' SELECT @result=MAX(DeliveryAttemptID) FROM ops.DeliveryAttempt WHERE ShipmentID=@ID;
 END ELSE IF @Action IN(N'COLLECT',N'FEE') BEGIN
 DECLARE @amount decimal(18,2)=TRY_CONVERT(decimal(18,2),JSON_VALUE(@Payload,'$.amount')),@reference nvarchar(100)=JSON_VALUE(@Payload,'$.referenceNo'),@attempt bigint=TRY_CONVERT(bigint,JSON_VALUE(@Payload,'$.deliveryAttemptId'));
 IF @Action=N'COLLECT' BEGIN
 SET @replay=IIF(EXISTS(SELECT 1 FROM ops.ApiCashRequest WHERE CompanyID=@CompanyID AND RequestID=@key),1,0);
 EXEC ops.usp_ApiCollection_Create @CompanyID,@ActorID,@ID,@ExpectedVersion,@attempt,@amount,@key,@reference;
 SELECT @result=CollectionID FROM ops.ApiCashRequest WHERE CompanyID=@CompanyID AND RequestID=@key;
 END ELSE BEGIN
 SET @replay=IIF(EXISTS(SELECT 1 FROM ops.ShippingFeeCollection WHERE CompanyID=@CompanyID AND RequestID=@key),1,0);
 EXEC ops.usp_ApiShippingFee_Collect @CompanyID,@ActorID,@ID,@ExpectedVersion,@amount,@key,@reference;
 SELECT @result=ShippingFeeCollectionID FROM ops.ShippingFeeCollection WHERE CompanyID=@CompanyID AND RequestID=@key;
 END;
 END ELSE THROW 60601,'Operation unavailable to party account.',1;
 END;
 SELECT @version=RowVersion FROM ops.Shipment WHERE ShipmentID=@ID;
 END;
 SET @json=(SELECT @result AS id,@Action AS operation FOR JSON PATH,WITHOUT_ARRAY_WRAPPER);
 COMMIT;SELECT @json AS Json,@version AS RowVersion,@replay AS Replayed;
 END TRY BEGIN CATCH IF XACT_STATE()<>0 ROLLBACK;EXEC sys.sp_set_session_context @key=N'AppUserID',@value=NULL;THROW;END CATCH
END;
GO
INSERT sec.Permission(PermissionCode,Description) SELECT N'AUTH_USER_PARTY_MANAGE',N'Manage user to courier or agent account binding' WHERE NOT EXISTS(SELECT 1 FROM sec.Permission WHERE PermissionCode=N'AUTH_USER_PARTY_MANAGE');
GRANT EXECUTE ON sec.usp_ApiPartyScope_Read TO logistics_auth_runtime;
GRANT EXECUTE ON sec.usp_ApiPartyBinding_Admin TO logistics_auth_runtime;
GRANT EXECUTE ON ops.usp_ApiPartyPortal_Read TO logistics_auth_runtime;
GRANT EXECUTE ON ops.usp_ApiPartyPortal_Mutate TO logistics_auth_runtime;
DENY SELECT,INSERT,UPDATE,DELETE ON sec.ApiUserPartyAccess TO logistics_auth_runtime;
GO
