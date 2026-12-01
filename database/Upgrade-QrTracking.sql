SET QUOTED_IDENTIFIER ON;SET ANSI_NULLS ON;SET XACT_ABORT ON;
IF DB_NAME() NOT IN(N'LogisticsERP_Test',N'LogisticsERP_UpgradeValidation') THROW 61100,'Unexpected database.',1;
BEGIN TRAN;
IF COL_LENGTH('sec.ApiUserPartyAccess','MerchantID') IS NULL ALTER TABLE sec.ApiUserPartyAccess ADD MerchantID bigint NULL REFERENCES party.Merchant(MerchantID);
GO
DECLARE @checks nvarchar(max)=N'';
SELECT @checks+=N'ALTER TABLE sec.ApiUserPartyAccess DROP CONSTRAINT '+QUOTENAME(name)+N';' FROM sys.check_constraints WHERE parent_object_id=OBJECT_ID('sec.ApiUserPartyAccess') AND definition LIKE '%PartyType%';
EXEC sys.sp_executesql @checks;
ALTER TABLE sec.ApiUserPartyAccess WITH CHECK ADD CONSTRAINT CK_UserPartyAccess_Type CHECK(PartyType IN(N'MERCHANT',N'COURIER',N'AGENT'));
ALTER TABLE sec.ApiUserPartyAccess WITH CHECK ADD CONSTRAINT CK_UserPartyAccess_Party CHECK((PartyType=N'MERCHANT' AND MerchantID IS NOT NULL AND CourierID IS NULL AND AgentID IS NULL) OR (PartyType=N'COURIER' AND CourierID IS NOT NULL AND AgentID IS NULL AND MerchantID IS NULL) OR (PartyType=N'AGENT' AND AgentID IS NOT NULL AND CourierID IS NULL AND MerchantID IS NULL));
IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID('sec.ApiUserPartyAccess') AND name='UX_UserPartyAccess_Merchant') CREATE UNIQUE INDEX UX_UserPartyAccess_Merchant ON sec.ApiUserPartyAccess(MerchantID) WHERE MerchantID IS NOT NULL AND IsActive=1;
IF OBJECT_ID('ops.CourierLocation') IS NULL CREATE TABLE ops.CourierLocation(UserID bigint NOT NULL PRIMARY KEY REFERENCES sec.AppUser(UserID),CompanyID bigint NOT NULL REFERENCES core.Company(CompanyID),CourierID bigint NOT NULL REFERENCES party.Courier(CourierID),Latitude float NOT NULL,Longitude float NOT NULL,Accuracy float NOT NULL,CapturedAt datetime2(7) NOT NULL,SessionID uniqueidentifier NOT NULL,IsSharing bit NOT NULL,RowVersion rowversion,CONSTRAINT CK_CourierLocation_Point CHECK(Latitude BETWEEN -90 AND 90 AND Longitude BETWEEN -180 AND 180 AND Accuracy BETWEEN 0 AND 1000));
IF COL_LENGTH('ops.CourierLocation','SessionID') IS NULL ALTER TABLE ops.CourierLocation ADD SessionID uniqueidentifier NOT NULL DEFAULT '00000000-0000-0000-0000-000000000000';
INSERT sec.Permission(PermissionCode,Description) SELECT N'OPS_COURIER_LOCATIONS_READ',N'View shared current courier locations in authorized branches' WHERE NOT EXISTS(SELECT 1 FROM sec.Permission WHERE PermissionCode=N'OPS_COURIER_LOCATIONS_READ');
GRANT SELECT,INSERT,UPDATE ON ops.CourierLocation TO logistics_auth_runtime;
COMMIT;
GO
CREATE OR ALTER VIEW ops.ApiSharedCourierLocation AS SELECT l.*,p.Name AS CourierName,p.BranchID FROM ops.CourierLocation l JOIN sec.ApiUserPartyAccess b ON b.UserID=l.UserID AND b.CompanyID=l.CompanyID AND b.CourierID=l.CourierID AND b.PartyType=N'COURIER' AND b.IsActive=1 JOIN party.Courier p ON p.CourierID=l.CourierID AND p.CompanyID=l.CompanyID AND p.IsActive=1 JOIN sec.AppUser u ON u.UserID=l.UserID AND u.CompanyID=l.CompanyID AND u.IsActive=1 AND u.StatusCode=N'ACTIVE' WHERE EXISTS(SELECT 1 FROM sec.AuthRefreshToken t WHERE t.UserID=l.UserID AND t.FamilyID=l.SessionID AND t.RevokedAt IS NULL AND t.ExpiresAt>SYSUTCDATETIME());
GO
GRANT SELECT ON ops.ApiSharedCourierLocation TO logistics_auth_runtime;


