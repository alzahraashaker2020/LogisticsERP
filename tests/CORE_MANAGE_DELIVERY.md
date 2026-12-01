# Branch and warehouse management — 11 October 2026

Final suite: **55 passed, 0 failed, 0 skipped** (13 existing unit tests, 42 real HTTP/SQL integration tests). Nine new integration scenarios exercise management under the restricted SQL runtime login. No application records or permission grants in LogisticsERP_Test were changed.

## Find the delivery

All delivered source is in D:\Projects\Logistics\Final Doc for logistics ERP\LogisticsERP_Backend_Phase2_NET10_Complete:

- src/LogisticsERP.Api/Endpoints/CoreEndpoints.cs: read routes.
- src/LogisticsERP.Api/Endpoints/CoreManagementEndpoints.cs: management routes.
- src/LogisticsERP.Api/Endpoints/CoreConcurrencyOperationFilter.cs: Swagger If-Match input.
- src/LogisticsERP.Application/Core/: DTOs, repository contracts and version helper.
- src/LogisticsERP.Infrastructure/Database/SqlCoreReadRepository.cs and SqlCoreWriteRepository.cs: SQL reads and transactional writes.
- tests/LogisticsERP.Tests/CoreReadIntegrationTests.cs and CoreManageIntegrationTests.cs: business integration tests.
- database/Phase3_CoreRead_Deployment.sql and Phase3_CoreManage_Deployment.sql: explicit permission/grant scripts. Executed only on LogisticsERP_AuthIntegration so far.

The separate validation-copy in the Codex workspace is the build/test environment, not the location the user needs to edit in Visual Studio. Source copies are verified against that tested version.

## APIs

Swagger after rebuilding/restarting: http://localhost:5086/swagger. Read routes appear under **Core master data**; writes under **Core management**. There is no frontend screen yet.

| Method | Endpoint | Permission |
|---|---|---|
| POST | /api/v1/core/branches | CORE_BRANCHES_MANAGE |
| PUT | /api/v1/core/branches/{id} | CORE_BRANCHES_MANAGE |
| PATCH | /api/v1/core/branches/{id}/active | CORE_BRANCHES_MANAGE |
| POST | /api/v1/core/branches/{branchId}/warehouses | CORE_WAREHOUSES_MANAGE |
| PUT | /api/v1/core/warehouses/{id} | CORE_WAREHOUSES_MANAGE |
| PATCH | /api/v1/core/warehouses/{id}/active | CORE_WAREHOUSES_MANAGE |

Creation returns 201, Location and ETag; updates return 200 with the saved entity and new ETag. Read-detail routes return ETag. List pagination remains unchanged.

Branch request:
```json
{"branchCode":"CAIRO01","name":"Cairo branch","address":"Cairo","isActive":true}
```
Warehouse request (branch ID comes from the POST URL and cannot be changed by PUT):
```json
{"warehouseCode":"MAIN","name":"Main warehouse","isDefault":true,"isActive":true}
```
Activation request:
```json
{"isActive":false}
```

PUT is a full replacement of editable fields: always send current code, name, address for branches, and current default/active settings. Omitted isActive defaults to true; omitted isDefault defaults to false. Branch code max 30, warehouse code max 30, name max 200, branch address max 500; codes and names are trimmed and required. Inactive default warehouses cannot be submitted. Null/missing activation value returns 400.

## Concurrency and default rules

Before editing, GET the record detail, copy its quoted ETag response header into the Swagger **If-Match** field, then submit PUT or PATCH. Missing If-Match returns 428; an outdated value returns 412 without changing data. This is a content-derived version token, not a SQL rowversion: a record that returns to exactly the same content has the same tag. It prevents overwriting a currently different state but does not detect every intervening historical edit.

The approved rule is implemented: at most one active default warehouse per branch; selecting another active warehouse as default clears the old default automatically in the same transaction. The previous default cannot be deactivated or cleared without choosing a replacement first. After switching, read its fresh ETag before deactivating it. Empty branches may initially have no default. No warehouse is silently selected as default.

Branch codes are unique per company; warehouse codes per branch. Database uniqueness conflicts return 409. Branch/company ownership comes from the validated JWT, never a client companyId. Foreign IDs return 404 when the request has the required If-Match header. No warehouse movement between branches and no hard-delete endpoints are provided.

Active warehouses cannot be created/enabled under inactive branches or companies. Branch deactivation changes only the branch; it does not cascade to shipments or warehouses. No claim is made that it enforces downstream shipment workflow rules, which are part of later modules.

Core mutations serialize on the company/parent branch before changing warehouse defaults; this favors correctness but may reduce write throughput within a company. Load tuning remains future work.

## Audit and permissions

Entity mutation, old-default demotion and admin.AuditLog inserts share one transaction. Audit records include company, actor, branch, entity, action and before/after JSON. A failed audit insert rolls back the business changes. The API runtime login has only INSERT on admin.AuditLog and narrow INSERT/UPDATE on core.Branch/core.Warehouse; no core DELETE, financial access, db_owner or sysadmin grants are added. Test preparation and fault injection use the separate Windows connection.

Business roles require the relevant read and manage codes; no existing role is expanded automatically. The permission scripts add codes/grants, but assigning API permissions to user roles is a separate explicit step.

## Try it safely

1. Stop debugging (Shift+F5), rebuild the original solution, and open Test Explorer. Default Run All gives 13 passed and 42 skipped; integration runs are opt-in.
2. Start once with F5 and open Swagger. The two Core groups show the contracts.
3. Actual successful calls require a database where both Phase3 scripts are deployed and a test user's role is granted the relevant Core codes. Do not deploy these scripts on LogisticsERP_Test without explicit approval. Currently only the isolated integration database is prepared.
4. To rerun the complete isolated suite, use PowerShell 7 with prepared-tests/Test-LimitedSqlAccount.ps1 in the Codex workspace. It loads the local encrypted SQL credential, starts a temporary API on port 5187, runs all tests, and stops it. Disposable API account passwords are regenerated in memory and not retained for manual Swagger login.

Latest evidence is prepared-tests/test-results/limited-sql-auth.trx. The temporary API and fault-injection triggers are cleaned up after testing; fixture/audit records remain in the isolated database. The existing AuthService unused-logger warning remains.

Next planned delivery: merchant/courier/agent master data and their branch/coverage relationships, after reviewing those schemas and business constraints. Company/geography write administration and downstream shipment restrictions remain separately scoped decisions.

