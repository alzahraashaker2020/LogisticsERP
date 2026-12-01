# Core master data — first delivery, 11 October 2026

Implemented: read APIs with real SQL access, company isolation, independent permissions, bounded pagination, literal text search, and active-status filters. Final suite: 46 passed, 0 failed, 0 skipped (13 unit tests, 33 integration tests), with the API using LogisticsERP_AuthTestApi on LogisticsERP_AuthIntegration.

| GET endpoint | Permission | Scope |
|---|---|---|
| /api/v1/core/company | CORE_COMPANY_READ | Current JWT company only |
| /api/v1/core/branches | CORE_BRANCHES_READ | Current company |
| /api/v1/core/branches/{id} | CORE_BRANCHES_READ | Current company; foreign/missing IDs return 404 |
| /api/v1/core/warehouses | CORE_WAREHOUSES_READ | Current company through Branch.CompanyID |
| /api/v1/core/warehouses/{id} | CORE_WAREHOUSES_READ | Current company; foreign/missing IDs return 404 |
| /api/v1/core/governorates | CORE_GEOGRAPHY_READ | Shared reference data |
| /api/v1/core/areas | CORE_GEOGRAPHY_READ | Shared reference data |

List parameters: page (default 1, maximum 1000000), pageSize (default 20, maximum 100), search (maximum 200 characters; code/name including Arabic geographic names), isActive (optional true/false). Warehouses additionally accept branchId; areas accept governorateId. Filter IDs must be positive. IDs from a different company return an empty filtered warehouse list. Lists return items, totalCount, page, pageSize. Results are ordered by primary key. Count and rows are separate statements, so concurrent changes can affect consistency between them; snapshot pagination is not promised.

An extra companyId query parameter cannot override JWT company ownership. Geography is shared because those tables have no CompanyID. No per-user branch restriction has been inferred: a granted branch-read permission currently permits reading all branches of the token's company. Business rules for restricting particular users to branches remain to be specified.

The Application project holds DTOs and ICoreReadRepository; Infrastructure implements parameterized SQL reads; Api validates requests and applies policies. Invalid query binding now returns a 400 ProblemDetails response rather than the previous generic 500 response. Tenant IDs come from the validated JWT.

## Database deployment

Phase3_CoreRead_Deployment.sql adds four permission codes and, when logistics_auth_runtime exists, grants it SELECT on the five core objects. It does not grant any business role these API permissions automatically. Assign the required codes through the existing role-permission workflow before using the endpoints. Only LogisticsERP_AuthIntegration received this script during testing; LogisticsERP_Test has not been changed. Using the new endpoints against the original database requires separately approved permission deployment and role assignment. Until then, callers without the new codes receive 403.

The runtime account still has no source database access, financial read/write rights, core write rights, db_owner membership or sysadmin membership. Core geography/tenant fixtures were created by the separate test-admin connection. Disposable fixture/audit records remain only in the integration database. The temporary API stops after the suite.

## Acceptance evidence

Six added integration scenarios verify unauthenticated 401 versus unauthorized 403, company/branch/warehouse isolation, detail reads, foreign warehouse filtering, default/explicit pagination and active filtering, literal wildcard search, invalid query values, shared governorates/areas, independent policies, and immediate permission removal. All previous authentication/security tests remain passing. Evidence: prepared-tests/test-results/limited-sql-auth.trx in the workspace.

## Remaining scope and implementation order

This is the first read-only slice, not completion of master-data CRUD or the whole backend.

1. Core management: branch/warehouse create/update/activate, unique codes within the correct scope, default-warehouse rules, audit strategy and concurrency. Company and geography administration scope must be defined before exposing writes.
2. Parties: merchant/courier/agent reads and management; branch links and coverage.
3. Pricing: merchant/courier/agent prices, quote calculation and override approval rules.
4. Shipment workflow: create/edit, sorting, manifests, assignment, custody, attempts and allowed status transitions.
5. Returns, collections and cash handover: use existing procedures where present; define cancellation and idempotency.
6. Settlements/payments/ledger/reconciliation: review and reuse existing financial procedures, test posting/reversal/tenant checks, then grant narrow execution rights.
7. Imports, operational/financial reports and required exports.
8. End-to-end acceptance, least-privilege regression, load/concurrency checks, production configuration and frontend API contracts.

Each slice requires reviewed schema/business rules, DTOs and validation, permission and company checks, real-database integration tests for success/failure, Swagger documentation, and a delivery note. Scope approval and acceptance criteria determine completion; no calendar estimate is asserted yet.