GO
CREATE OR ALTER VIEW ops.ApiShipmentPrintFee AS SELECT ShipmentID,AppliedShippingFee AS ShippingFee FROM fin.FinancialSnapshot;
GO
GRANT SELECT ON ops.ApiShipmentPrintFee TO logistics_auth_runtime;

GO
IF DB_NAME() NOT IN(N'LogisticsERP_Test',N'LogisticsERP_UpgradeValidation') THROW 61100,'Unexpected database.',1;
GO
CREATE OR ALTER VIEW ops.ApiActivePickupShipment AS SELECT s.CompanyID,r.ShipmentID,CONVERT(nvarchar(20),CASE WHEN p.CourierID IS NOT NULL THEN N'COURIER' ELSE N'AGENT' END) AS PartyType,COALESCE(p.CourierID,p.AgentID) AS PartyID FROM ops.PostDeliveryReturn r JOIN ops.ReturnPickupAssignment p ON p.PostDeliveryReturnID=r.PostDeliveryReturnID JOIN ops.Shipment s ON s.ShipmentID=r.ShipmentID WHERE r.StatusCode IN(N'PICKUP_ASSIGNED',N'PICKED_UP') AND p.StatusCode IN(N'ASSIGNED',N'RECEIVED');
GO
GRANT SELECT ON ops.ApiActivePickupShipment TO logistics_auth_runtime;


