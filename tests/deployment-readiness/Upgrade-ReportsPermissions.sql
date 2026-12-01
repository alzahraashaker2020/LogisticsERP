SET NOCOUNT ON;SET XACT_ABORT ON;
IF DB_NAME() NOT IN(N'LogisticsERP_Test',N'LogisticsERP_UpgradeValidation') THROW 61200,'Approved logistics database required.',1;
IF DATABASE_PRINCIPAL_ID(N'logistics_auth_runtime') IS NULL THROW 61201,'Expected limited runtime role required.',1;
BEGIN TRAN;
-- Remove the blanket deny only; finance tables remain inaccessible unless explicitly allowed below.
REVOKE SELECT ON SCHEMA::fin FROM logistics_auth_runtime;
REVOKE SELECT ON OBJECT::fin.ApiShippingCharge FROM logistics_auth_runtime;
REVOKE SELECT ON OBJECT::ops.ShippingFeeCollection FROM logistics_auth_runtime;
REVOKE SELECT ON OBJECT::ops.CustomerRefund FROM logistics_auth_runtime;
GRANT SELECT (FinancialAccountID,CompanyID,PartyType,MerchantID,CourierID,AgentID) ON OBJECT::fin.FinancialAccount TO logistics_auth_runtime;
GRANT SELECT (SettlementID,FinancialAccountID,SettlementNo,CreatedAt,StatusCode,GrossAmount,AdjustmentAmount,NetAmount) ON OBJECT::fin.Settlement TO logistics_auth_runtime;
GRANT SELECT (PaymentID,FinancialAccountID,PaymentNo,PaidAt,StatusCode,PaymentMethodCode,Amount) ON OBJECT::fin.Payment TO logistics_auth_runtime;
GRANT SELECT (ShipmentID,CompanyID,FinalizedAt,HolderType,CourierID,AgentID,FeeDue,HolderShare,CompanyShare) ON OBJECT::fin.ApiShippingCharge TO logistics_auth_runtime;
GRANT SELECT (ShippingFeeCollectionID,CompanyID,ShipmentID,ReferenceNo,CollectionAt,HolderType,CourierID,AgentID,Amount) ON OBJECT::ops.ShippingFeeCollection TO logistics_auth_runtime;
GRANT SELECT (CustomerRefundID,CompanyID,ShipmentID,Reference,RefundedAt,FinancialAccountID,Method,Amount) ON OBJECT::ops.CustomerRefund TO logistics_auth_runtime;
COMMIT;
