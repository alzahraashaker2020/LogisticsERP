# Pricing preparation — 11 October 2026

Status: schema review and implementation/test specification prepared. Pricing APIs are not implemented or executed yet. No business records, permissions or schema were changed during preparation.

## Confirmed database model

price.MerchantPrice: MerchantID, GovernorateID, AreaID, ShippingFee.
price.AgentPrice: AgentID, GovernorateID, AreaID, AgentFee.
price.CourierPrice: CompanyID, GovernorateID, AreaID, CourierFee. This is a company tariff, not an individual courier tariff.

All three use EffectiveFrom, nullable EffectiveTo, VersionNo, IsActive and a SQL RowVersion. AreaID is required: governorate-wide fallback is not represented by the existing schema. Amounts are decimal(18,2). Database constraints require nonnegative fees and EffectiveTo > EffectiveFrom. Versions are unique per owner/governorate/area. FinancialSnapshot references the three price IDs, so deleting or rewriting historical price terms could change the meaning of financial history.

## Approved business rule

For the same owner and area, active periods cannot overlap. A price applies when EffectiveFrom <= requested instant and (EffectiveTo is null or requested instant < EffectiveTo). Adjacent periods are permitted. A null end represents an open-ended period. Zero price is permitted by existing schema; negative prices and excess decimal precision are rejected.

## Implementation specification

Use UTC instants in requests and responses; reject ambiguous timestamps without offsets. Normalize precision to the database datetime2 precision before overlap validation.

Create new price versions with server-generated VersionNo under a transaction/owner lock. Do not allow editing owner, area, amount or effective dates of a persisted version. Corrections create a new version. Provide a controlled close-period operation with If-Match/SQL RowVersion; a closure must be after the start and must not silently rewrite financial snapshots. Future version creation and predecessor closure should be atomic when used to replace an open-ended tariff.

Scope every read and mutation by the authenticated company. Merchant/agent ownership is checked through party tables; courier tariffs use JWT company directly. Validate active owners and geography, plus area/governorate consistency. Company scope cannot be supplied by the client. Reject overlap with 409, foreign owner/record IDs with 404, missing If-Match with 428 and stale versions with 412. Audit every mutation in the same transaction. No hard-delete endpoint.

Planned route families: /api/v1/pricing/merchants/{merchantId}, /agents/{agentId}, /couriers. Each will expose paginated history, detail, new version, controlled closure and price resolution for an area and instant. Requests/responses use explicit shippingFee, agentFee or courierFee names. Resolution returns the price ID and version needed for a future immutable shipment/financial snapshot; missing price must produce an explicit business error rather than a zero fallback.

Planned permissions: PRICE_MERCHANTS_READ/MANAGE, PRICE_AGENTS_READ/MANAGE, PRICE_COURIERS_READ/MANAGE. Permission deployment must not expand existing business roles automatically. Restricted runtime SQL grants will be added only to the isolated integration database during validation.

## Integration test matrix

- Creation, server version numbering and detail/list contract for all three tariffs.
- Negative/overprecision amount, reversed/equal dates, offset parsing and database timestamp precision boundaries.
- Area/governorate mismatch, inactive geography/owner and foreign-company isolation.
- All six permissions: unauthenticated 401, unauthorized 403 and separate read/manage policies.
- Overlap cases: equal start, contained period, containing period, crossing start/end and open-ended periods.
- Allowed adjacent periods; resolve immediately before/at the boundary; exclusive end and future prices.
- Same dates in different areas/owners/companies remain independent.
- Concurrent creation cannot create overlaps or duplicate version numbers.
- Closure requires RowVersion and audit; stale closure fails without changes.
- FinancialSnapshot price references remain unchanged after adding a later version.
- Audit failure rolls back price mutations.
- Restricted SQL login, Swagger contracts and complete regression suite.

## Sequence and evidence

1. Add contracts, SQL repository and API routes in validation-copy.
2. Add isolated permission deployment and the integration scenarios above.
3. Execute the full existing 65-test regression suite plus new pricing tests against LogisticsERP_AuthIntegration using the restricted runtime login.
4. Copy only verified source/tests/deployment/documentation to the original D: project, preserving overwritten sources.
5. Document Swagger groups, results and manual examples. Deployment to LogisticsERP_Test remains a separate authorized step.

Known remaining scope: shipment price capture/override authorization, financial posting, discounts/taxes/currency and production performance are not implemented by this preparation. No currency column exists in the reviewed tariff tables; no currency or fallback behavior is being invented.
