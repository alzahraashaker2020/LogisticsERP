# Pricing delivery — 11 October 2026

## Implementation

Three Swagger groups: Pricing: merchants, Pricing: agents, Pricing: couriers. Merchant and agent prices belong to individual parties; courier prices belong to the authenticated company, not an individual courier. All are scoped to a required governorate/area. No governorate-only fallback exists.

Base routes:
- /api/v1/pricing/merchants/{owner}
- /api/v1/pricing/agents/{owner}
- /api/v1/pricing/couriers

For every base: GET lists paginated history (page default 1, pageSize default 20, max 100; optional areaId). GET /{id} retrieves one version with ETag. POST creates a version and returns 201, Location and ETag. PATCH /{id}/close requires the detail ETag in If-Match. GET base?areaId=123&at=2035-01-01T00%3A00%3A00Z resolves a price. Missing applicable price returns 404; overlapping legacy rows return 409 rather than selecting silently.

Create payload:
```json
{"governorateId":1,"areaId":1,"fee":25.50,"effectiveFrom":"2035-01-01T00:00:00Z","effectiveTo":null}
```
The shared fee field maps to ShippingFee, AgentFee or CourierFee according to the route. GovernorateId, areaId, fee and effectiveFrom are required. Fees are nonnegative decimal(18,2); extra nonzero decimal precision is rejected. Dates require an explicit offset or Z and are returned in UTC. Both stored boundaries and resolution instants are truncated to whole seconds to match the existing datetime2(0) columns; periods that collapse after normalization are rejected.

Approved interval rule: active periods for the same owner/area cannot overlap. Start is inclusive; end is exclusive. Adjacent periods are permitted. An open end means indefinite validity. Versions are assigned by the server. Owner/area/amount/start cannot be edited after creation; correction requires a new version. No delete endpoint exists.

Close payload:
```json
{"effectiveTo":"2035-02-01T00:00:00Z"}
```
Closure must be after the start, cannot be retroactive and cannot extend an existing end. Missing If-Match returns 428; stale SQL RowVersion returns 412. All changes are audited transactionally. SQL RowVersion provides a true monotonic concurrency token, including protection against content reverting to an older value.

Atomic replacement of an active open-ended tariff: add replacePriceId and replaceETag to a new-version POST, using the predecessor's quoted ETag as replaceETag. Its owner and area must match. The new effectiveFrom closes the predecessor and starts the successor in one transaction. Any validation/audit error rolls back the operation. Existing price amounts, IDs and financial snapshot references are not rewritten.

Permission codes: PRICE_MERCHANTS_READ/MANAGE, PRICE_AGENTS_READ/MANAGE and PRICE_COURIERS_READ/MANAGE. Read/manage rights are independent. JWT supplies company and actor. Foreign-party owners return 404. Creation requires an active company/owner and active consistent geography. Company write locks serialize mutations to prevent overlaps and duplicate version allocation; load tuning remains future work.

## Files in the original project

D:\Projects\Logistics\Final Doc for logistics ERP\LogisticsERP_Backend_Phase2_NET10_Complete

- src/LogisticsERP.Application/Pricing/PriceContracts.cs
- src/LogisticsERP.Infrastructure/Database/SqlPricingRepository.cs
- src/LogisticsERP.Api/Endpoints/PricingEndpoints.cs
- Program.cs, DependencyInjection.cs and CoreConcurrencyOperationFilter.cs register policies, services, routes and Swagger headers.
- tests/LogisticsERP.Tests/PricingIntegrationTests.cs
- database/Phase5_Pricing_Deployment.sql

The deployment adds six permission codes and narrow SELECT/INSERT/UPDATE grants on the three pricing tables for logistics_auth_runtime, with price DELETE denied. Existing business roles are not expanded. It was executed only on LogisticsERP_AuthIntegration. LogisticsERP_Test records, permissions and schema are unchanged.

## Verification and use

Full regression target: 75 tests, including 10 new pricing scenarios and the prior 65. Pricing scenarios cover all three types, detail/history/resolution/audit, interval overlaps and exclusive boundaries, input validation, SQL RowVersion closure, concurrent creation, authorization/company isolation, timestamp precision/offset validation, audit-failure rollback, atomic replacement and Swagger contracts. Test evidence is prepared-tests/test-results/pricing-auth.trx in the Codex workspace.

Stop debugging, rebuild the original solution and restart once; open Swagger (normally http://localhost:5086/swagger). Successful database calls require explicitly deployed permission codes and role assignments for the connection in use. The source database has not been prepared for these new permissions. Default Test Explorer runs 13 unit tests and skips 62 opt-in integration tests. Run prepared-tests/Test-LimitedSqlAccount.ps1 to execute the isolated complete suite with the encrypted local SQL credential and temporary API on 5187.

Scope: shipment price capture/override, financial posting, currency/tax/discount policies and production performance remain later work. Financial references are preserved by the implementation; no shipment/financial posting integration test is claimed in this delivery. The existing unused AuthService logger warning remains.
