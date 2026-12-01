# Merchants, couriers and agents — 11 October 2026

Verified suite: **65 passed, 0 failed, 0 skipped**: 13 unit tests and 52 HTTP/SQL integration tests, including 10 new party scenarios. Tested with the restricted SQL runtime login against LogisticsERP_AuthIntegration. LogisticsERP_Test records and permissions were not changed.

## Delivered files

Original project: D:\Projects\Logistics\Final Doc for logistics ERP\LogisticsERP_Backend_Phase2_NET10_Complete

- src/LogisticsERP.Api/Endpoints/PartyEndpoints.cs: HTTP routes.
- src/LogisticsERP.Application/Parties/PartyContracts.cs: requests, responses and repository contract.
- src/LogisticsERP.Infrastructure/Database/SqlPartyRepository.cs: SQL operations and validation.
- Program.cs, DependencyInjection.cs and CoreConcurrencyOperationFilter.cs: registration, authorization and Swagger header input.
- tests/LogisticsERP.Tests/PartyIntegrationTests.cs: new integration scenarios.
- database/Phase4_Parties_Deployment.sql: six permission codes and restricted runtime grants. Applied only to the isolated test database.

## Routes and payloads

Base routes are /api/v1/parties/merchants, /couriers and /agents. Each supports GET list, GET /{id}, POST, PUT /{id}, PATCH /{id}/active. Lists support page, pageSize, search and isActive, using the existing Core pagination limits (pageSize at most 100).

Merchant/agent: GET and PUT /{id}/branches. Courier/agent: GET and PUT /{id}/coverage. Swagger groups are Parties: merchants, Parties: couriers and Parties: agents.

Merchant POST/PUT example:
```json
{"code":"M001","name":"Merchant","mobile":"01000000000","email":"merchant@example.com","address":"Cairo","isActive":true}
```
Courier example:
```json
{"code":"C001","name":"Courier","mobile":"01000000000","nationalId":"123456789","branchId":1,"isActive":true}
```
Agent example:
```json
{"code":"A001","name":"Agent","email":"agent@example.com","commercialRegistrationNo":"REG1","taxNo":"TAX1","isActive":true}
```
Activation: {"isActive":false}. PUT replaces editable fields; send all current values. Code/name are required and trimmed. Maximum lengths: code/mobile/nationalId 30, name 200, email 254, address 500, commercialRegistrationNo/taxNo 50. Unsupported fields for an entity type return 400. StatusCode follows IsActive as ACTIVE/INACTIVE.

Branches PUT:
```json
{"items":[{"branchId":1,"isDefault":true,"isActive":true}]}
```
Agents cannot specify isDefault=true. Merchants allow at most one active default branch; zero defaults is allowed. Maximum 100 distinct branch IDs. Branches must belong to the same company; active links require active parents and branches.

Coverage PUT:
```json
{"items":[{"governorateId":1,"areaId":null,"isActive":true}]}
```
Null area means governorate-wide coverage; otherwise the area must belong to that governorate. Maximum 500 distinct governorate/area pairs. Active links require active parties, companies and geography. Governorate-wide and individual-area entries may coexist.

Relationship GET returns an array including inactive history. PUT replaces the desired relationship collection: omitted existing links become inactive, existing IDs are reused, and nothing is deleted. An empty items array deactivates all links; missing/null items returns 400.

## Business rules, concurrency and audit

Approved rule: courier branch transfer is temporarily blocked with 409, including transfer within the same company, pending shipment/custody review. Courier creation still requires a branch in the same company. Merchants and agents can have multiple branch links.

JWT determines company and actor. Foreign-company IDs return 404; duplicate codes within the company return 409. No hard-delete routes exist. Disabling a party does not cascade to shipments, custody or historical links; downstream workflow checks remain later work.

GET detail and relationship GET return ETag. PUT/PATCH require the quoted current tag in If-Match: missing header 428, stale tag 412. Relationship tags are separate from party-detail tags. Tags derive from current content, so they do not detect a historical edit that returns to identical content. Creation returns 201, Location and ETag.

Writes and audit records are transactional; audit failure rolls back changes. Company-level write locking protects concurrent changes but throughput/load tuning remains future work. Runtime grants are narrow SELECT/INSERT/UPDATE on the seven party tables and INSERT on audit; party DELETE is denied. Fixture setup/fault injection uses a separate Windows connection.

Permissions: PARTY_MERCHANTS_READ/MANAGE, PARTY_COURIERS_READ/MANAGE, PARTY_AGENTS_READ/MANAGE. Roles are not expanded automatically. Read and manage permissions are independent.

## View and rerun

Stop debugging, rebuild the original solution and restart it. Swagger on the configured API address (normally http://localhost:5086/swagger) shows the three new groups. There is no frontend screen yet. Successful calls require deployed permission codes and a role explicitly granted the appropriate codes; LogisticsERP_Test has not been deployed or granted these permissions.

Default Test Explorer runs opt-in integrations as skipped: 13 passed, 52 skipped. Full isolated execution uses prepared-tests/Test-LimitedSqlAccount.ps1 in the Codex workspace, with the local encrypted SQL credential; it starts a temporary API on 5187 and stops it afterwards. Evidence: prepared-tests/test-results/parties-auth.trx. Fixture and audit rows remain only in the isolated database.

Integration scenarios cover CRUD/activation, audit, all six permission policies, company isolation, validation and blocked courier transfer, branch links, coverage, inactive parents/default rules, concurrency, audit-failure rollback and Swagger headers.
