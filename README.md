# LogisticsERP

Logistics ERP backend and Arabic Angular web application, exported from the latest local project on 2026-12-01.

## Included scope
- Shared-database multi-tenancy, independent platform administration, tenant users and roles, and permissions per screen action.
- Authentication, JWT, refresh-token rotation, logout, branch and partner access boundaries.
- Branches, warehouses, merchants, couriers, agents, coverage and regional pricing.
- Shipment creation, receiving, sorting, bulk assignment, delivery, returns and tracking.
- Collections, shipping fees, cash custody handovers, settlements, payments and operational/financial reports.
- Excel templates/import workflows, QR scanning/printing, waybills and company branding.

## Stack and layout
- .NET 10 / ASP.NET Core API: `src/LogisticsERP.Api`
- Business services and repository contracts: `src/LogisticsERP.Application`
- Entity Framework Core / SQL Server data access: `src/LogisticsERP.Data`
- Domain: `src/LogisticsERP.Domain`
- Angular 22 application: `frontend/LogisticsERP.Web`
- xUnit integration and unit tests: `tests/LogisticsERP.Tests`
- SQL deployment and upgrade scripts: `database`

## Local setup
Install the .NET 10 SDK, SQL Server 2022 and Node/npm compatible with the versions in the frontend lockfile. Restore the required SQL schema using the deployment documentation; the repository contains schema/upgrade scripts, not a database backup. Review script targets and ordering before running upgrades.

The application database is `LogisticsERP_Test`. Write-enabled integration tests use the separate `LogisticsERP_UpgradeValidation` database. Never point integration writes at the application database.

Configure `ConnectionStrings:LogisticsERP` and `Jwt:SigningKey` using .NET user-secrets or environment variables. Use your own strong signing key and database access. Read `README_PHASE2.md` for authentication configuration, and `SAAS_GUIDE.md` for platform bootstrap. No working login passwords are included.

```powershell
dotnet restore LogisticsERP.sln
dotnet build LogisticsERP.sln
dotnet run --project src/LogisticsERP.Api --launch-profile http
```

In a separate terminal:

```powershell
cd frontend/LogisticsERP.Web
npm ci
npm start
```

Open http://127.0.0.1:4200. The development API uses port 5086. Platform administration is available at `/platform`.

## Tests

```powershell
dotnet test LogisticsERP.sln
cd frontend/LogisticsERP.Web
npm test -- --watch=false
```

Integration tests require the explicit test environment configuration and isolated database described in `tests/`. Tests requiring SQL/API fixtures skip when those fixtures are not configured; a default test run alone is not evidence of full integration coverage.

## Documentation
- [Backend architecture](BACKEND_LAYERING.md)
- [SaaS and tenant isolation](SAAS_GUIDE.md)
- [Tenant users and action permissions](docs/TENANT_ADMINISTRATION_GUIDE.md)
- [QR and tracking](QR_TRACKING_GUIDE.md)
- [Reports](REPORTS_GUIDE.md)
- [Architecture and user manuals](docs/handovers/2026-10-19/)

Historical handover documents describe their dated baseline. The current source and tenant-administration guide include later changes.

## Repository contents
Local credentials, SQL backups, generated binaries, node_modules, build caches, execution logs, test results and operational spreadsheets/screenshots are excluded. A local access-helper script was sanitized before publication. Provision your own credentials; do not reuse test-fixture passwords in deployed environments.
