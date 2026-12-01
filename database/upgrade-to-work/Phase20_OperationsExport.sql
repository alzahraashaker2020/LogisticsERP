IF DB_NAME()<>N'LogisticsERP_Test' THROW 61007,'Wrong work upgrade target.',1;
GO
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
IF DB_NAME() <> N'LogisticsERP_Test' THROW 60701,'Deploy only to integration database.',1;
GO
CREATE OR ALTER PROCEDURE ops.usp_ApiOperationsReport
 @CompanyID bigint,@Report nvarchar(20),@From date=NULL,@To date=NULL,
 @BranchID bigint=NULL,@MerchantID bigint=NULL,@GovernorateID int=NULL,@AreaID int=NULL,
 @Status nvarchar(40)=NULL,@HolderType nvarchar(20)=NULL,@HolderID bigint=NULL,
 @ReturnKind nvarchar(20)=NULL,@Page int=1,@PageSize int=25,@Export bit=0
AS
BEGIN
 SET NOCOUNT ON; SET XACT_ABORT ON;
 IF @Export=1 AND (@Page<>1 OR @PageSize<>25) THROW 60701,'Exports include all matching rows; omit paging.',1;
 IF @Report NOT IN(N'summary',N'shipments',N'custody',N'delivery-attempts',N'returns')
  OR @Page NOT BETWEEN 1 AND 1000000 OR @PageSize NOT BETWEEN 1 AND 100
  OR @BranchID<=0 OR @MerchantID<=0 OR @GovernorateID<=0 OR @AreaID<=0 OR @HolderID<=0
  OR (@HolderType IS NOT NULL AND @HolderType NOT IN(N'WAREHOUSE',N'COURIER',N'AGENT'))
  OR (@HolderID IS NOT NULL AND @HolderType IS NULL)
  OR (@ReturnKind IS NOT NULL AND (@Report<>N'returns' OR @ReturnKind NOT IN(N'PRE_DELIVERY',N'POST_DELIVERY')))
  OR (@Report=N'delivery-attempts' AND @HolderType=N'WAREHOUSE')
  THROW 60701,'Invalid report filters.',1;
 IF (@From IS NULL OR @To IS NULL) AND NOT (@Report=N'custody' AND @From IS NULL AND @To IS NULL)
  OR @From>@To OR YEAR(@To)=9999 OR DATEDIFF(day,@From,@To)>365
  THROW 60701,'Invalid date range.',1;
 IF @Status IS NOT NULL AND (
  (@Report IN(N'summary',N'shipments',N'custody') AND NOT EXISTS(SELECT 1 FROM ref.ShipmentStatus WHERE StatusCode=@Status))
  OR (@Report=N'delivery-attempts' AND @Status NOT IN(N'DELIVERED',N'CUSTOMER_REFUSED',N'CUSTOMER_NOT_AVAILABLE',N'WRONG_ADDRESS',N'PHONE_CLOSED_NO_RESPONSE',N'RESCHEDULE',N'OTHER'))
  OR (@Report=N'returns' AND @Status NOT IN(N'REQUESTED',N'APPROVED',N'REJECTED',N'IN_PROGRESS',N'COMPLETED',N'PICKUP_ASSIGNED',N'PICKED_UP',N'AT_WAREHOUSE',N'RETURNED_TO_MERCHANT',N'CLOSED',N'CANCELLED')))
  THROW 60701,'Invalid status for report.',1;
 BEGIN TRY
 BEGIN TRAN;
 IF NOT EXISTS(SELECT 1 FROM core.Company WITH(UPDLOCK,HOLDLOCK) WHERE CompanyID=@CompanyID AND IsActive=1)
  THROW 60700,'Company unavailable.',1;
 IF @BranchID IS NOT NULL AND NOT EXISTS(SELECT 1 FROM core.Branch WHERE BranchID=@BranchID AND CompanyID=@CompanyID)
  OR @MerchantID IS NOT NULL AND NOT EXISTS(SELECT 1 FROM party.Merchant WHERE MerchantID=@MerchantID AND CompanyID=@CompanyID)
  OR @GovernorateID IS NOT NULL AND NOT EXISTS(SELECT 1 FROM core.Governorate WHERE GovernorateID=@GovernorateID)
  OR @AreaID IS NOT NULL AND NOT EXISTS(SELECT 1 FROM core.Area WHERE AreaID=@AreaID)
  OR @HolderID IS NOT NULL AND (
   (@HolderType=N'WAREHOUSE' AND NOT EXISTS(SELECT 1 FROM core.Warehouse w JOIN core.Branch b ON b.BranchID=w.BranchID WHERE w.WarehouseID=@HolderID AND b.CompanyID=@CompanyID))
   OR (@HolderType=N'COURIER' AND NOT EXISTS(SELECT 1 FROM party.Courier WHERE CourierID=@HolderID AND CompanyID=@CompanyID))
   OR (@HolderType=N'AGENT' AND NOT EXISTS(SELECT 1 FROM party.Agent WHERE AgentID=@HolderID AND CompanyID=@CompanyID)))
  THROW 60700,'Report filter resource not found.',1;
 DECLARE @now datetime2(7)=SYSUTCDATETIME(),@end datetime2(7)=DATEADD(day,1,CONVERT(datetime2(7),@To)),
  @offset bigint=(CONVERT(bigint,@Page)-1)*@PageSize,@json nvarchar(max);

 -- Keep the operational snapshot consistent while reading its related histories.
 -- These locks are released before returning; no business rows are written.
 SELECT s.ShipmentID,s.TrackingNo,s.BranchID,s.MerchantID,s.GovernorateID,s.AreaID,
  s.CurrentStatusCode,s.CurrentLocationType,s.CreatedAt,s.ReceivedAt,
  h.CustodyHistoryID,h.HolderType,h.HolderID,h.FromAt
 INTO #scope
 FROM ops.Shipment s WITH(HOLDLOCK)
 OUTER APPLY(SELECT TOP(1) c.CustodyHistoryID,c.HolderType,
  COALESCE(c.WarehouseID,c.CourierID,c.AgentID) AS HolderID,c.FromAt
  FROM ops.CustodyHistory c WITH(HOLDLOCK) WHERE c.ShipmentID=s.ShipmentID AND c.ToAt IS NULL
  ORDER BY c.CustodyHistoryID DESC) h
 WHERE s.CompanyID=@CompanyID AND (@BranchID IS NULL OR s.BranchID=@BranchID)
  AND (@MerchantID IS NULL OR s.MerchantID=@MerchantID)
  AND (@GovernorateID IS NULL OR s.GovernorateID=@GovernorateID)
  AND (@AreaID IS NULL OR s.AreaID=@AreaID)
  AND (@Report=N'delivery-attempts' OR ((@HolderType IS NULL OR h.HolderType=@HolderType) AND (@HolderID IS NULL OR h.HolderID=@HolderID)))
  AND (@Report NOT IN(N'summary',N'shipments',N'custody') OR @Status IS NULL OR s.CurrentStatusCode=@Status);
 CREATE UNIQUE CLUSTERED INDEX IX_scope ON #scope(ShipmentID);

 SELECT d.DeliveryAttemptID,d.ShipmentID,d.AttemptNo,d.ResultCode,d.AttemptAt,
  a.AssigneeType AS HolderType,COALESCE(a.CourierID,a.AgentID) AS HolderID,z.ScheduledAt
 INTO #attempts
 FROM ops.DeliveryAttempt d WITH(HOLDLOCK) JOIN #scope s ON s.ShipmentID=d.ShipmentID
 LEFT JOIN ops.Assignment a WITH(HOLDLOCK) ON a.AssignmentID=d.AssignmentID
 LEFT JOIN ops.ApiDeliverySchedule z WITH(HOLDLOCK) ON z.DeliveryAttemptID=d.DeliveryAttemptID
 WHERE @Report IN(N'summary',N'delivery-attempts') AND d.AttemptAt>=@From AND d.AttemptAt<@end
  AND (@Report<>N'delivery-attempts' OR @Status IS NULL OR d.ResultCode=@Status)
  AND (@Report<>N'delivery-attempts' OR ((@HolderType IS NULL OR a.AssigneeType=@HolderType) AND (@HolderID IS NULL OR COALESCE(a.CourierID,a.AgentID)=@HolderID)));

 SELECT r.ID,r.Kind,r.ShipmentID,r.StatusCode,r.ReasonCode,r.RequestedAt
 INTO #returns
 FROM (
  SELECT ReturnRequestID AS ID,N'PRE_DELIVERY' AS Kind,ShipmentID,StatusCode,ReasonCode,RequestedAt FROM ops.ReturnRequest WITH(HOLDLOCK)
  UNION ALL
  SELECT PostDeliveryReturnID,N'POST_DELIVERY',ShipmentID,StatusCode,ReasonCode,RequestedAt FROM ops.PostDeliveryReturn WITH(HOLDLOCK)
 ) r JOIN #scope s ON s.ShipmentID=r.ShipmentID
 WHERE @Report IN(N'summary',N'returns') AND r.RequestedAt>=@From AND r.RequestedAt<@end
  AND (@Report<>N'returns' OR @Status IS NULL OR r.StatusCode=@Status)
  AND (@ReturnKind IS NULL OR r.Kind=@ReturnKind);

 IF @Export=1 BEGIN
  DECLARE @count bigint;
  IF @Report=N'shipments' SELECT @count=COUNT_BIG(*) FROM #scope WHERE CreatedAt>=@From AND CreatedAt<@end;
  IF @Report=N'custody' SELECT @count=COUNT_BIG(*) FROM #scope WHERE HolderType IN(N'WAREHOUSE',N'COURIER',N'AGENT') AND (@From IS NULL OR FromAt>=@From AND FromAt<@end);
  IF @Report=N'delivery-attempts' SELECT @count=COUNT_BIG(*) FROM #attempts;
  IF @Report=N'returns' SELECT @count=COUNT_BIG(*) FROM #returns;
  IF @count>10000 THROW 60702,'Export exceeds 10000 rows; narrow the date range or filters.',1;
  SET @offset=0;SET @PageSize=10000;
 END;
 IF @Report=N'summary'
  SELECT @json=(SELECT @now AS generatedAtUtc,@From AS [from],@To AS [to],
   (SELECT COUNT_BIG(*) FROM #scope WHERE CreatedAt>=@From AND CreatedAt<@end) AS shipmentsCreated,
   JSON_QUERY(COALESCE((SELECT CurrentStatusCode AS status,COUNT_BIG(*) AS [count] FROM #scope WHERE CreatedAt>=@From AND CreatedAt<@end GROUP BY CurrentStatusCode ORDER BY CurrentStatusCode FOR JSON PATH),N'[]')) AS shipmentsByCurrentStatus,
   (SELECT COUNT_BIG(*) FROM #scope WHERE HolderType IN(N'WAREHOUSE',N'COURIER',N'AGENT')) AS currentCustodyCount,
   JSON_QUERY(COALESCE((SELECT HolderType AS holderType,COUNT_BIG(*) AS [count] FROM #scope WHERE HolderType IN(N'WAREHOUSE',N'COURIER',N'AGENT') GROUP BY HolderType ORDER BY HolderType FOR JSON PATH),N'[]')) AS currentCustodyByType,
   (SELECT COUNT_BIG(*) FROM #attempts) AS deliveryAttemptCount,
   (SELECT COUNT_BIG(DISTINCT ShipmentID) FROM #attempts) AS attemptedShipmentCount,
   JSON_QUERY(COALESCE((SELECT ResultCode AS resultCode,COUNT_BIG(*) AS [count] FROM #attempts GROUP BY ResultCode ORDER BY ResultCode FOR JSON PATH),N'[]')) AS deliveryAttemptsByResult,
   (SELECT COUNT_BIG(*) FROM #returns) AS returnRequestCount,
   JSON_QUERY(COALESCE((SELECT Kind AS kind,StatusCode AS status,COUNT_BIG(*) AS [count] FROM #returns GROUP BY Kind,StatusCode ORDER BY Kind,StatusCode FOR JSON PATH),N'[]')) AS returnsByKindAndStatus
   FOR JSON PATH,WITHOUT_ARRAY_WRAPPER);
 ELSE IF @Report=N'shipments'
  SELECT @json=(SELECT @now AS generatedAtUtc,@From AS [from],@To AS [to],@Page AS page,@PageSize AS pageSize,
   (SELECT COUNT_BIG(*) FROM #scope WHERE CreatedAt>=@From AND CreatedAt<@end) AS totalCount,
   JSON_QUERY(COALESCE((SELECT ShipmentID AS id,TrackingNo AS trackingNo,BranchID AS branchId,MerchantID AS merchantId,
    GovernorateID AS governorateId,AreaID AS areaId,CurrentStatusCode AS status,CurrentLocationType AS location,
    CreatedAt AS createdAtUtc,ReceivedAt AS receivedAtUtc,HolderType AS holderType,HolderID AS holderId
    FROM #scope WHERE CreatedAt>=@From AND CreatedAt<@end ORDER BY CreatedAt DESC,ShipmentID DESC OFFSET @offset ROWS FETCH NEXT @PageSize ROWS ONLY FOR JSON PATH),N'[]')) AS items
   FOR JSON PATH,WITHOUT_ARRAY_WRAPPER);
 ELSE IF @Report=N'custody'
  SELECT @json=(SELECT @now AS generatedAtUtc,@From AS [from],@To AS [to],@Page AS page,@PageSize AS pageSize,
   (SELECT COUNT_BIG(*) FROM #scope WHERE HolderType IN(N'WAREHOUSE',N'COURIER',N'AGENT') AND (@From IS NULL OR FromAt>=@From AND FromAt<@end)) AS totalCount,
   JSON_QUERY(COALESCE((SELECT CustodyHistoryID AS id,ShipmentID AS shipmentId,TrackingNo AS trackingNo,BranchID AS branchId,MerchantID AS merchantId,
    CurrentStatusCode AS shipmentStatus,HolderType AS holderType,HolderID AS holderId,FromAt AS fromAtUtc,DATEDIFF_BIG(second,FromAt,@now) AS heldSeconds
    FROM #scope WHERE HolderType IN(N'WAREHOUSE',N'COURIER',N'AGENT') AND (@From IS NULL OR FromAt>=@From AND FromAt<@end)
    ORDER BY FromAt,CustodyHistoryID OFFSET @offset ROWS FETCH NEXT @PageSize ROWS ONLY FOR JSON PATH),N'[]')) AS items
   FOR JSON PATH,WITHOUT_ARRAY_WRAPPER);
 ELSE IF @Report=N'delivery-attempts'
  SELECT @json=(SELECT @now AS generatedAtUtc,@From AS [from],@To AS [to],@Page AS page,@PageSize AS pageSize,
   (SELECT COUNT_BIG(*) FROM #attempts) AS totalCount,
   JSON_QUERY(COALESCE((SELECT a.DeliveryAttemptID AS id,a.ShipmentID AS shipmentId,s.TrackingNo AS trackingNo,s.BranchID AS branchId,s.MerchantID AS merchantId,
    a.AttemptNo AS attemptNo,a.ResultCode AS resultCode,a.AttemptAt AS attemptAtUtc,a.HolderType AS holderType,a.HolderID AS holderId,a.ScheduledAt AS scheduledAtUtc
    FROM #attempts a JOIN #scope s ON s.ShipmentID=a.ShipmentID
    ORDER BY a.AttemptAt DESC,a.DeliveryAttemptID DESC OFFSET @offset ROWS FETCH NEXT @PageSize ROWS ONLY FOR JSON PATH),N'[]')) AS items
   FOR JSON PATH,WITHOUT_ARRAY_WRAPPER);
 ELSE IF @Report=N'returns'
  SELECT @json=(SELECT @now AS generatedAtUtc,@From AS [from],@To AS [to],@Page AS page,@PageSize AS pageSize,
   (SELECT COUNT_BIG(*) FROM #returns) AS totalCount,
   JSON_QUERY(COALESCE((SELECT r.ID AS id,r.Kind AS kind,r.ShipmentID AS shipmentId,s.TrackingNo AS trackingNo,s.BranchID AS branchId,s.MerchantID AS merchantId,
    r.StatusCode AS status,r.ReasonCode AS reasonCode,r.RequestedAt AS requestedAtUtc,s.HolderType AS currentHolderType,s.HolderID AS currentHolderId
    FROM #returns r JOIN #scope s ON s.ShipmentID=r.ShipmentID
    ORDER BY r.RequestedAt DESC,r.Kind,r.ID DESC OFFSET @offset ROWS FETCH NEXT @PageSize ROWS ONLY FOR JSON PATH),N'[]')) AS items
   FOR JSON PATH,WITHOUT_ARRAY_WRAPPER);
 COMMIT;
 SELECT @json AS Json;
 END TRY BEGIN CATCH IF XACT_STATE()<>0 ROLLBACK; THROW; END CATCH;
END;
GO
INSERT sec.Permission(PermissionCode,Description)
 SELECT N'OPS_REPORTS_READ',N'Read company operational reports'
 WHERE NOT EXISTS(SELECT 1 FROM sec.Permission WHERE PermissionCode=N'OPS_REPORTS_READ');
GRANT EXECUTE ON ops.usp_ApiOperationsReport TO logistics_auth_runtime;
GO




