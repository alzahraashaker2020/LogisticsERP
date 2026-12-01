## التقسيم الحالي للـBackend

`LogisticsERP.Data` يستخدم Entity Framework Core، و`LogisticsERP.Application` يحتوي خدمات الأعمال وعقود الـRepositories. الـAPI يستدعي الخدمات بدون SQL. ردود JSON تشمل `viewModel`, `statusCode`, `statusMessage`، وAngular محدث للتعامل معها. راجع [BACKEND_LAYERING.md](BACKEND_LAYERING.md) للهيكل والحدود ونتائج التحقق والنسخة الاحتياطية.

# Logistics ERP — Backend Phase 1 (.NET 10)

## Scope
Foundation only: Clean Architecture projects, SQL Server connectivity probe, read-only DB object inventory, Swagger in Development, liveness/readiness, correlation ID, Problem Details, structured logging and xUnit tests. **No financial writes, no migrations, no JWT/login or business APIs yet.**

## Prerequisites
- .NET **10 SDK** (`dotnet --info`)
- SQL Server 2022 and existing `LogisticsERP_Test` database, Phase 1–6 deployed
- Visual Studio with .NET 10 support, or VS Code + C# Dev Kit
- Network access to NuGet for first `dotnet restore`

## Quick start (Windows PowerShell)
```powershell
cd LogisticsERP_Backend_Phase1_NET10
.\scripts\setup-user-secrets.ps1
.\scripts\run.ps1
```
Sample Windows integrated auth for local **development only**:
```
Server=localhost;Database=LogisticsERP_Test;Integrated Security=True;Encrypt=True;TrustServerCertificate=True;
```
Use the actual SQL Server instance name. `TrustServerCertificate=True` is a local-development workaround only; use a trusted server certificate in staging/production.

## Manual commands
```powershell
dotnet restore LogisticsERP.sln
dotnet build LogisticsERP.sln
dotnet test LogisticsERP.sln
dotnet run --project src/LogisticsERP.Api --launch-profile http
```
Endpoints (development):
- http://localhost:5086/swagger
- http://localhost:5086/health/live — process up, does not require DB
- http://localhost:5086/health/ready — SQL SELECT 1, returns 503 if unavailable
- http://localhost:5086/api/v1/system/info — application info
- http://localhost:5086/api/v1/system/database-readiness — required SQL objects; 503 on missing objects

In a second terminal: `.\scripts\smoke-test.ps1`.

## Security / operational notes
- Connection string is required at startup and intentionally **not** in tracked JSON files.
- This foundation makes read-only SQL queries. A restricted read-only health-check identity may be used now. Financial API executor role `logistics_api_executor` was created in Phase 5 but no login/user assigned; provision it with least privilege in Phase 2+.
- **System info, schema inventory, Swagger and health endpoints are unauthenticated in this development foundation.** Before internet deployment, restrict internal diagnostics, Swagger and readiness via network policy and/or authorization.
- Correlation ID is accepted only with a safe ASCII character set and length.
- No secrets are logged, and 500/503 responses do not return SQL exception details.
- The readiness inventory is a minimal gate, **not** a substitute for Phase 6 regression.
- Database startup failure from missing config is intentional. A database outage after startup should yield `/health/ready` 503 while liveness stays healthy.
- Backend Phase 2 will add JWT auth, per-request RBAC, SQL actor context, protected diagnostics, and database identity.

## Verification status
The deliverable was authored and statically checked in this environment, which **does not have the .NET SDK**. `dotnet restore`, `build`, `test`, and live SQL integration must be run on your machine. No claims of a successful compile/runtime test are made.

