# Partial shipment sorting — 11 October 2026

This replaces the previous all-or-nothing business validation rule. Valid shipments are sorted; invalid shipments are reported individually. Rejected shipments keep their real lifecycle state, custody and financial snapshot. NOT_SORTED is an operation outcome, not a new shipment status. NOT_RECEIVED is a rejection reason for shipments that still need receipt, not a forced state change.

## Routes and request

Swagger group Sorting: GET /api/v1/sorting/batches lists paginated company history (page default 1, pageSize default 20, max 100); GET /{id} returns {batch, shipmentIds}. POST creates from the accepted subset.

Find candidates using GET /api/v1/shipments?status=RECEIVED_FROM_MERCHANT. Read each current shipment detail and submit its quoted ETag:
```json
{"warehouseId":1,"items":[{"shipmentId":123,"eTag":"\"0000000000001234\""},{"shipmentId":124,"eTag":"\"0000000000001235\""}]}
```

Use real IDs/tags. Requests require a positive warehouse ID, 1–100 items and distinct positive shipment IDs. Missing required JSON fields, null item objects, duplicate IDs and oversized/empty arrays are structural errors (400). An item's malformed/null tag is reported individually as INVALID_VERSION. A tag is per item in the body, not a batch If-Match header.

## Response and reasons

POST returns {batch, acceptedShipmentIds, rejected, acceptedCount, rejectedCount}. Each rejection contains shipmentId, outcome=NOT_SORTED, reason and a human-readable message. At least one accepted item returns 201 and Location for the created batch. All rejected returns 200 with batch=null, no accepted IDs and no empty persisted batch. Always inspect the counts and rejections, including on HTTP 200/201.

Reasons:
- NOT_FOUND: missing shipment or unavailable to the JWT company; foreign ownership is not disclosed.
- INVALID_VERSION: read shipment detail and supply a quoted tag.
- STALE_VERSION: shipment changed; reload and review before retrying.
- ALREADY_SORTED: already sorted or already in a sorting batch.
- NOT_RECEIVED: receipt timestamp missing; receive the shipment first.
- INVALID_STATE: current status/location cannot be sorted.
- WRONG_WAREHOUSE: belongs to another receiving warehouse/branch.
- INCONSISTENT_CUSTODY: current open custody does not match the warehouse.

Validation precedence is the order above. Warehouse existence/company ownership and active company/branch/warehouse are whole-request requirements (404/409); authorization failures remain 401/403. Every accepted shipment must be RECEIVED_FROM_MERCHANT at WAREHOUSE, match the selected warehouse/branch and have matching open custody.

Accepted items form one transaction: batch/links, SORTED statuses, status histories and audits. Custody/location/financial snapshots remain unchanged. A technical/audit failure rolls back the accepted subset and returns an error; partial business acceptance does not mean technical failures are silently ignored. Concurrent identical requests create one batch; the other returns zero accepted and per-item stale reasons. No re-sorting, batch editing/cancellation or geographic destination bucket workflow is exposed.

## Files, deployment and verification

Original project: D:\Projects\Logistics\Final Doc for logistics ERP\LogisticsERP_Backend_Phase2_NET10_Complete

Source: Application/Sorting/SortingContracts.cs, Infrastructure/Database/SqlSortingRepository.cs, Api/Endpoints/SortingEndpoints.cs beneath src. Tests: tests/LogisticsERP.Tests/SortingIntegrationTests.cs. Deployment: database/Phase8_Sorting_Deployment.sql. POST response contract changed; existing list/detail contracts remain unchanged.

OPS_SORTING_READ/CREATE remain independent. The updated procedure is deployed only on LogisticsERP_AuthIntegration. No LogisticsERP_Test data/schema/permissions are changed and no existing business roles are expanded. Source database needs explicit deployment and role assignments before actual calls can succeed.

Full regression includes eleven sorting scenarios: normal batch, structural inputs, mixed stale acceptance, concurrency, warehouse/state errors, company policies, audit rollback, inconsistent custody/re-sorting, malformed per-item tag, all rejected/no empty batch and unreceived item preserving CREATED/MERCHANT. Full suite also includes assignment and all earlier modules.

Rebuild/restart the original project to view Sorting in Swagger. Full isolated testing from original D: sources uses prepared-tests/Test-OriginalProject.ps1; latest evidence is prepared-tests/test-results/partial-sorting-assignment-original.trx in the Codex workspace. There is no frontend message screen yet; the backend exposes rejection messages for a client to display. Temporary API and injected failure triggers are cleaned up after testing; fixture rows remain only in the isolated database.

Final verified original-project run: **112 passed, 0 failed, 0 skipped** (13 unit + 99 integration tests), duration 16 seconds. Validation-copy also passed all 112. Runtime assignment create/confirm EXECUTE=1; direct Assignment INSERT=0; FinancialSnapshot SELECT/UPDATE=0.

