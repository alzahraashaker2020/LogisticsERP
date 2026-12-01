# Receiving shipments and custody — 11 October 2026

## APIs

PATCH /api/v1/shipments/{id}/receive, permission OPS_SHIPMENTS_RECEIVE:
```json
{"warehouseId":1,"notes":"Received from merchant"}
```
warehouseId is required and positive; optional notes max 1000. Read GET /api/v1/shipments/{id} first and pass its quoted SQL RowVersion ETag in If-Match. Missing header returns 428, malformed tag 400, stale tag 412. Success returns 200 with updated shipment and a new ETag. Swagger group Shipments includes the required If-Match input.

GET /api/v1/shipments/{id}/custody requires OPS_SHIPMENTS_READ and returns an array ordered by custody ID, including closed and current intervals. It exposes holderType, warehouse/courier/agent IDs, fromAt, toAt and confirmedByUserId. A null toAt identifies the current holder. Shipment detail now also includes receivingWarehouseId and receivedAt.

## Rules and transaction

Only CREATED shipments at MERCHANT with no previous received timestamp/warehouse can be received. The company, branch and chosen warehouse must be active; the warehouse must belong to the shipment branch and JWT company. Other-company shipments/warehouses return 404. Wrong branch, inactive warehouse/branch/company, repeated receipt or inconsistent custody returns 409. After successful receipt, retrying with the old ETag returns 412; retrying with the fresh ETag returns 409 rather than recording another transition.

The procedure closes the open MERCHANT interval, creates one open WAREHOUSE interval, sets ReceivingWarehouseID/ReceivedAt, changes status to RECEIVED_FROM_MERCHANT and location to WAREHOUSE, sets IsLockedForMerchantEdit=true, and inserts status history and before/after audit. All steps share one transaction. Concurrent receipt attempts with the same tag result in one success and one stale response. Existing filtered uniqueness also prevents multiple open custody intervals per shipment.

New API-created shipments now start with an open MERCHANT custody interval in the creation transaction. Legacy CREATED shipments with no custody rows are supported at receipt: a closed merchant interval is seeded from CreatedAt to the receipt time, with the receiver recorded as confirming user. This is inferred legacy history, not evidence that the creator originally confirmed custody. Historical custody with no current interval is rejected for reconciliation; a non-MERCHANT current holder or future interval is rejected. UTC times match the existing whole-second database precision. Same-second transfer can produce a zero-length closed interval, which the database permits.

The merchant shipping snapshot fixed at creation is unchanged by receipt. No courier/agent assignment, accounting entry, collection or settlement is posted. Receiver identity comes from JWT. Notes are recorded in status history and audit; they do not alter the shipment description.

Company and shipment locks plus SQL RowVersion protect concurrency. Runtime SQL permissions remain narrow: SELECT on custody, EXECUTE on the receiving procedure; direct custody INSERT/UPDATE/DELETE remains denied. Existing shipment/history direct write and financial-table restrictions are retained. No existing business role gets receiving permission automatically.

## Files and deployment

Original project: D:\Projects\Logistics\Final Doc for logistics ERP\LogisticsERP_Backend_Phase2_NET10_Complete

- src/LogisticsERP.Application/Shipments/ShipmentContracts.cs
- src/LogisticsERP.Infrastructure/Database/SqlShipmentRepository.cs
- src/LogisticsERP.Api/Endpoints/ShipmentEndpoints.cs
- src/LogisticsERP.Api/Endpoints/CoreConcurrencyOperationFilter.cs
- tests/LogisticsERP.Tests/ReceivingIntegrationTests.cs
- database/Phase7_Receiving_Deployment.sql
- database/Phase6_Shipments_Deployment.sql now also seeds merchant custody at creation.

Phase7 is self-contained for the creation-procedure update and receipt procedure, permission and grants. It retains ANSI_NULLS/QUOTED_IDENTIFIER settings needed by filtered indexes. No table/index schema changes or bulk history backfills are performed. Applied only on LogisticsERP_AuthIntegration. LogisticsERP_Test records, schema and permissions remain unchanged.

Stop debugging, rebuild and restart the original solution to view the two routes in Swagger (normally http://localhost:5086/swagger). Successful calls require the database deployment and explicit role assignments. The source database is not deployed. Default Test Explorer runs 13 unit tests and skips 80 opt-in integrations.

## Verification

Final original D: project run: **93 passed, 0 failed, 0 skipped**, duration 11 seconds. Runtime checks: receipt EXECUTE=1, custody SELECT=1, direct custody INSERT/UPDATE=0, direct shipment UPDATE=0, financial SELECT=0.

93 regression tests (prior 84 plus 9 new receiving scenarios): happy-path custody/status/edit lock/audit/snapshot, missing/stale/repeated receipt, concurrent receipt, active same-branch warehouse, policies/company isolation, audit rollback with original ETag still usable, legacy custody seeding, inconsistent holder/input validation and Swagger If-Match contract. Validation-copy passed all 93 with no failures/skips. Full original-project execution uses prepared-tests/Test-OriginalProject.ps1 on the isolated database with the restricted SQL login. Final evidence: prepared-tests/test-results/receiving-original.trx in the Codex workspace.

Temporary API on 5187 and injected failure triggers are cleaned up; fixtures remain only in the isolated database. This validates covered receiving scenarios, not the remaining shipment lifecycle or production throughput.

Next module: sorting/assignment and transfer from warehouse to courier or agent, with coverage checks, pending assignment costs and explicit custody confirmation. Bulk scanning and cross-branch transfers remain separately scoped.

