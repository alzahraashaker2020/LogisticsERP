# Assignment and custody confirmation — 11 October 2026

## Routes and example

Swagger group Assignments:
- GET /api/v1/shipments/{id}/assignments — OPS_ASSIGNMENTS_READ; returns assignment history for the JWT company.
- POST /api/v1/shipments/{id}/assignment — OPS_ASSIGNMENTS_CREATE; requires current shipment If-Match.
- PATCH /api/v1/shipments/{id}/assignment/{assignmentId}/confirm — OPS_ASSIGNMENTS_CONFIRM; requires current shipment If-Match; no JSON body is required.

Read shipment detail for its quoted ETag, then POST:
```json
{"assigneeType":"COURIER","assigneeId":1}
```
Use AGENT for an agent. Type and positive ID are required. Creation returns 201, Location pointing to history, {assignment, priceId, fee}, and the new shipment ETag. Use that tag for confirmation. Confirmation returns 200, updated assignment, a new shipment ETag and null priceId/fee fields (cost was captured at creation). Missing tag is 428, malformed tag/input 400, stale version 412; missing/foreign IDs are 404 and business conflicts 409. The response ETag versions the shipment, not an assignment RowVersion; the assignment table has no RowVersion.

## Business rules

This supports first assignment only: a SORTED warehouse shipment with no prior assignment and matching open warehouse custody. Company, branch and warehouse must be active. A courier must be active in the shipment branch with active governorate-wide or matching-area coverage. An agent must be active, have an active link to the shipment branch and active governorate-wide/matching-area coverage. Foreign parties are not disclosed.

Exactly one applicable CourierPrice (company/area) or AgentPrice (agent/area) is required at the server UTC assignment instant. The procedure fixes the price ID and cost in the existing FinancialSnapshot. Initial merchant shipping fees and references remain unchanged. Snapshot must exist, have no previous courier/agent price, no approval and zero collections. There is no silent zero fallback. No ledger, payment or settlement is posted.

Assignment record starts PENDING (existing ref.AssignmentStatus); shipment becomes ASSIGNED_TO_COURIER or ASSIGNED_TO_AGENT. Location and custody remain WAREHOUSE. Creating an assignment does not claim physical handover.

Confirmation rechecks active assignee, branch links and coverage, active warehouse/branch, pending assignment and consistent warehouse custody. It closes warehouse custody, opens COURIER/AGENT custody tied to AssignmentID, sets ReceiptConfirmedAt and assignment CONFIRMED, and moves shipment to RECEIVED_BY_COURIER/RECEIVED_BY_AGENT and the corresponding location. Existing receiving metadata stays as origin history. Financial cost remains fixed at assignment; confirmation does not reprice it.

Confirmation is an authorized operator action recorded with the JWT actor. It is not a self-service courier/agent login acknowledgement; binding party accounts and recipient-specific access is later work. Do not interpret the operator audit as an electronic recipient signature.

Each create/confirm is one transaction with status history and before/after audit. Failures roll back cost/status/custody changes. Company/shipment locks and SQL RowVersion prevent double assignment or confirmation. Repeated confirmation with an old tag returns 412; with a current tag it returns 409. Cancellation, reassignment, cross-branch transfer and batch assignment are not exposed.

## Delivery and database access

Original project: D:\Projects\Logistics\Final Doc for logistics ERP\LogisticsERP_Backend_Phase2_NET10_Complete

- src/LogisticsERP.Application/Assignments/AssignmentContracts.cs
- src/LogisticsERP.Infrastructure/Database/SqlAssignmentRepository.cs
- src/LogisticsERP.Api/Endpoints/AssignmentEndpoints.cs
- Program.cs, DependencyInjection.cs and CoreConcurrencyOperationFilter.cs register policies/routes/services/headers.
- tests/LogisticsERP.Tests/AssignmentIntegrationTests.cs
- database/Phase9_Assignments_Deployment.sql

Deployment adds two narrowly granted procedures, three permission codes and SELECT on Assignment; direct assignment writes are denied. Financial direct SELECT/UPDATE remain denied: ownership chaining permits only the stored procedure's scoped snapshot update. Existing roles are not expanded automatically. Applied only on LogisticsERP_AuthIntegration. LogisticsERP_Test records/schema/permissions remain unchanged and need separate explicit deployment before successful calls.

## Verification

Eight assignment integration scenarios: courier/agent cost capture and confirmed custody, input/header/coverage/price requirements, concurrent creation/confirmation, policies/company isolation, creation audit rollback including cost, confirmation audit rollback including custody, inactive assignee/repeated confirmation and Swagger required tags. Full regression includes partial sorting and all earlier modules. Evidence: prepared-tests/test-results/partial-sorting-assignment-original.trx in the Codex workspace.

Rebuild/restart to view Assignments and the changed Sorting result contract in Swagger. Default Test Explorer runs 13 unit tests and skips opt-in integration tests. Full original project run: prepared-tests/Test-OriginalProject.ps1 against the isolated database with restricted runtime login. Temporary API 5187 and failure triggers are cleaned up; test fixture rows remain only in the isolated database. Production load testing and the remaining lifecycle are not covered by this delivery.

Next: out-for-delivery and delivery attempts, then return workflows and collections.

Final verified original-project run: **112 passed, 0 failed, 0 skipped** (13 unit + 99 integration tests), duration 16 seconds. Validation-copy also passed all 112. Runtime assignment create/confirm EXECUTE=1; direct Assignment INSERT=0; FinancialSnapshot SELECT/UPDATE=0.