GO
CREATE OR ALTER PROCEDURE sec.usp_ApiPartyScope_Read @CompanyID bigint,@UserID bigint
AS
BEGIN
 SET NOCOUNT ON;
 SELECT b.UserID,b.CompanyID,b.PartyType,COALESCE(b.CourierID,b.AgentID,b.MerchantID) AS PartyID,b.IsActive,CAST(CASE b.PartyType WHEN N'COURIER' THEN COALESCE(c.IsActive,0) WHEN N'AGENT' THEN COALESCE(a.IsActive,0) ELSE COALESCE(m.IsActive,0) END AS bit) AS PartyActive,b.RowVersion FROM sec.ApiUserPartyAccess b LEFT JOIN party.Courier c ON c.CourierID=b.CourierID AND c.CompanyID=b.CompanyID LEFT JOIN party.Agent a ON a.AgentID=b.AgentID AND a.CompanyID=b.CompanyID LEFT JOIN party.Merchant m ON m.MerchantID=b.MerchantID AND m.CompanyID=b.CompanyID WHERE b.CompanyID=@CompanyID AND b.UserID=@UserID;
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
 SELECT @version=RowVersion,@old=(SELECT PartyType,COALESCE(CourierID,AgentID,MerchantID) AS partyId,IsActive FOR JSON PATH,WITHOUT_ARRAY_WRAPPER) FROM sec.ApiUserPartyAccess WITH(UPDLOCK,HOLDLOCK) WHERE UserID=@UserID AND CompanyID=@CompanyID;
 IF @PartyType IS NOT NULL OR @IsActive IS NOT NULL BEGIN
 IF @ActorID=@UserID THROW 60602,'Cannot change your own access mode.',1;
 IF @PartyType IS NOT NULL BEGIN
 IF EXISTS(SELECT 1 FROM sec.ApiUserBranchAccess WHERE UserID=@UserID) THROW 60602,'Employee branch accounts cannot have a party binding.',1;
 IF @version IS NOT NULL THROW 60602,'User already has a party binding; identity reassignment is not enabled.',1;
 IF @PartyType NOT IN(N'COURIER',N'AGENT',N'MERCHANT') OR @PartyID IS NULL OR @PartyID<=0 THROW 60601,'Invalid party binding.',1;
 IF @PartyType=N'COURIER' AND NOT EXISTS(SELECT 1 FROM party.Courier WHERE CourierID=@PartyID AND CompanyID=@CompanyID) OR @PartyType=N'AGENT' AND NOT EXISTS(SELECT 1 FROM party.Agent WHERE AgentID=@PartyID AND CompanyID=@CompanyID) OR @PartyType=N'MERCHANT' AND NOT EXISTS(SELECT 1 FROM party.Merchant WHERE MerchantID=@PartyID AND CompanyID=@CompanyID) THROW 60600,'Party not found.',1;
 IF NOT EXISTS(SELECT 1 FROM sec.AppUser WHERE UserID=@UserID AND IsActive=1) OR NOT EXISTS(SELECT 1 FROM sec.AuthCredential WHERE UserID=@UserID) THROW 60602,'Target user must be active with credentials.',1;
 IF @PartyType=N'COURIER' AND NOT EXISTS(SELECT 1 FROM party.Courier WHERE CourierID=@PartyID AND IsActive=1) OR @PartyType=N'AGENT' AND NOT EXISTS(SELECT 1 FROM party.Agent WHERE AgentID=@PartyID AND IsActive=1) OR @PartyType=N'MERCHANT' AND NOT EXISTS(SELECT 1 FROM party.Merchant WHERE MerchantID=@PartyID AND IsActive=1) THROW 60602,'Party inactive.',1;
 INSERT sec.ApiUserPartyAccess(UserID,CompanyID,PartyType,CourierID,AgentID,MerchantID,CreatedBy,ModifiedBy) VALUES(@UserID,@CompanyID,@PartyType,CASE WHEN @PartyType=N'COURIER' THEN @PartyID END,CASE WHEN @PartyType=N'AGENT' THEN @PartyID END,CASE WHEN @PartyType=N'MERCHANT' THEN @PartyID END,@ActorID,@ActorID);
 END ELSE BEGIN
 IF @version IS NULL THROW 60600,'Binding not found.',1;
 IF @ExpectedVersion IS NULL OR @version<>@ExpectedVersion THROW 60603,'Binding changed; reload.',1;
 IF @IsActive=1 AND (NOT EXISTS(SELECT 1 FROM sec.AppUser WHERE UserID=@UserID AND IsActive=1) OR NOT EXISTS(SELECT 1 FROM sec.ApiUserPartyAccess b LEFT JOIN party.Courier c ON c.CourierID=b.CourierID LEFT JOIN party.Agent a ON a.AgentID=b.AgentID LEFT JOIN party.Merchant m ON m.MerchantID=b.MerchantID WHERE b.UserID=@UserID AND CASE b.PartyType WHEN N'COURIER' THEN c.IsActive WHEN N'AGENT' THEN a.IsActive ELSE m.IsActive END=1)) THROW 60602,'User or party inactive.',1;
 UPDATE sec.ApiUserPartyAccess SET IsActive=@IsActive,ModifiedBy=@ActorID,ModifiedAt=SYSUTCDATETIME() WHERE UserID=@UserID;
 END;
 UPDATE sec.AuthCredential SET SecurityStamp=NEWID() WHERE UserID=@UserID;
 UPDATE sec.AuthRefreshToken SET RevokedAt=COALESCE(RevokedAt,SYSUTCDATETIME()) WHERE UserID=@UserID AND RevokedAt IS NULL;
 SELECT @json=(SELECT PartyType AS partyType,COALESCE(CourierID,AgentID,MerchantID) AS partyId,IsActive AS isActive FOR JSON PATH,WITHOUT_ARRAY_WRAPPER) FROM sec.ApiUserPartyAccess WHERE UserID=@UserID;
 INSERT admin.AuditLog(CompanyID,UserID,EntityType,EntityID,ActionCode,OldValueJson,NewValueJson) VALUES(@CompanyID,@ActorID,N'sec.UserPartyAccess',CONVERT(nvarchar(100),@UserID),IIF(@PartyType IS NULL,N'ACTIVE',N'BIND'),@old,@json);
 END;
 SELECT @json=(SELECT @UserID AS userId,CAST(IIF(b.UserID IS NULL,0,1) AS bit) AS linked,b.PartyType AS partyType,COALESCE(b.CourierID,b.AgentID,b.MerchantID) AS partyId,b.IsActive AS isActive,b.CreatedBy AS createdBy,b.CreatedAt AS createdAt,b.ModifiedBy AS modifiedBy,b.ModifiedAt AS modifiedAt FOR JSON PATH,WITHOUT_ARRAY_WRAPPER),@version=b.RowVersion FROM (SELECT @UserID AS UserID)x LEFT JOIN sec.ApiUserPartyAccess b ON b.UserID=x.UserID;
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
 SELECT @type=b.PartyType,@party=COALESCE(b.CourierID,b.AgentID,b.MerchantID) FROM sec.ApiUserPartyAccess b JOIN sec.AppUser u ON u.UserID=b.UserID AND u.CompanyID=b.CompanyID LEFT JOIN party.Courier c ON c.CourierID=b.CourierID AND c.CompanyID=b.CompanyID LEFT JOIN party.Agent a ON a.AgentID=b.AgentID AND a.CompanyID=b.CompanyID LEFT JOIN party.Merchant m ON m.MerchantID=b.MerchantID AND m.CompanyID=b.CompanyID WHERE b.CompanyID=@CompanyID AND b.UserID=@ActorID AND b.IsActive=1 AND u.IsActive=1 AND CASE b.PartyType WHEN N'COURIER' THEN c.IsActive WHEN N'AGENT' THEN a.IsActive ELSE m.IsActive END=1;
 IF @lock IS NULL OR @party IS NULL THROW 60604,'An active linked party account is required.',1;
 IF @Page<1 OR @PageSize NOT BETWEEN 1 AND 100 THROW 60601,'Invalid paging.',1;
 IF @Kind=N'profile' SELECT @json=(SELECT @ActorID AS userId,@CompanyID AS companyId,@type AS partyType,@party AS partyId,N'PARTY_PORTAL' AS accessMode FOR JSON PATH,WITHOUT_ARRAY_WRAPPER);
 ELSE IF @Kind=N'shipments' BEGIN
 DECLARE @ships TABLE(ID bigint PRIMARY KEY);
 INSERT @ships SELECT s.ShipmentID FROM ops.Shipment s WHERE s.CompanyID=@CompanyID AND ((@type=N'MERCHANT' AND s.MerchantID=@party) OR EXISTS(SELECT 1 FROM ops.Assignment a WHERE a.ShipmentID=s.ShipmentID AND a.StatusCode IN(N'PENDING',N'CONFIRMED') AND a.AssigneeType=@type AND COALESCE(a.CourierID,a.AgentID)=@party) OR EXISTS(SELECT 1 FROM ops.PostDeliveryReturn r JOIN ops.ReturnPickupAssignment p ON p.PostDeliveryReturnID=r.PostDeliveryReturnID WHERE r.ShipmentID=s.ShipmentID AND r.StatusCode IN(N'PICKUP_ASSIGNED',N'PICKED_UP') AND p.StatusCode IN(N'ASSIGNED',N'RECEIVED') AND ((@type=N'COURIER' AND p.CourierID=@party) OR (@type=N'AGENT' AND p.AgentID=@party))));
 IF @ID IS NOT NULL BEGIN
 IF NOT EXISTS(SELECT 1 FROM @ships WHERE ID=@ID) THROW 60600,'Shipment not found.',1;
 SELECT @version=RowVersion,@json=(SELECT ShipmentID AS id,TrackingNo AS trackingNo,BranchID AS branchId,CustomerName AS customerName,CustomerMobile AS customerMobile,CustomerAddress AS customerAddress,OrderAmount AS orderAmount,ItemCount AS itemCount,CurrentStatusCode AS status,CurrentLocationType AS location,(SELECT TOP(1) AssignmentID FROM ops.Assignment a WHERE a.ShipmentID=s.ShipmentID AND a.StatusCode IN(N'PENDING',N'CONFIRMED') AND a.AssigneeType=@type AND COALESCE(a.CourierID,a.AgentID)=@party ORDER BY AssignmentID DESC) AS assignmentId,(SELECT TOP(1) r.PostDeliveryReturnID FROM ops.PostDeliveryReturn r JOIN ops.ReturnPickupAssignment p ON p.PostDeliveryReturnID=r.PostDeliveryReturnID WHERE r.ShipmentID=s.ShipmentID AND r.StatusCode IN(N'PICKUP_ASSIGNED',N'PICKED_UP') AND p.StatusCode IN(N'ASSIGNED',N'RECEIVED') AND ((@type=N'COURIER' AND p.CourierID=@party) OR (@type=N'AGENT' AND p.AgentID=@party)) ORDER BY r.PostDeliveryReturnID DESC) AS pickupReturnId FOR JSON PATH,WITHOUT_ARRAY_WRAPPER) FROM ops.Shipment s WHERE ShipmentID=@ID;
 END ELSE SELECT @json=(SELECT (SELECT COUNT_BIG(*) FROM @ships) AS totalCount,@Page AS page,@PageSize AS pageSize,JSON_QUERY(COALESCE((SELECT s.ShipmentID AS id,s.TrackingNo AS trackingNo,s.CurrentStatusCode AS status,s.BranchID AS branchId FROM @ships x JOIN ops.Shipment s ON s.ShipmentID=x.ID ORDER BY s.ShipmentID DESC OFFSET @offset ROWS FETCH NEXT @PageSize ROWS ONLY FOR JSON PATH),N'[]')) AS items FOR JSON PATH,WITHOUT_ARRAY_WRAPPER);
 END ELSE IF @type=N'MERCHANT' THROW 60604,'Merchant accounts can only read their own shipments.',1;
 ELSE IF @Kind=N'custody' SELECT @json=(SELECT @Page AS page,@PageSize AS pageSize,(SELECT COUNT_BIG(*) FROM ops.CustodyHistory c JOIN ops.Shipment s ON s.ShipmentID=c.ShipmentID WHERE s.CompanyID=@CompanyID AND c.ToAt IS NULL AND c.HolderType=@type AND COALESCE(c.CourierID,c.AgentID)=@party) AS totalCount,JSON_QUERY(COALESCE((SELECT c.CustodyHistoryID AS id,c.ShipmentID AS shipmentId,s.TrackingNo AS trackingNo,c.FromAt AS fromAt FROM ops.CustodyHistory c JOIN ops.Shipment s ON s.ShipmentID=c.ShipmentID WHERE s.CompanyID=@CompanyID AND c.ToAt IS NULL AND c.HolderType=@type AND COALESCE(c.CourierID,c.AgentID)=@party ORDER BY c.CustodyHistoryID DESC OFFSET @offset ROWS FETCH NEXT @PageSize ROWS ONLY FOR JSON PATH),N'[]')) AS items FOR JSON PATH,WITHOUT_ARRAY_WRAPPER);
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
