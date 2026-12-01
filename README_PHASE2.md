# Logistics ERP — Backend Phase 2 (.NET 10)

This archive **extends the Phase 1 solution**. Open `LogisticsERP.sln` in Visual Studio. Existing API system and health endpoints are preserved.

## Prerequisites
1. Back up `LogisticsERP_Test`.
2. Run `database/Phase2_Auth_Deployment.sql` against **LogisticsERP_Test** in SSMS. The migration is additive; it uses existing `sec.AppUser`, `sec.Role`, `sec.UserRole`. It does **not** modify financial tables.
3. Keep your existing SQL connection string in the `LogisticsERP.Api` user-secrets. **User-secrets are per-project, not stored in this ZIP.** If this is a new extracted folder and Visual Studio generates a new user-secrets ID, re-enter the connection string.
4. Add a cryptographically random JWT signing key (64+ random bytes recommended) to user-secrets:

```powershell
dotnet user-secrets init --project src/LogisticsERP.Api
dotnet user-secrets set "Jwt:SigningKey" "REPLACE_WITH_A_LONG_RANDOM_SECRET" --project src/LogisticsERP.Api
```
Generate a key using PowerShell:
```powershell
$bytes = New-Object byte[] 64
[System.Security.Cryptography.RandomNumberGenerator]::Fill($bytes)
$key = [Convert]::ToBase64String($bytes)
dotnet user-secrets set "Jwt:SigningKey" "$key" --project src/LogisticsERP.Api
```
The `Jwt:SigningKey` **must never** be committed to Git or stored in appsettings.json. Access tokens expire in 15 minutes. Refresh tokens expire after 7 days and are stored as SHA-256 digests.

## Bootstrap first administrator (Development only)
The database already has `sec.AppUser` records; **do not create a duplicate administrator**. Choose an **existing active** `UserID` (e.g., check `SELECT UserID,CompanyID,Username,IsActive,StatusCode FROM sec.AppUser`). Run from project root:

```powershell
dotnet run --project src/LogisticsERP.Api -- --bootstrap-admin
```
Type the UserID and a strong password when prompted. The command is restricted to Development and **will not overwrite existing credentials**. It creates a `SYSTEM_ADMIN` role scoped to that user's company and grants only the six Phase 2 permissions. Never use this command for routine password resets.

## Run and verify
```powershell
dotnet restore LogisticsERP.sln
dotnet build LogisticsERP.sln
dotnet test LogisticsERP.sln
dotnet run --project src/LogisticsERP.Api --launch-profile http
```
- `http://localhost:5086/swagger`
- `http://localhost:5086/health/live`
- `http://localhost:5086/health/ready`
- `http://localhost:5086/api/v1/system/database-readiness`

## Authentication flow
`POST /api/v1/auth/login` JSON `{"companyId":1,"username":"YOUR_USERNAME","password":"YOUR_PASSWORD"}` returns `accessToken`, `refreshToken`, `expiresInSeconds`.
Click Swagger **Authorize** and enter the access token. `GET /api/v1/auth/me` returns the current identity and permissions.
`POST /api/v1/auth/refresh` with `{"refreshToken":"..."}` rotates the refresh token. Reusing a revoked token revokes its entire family.
`POST /api/v1/auth/logout` with `{"refreshToken":"..."}` revokes that token. `POST /api/v1/auth/change-password` revokes all sessions and changes security stamp.

## Protected APIs
- `GET /api/v1/security/users` (`AUTH_USERS_READ`)
- `POST /api/v1/security/users` (`AUTH_USERS_MANAGE`)
- `PATCH /api/v1/security/users/{id}/active` (`AUTH_USERS_MANAGE`)
- `GET /api/v1/security/roles`, `GET /api/v1/security/permissions` (`AUTH_ROLES_READ`)
- `POST /api/v1/security/roles`, `PUT /api/v1/security/roles/{id}/permissions` (`AUTH_ROLES_MANAGE`)
- `POST /api/v1/security/users/{id}/roles` (`AUTH_USER_ROLES_MANAGE`)
- `GET /api/v1/security/audit` (`AUTH_AUDIT_READ`)

**Company isolation:** company IDs in authenticated endpoints come from the validated token; requests cannot administer other companies. Existing `sec.AppUser` and `sec.Role` are reused. No business DELETE endpoints.

## Limitations / remaining hardening
- This release is a **source delivery**, not a verified build on this machine (the .NET SDK is unavailable here). Run `dotnet build` and `dotnet test` locally before acceptance.
- API executor DB account requires narrowly scoped SELECT/INSERT/UPDATE on new auth tables plus existing `sec.AppUser`, `sec.Role`, `sec.UserRole`. The previous Phase 5 executor role may have **only EXECUTE** privileges: grant the minimal additional permissions explicitly, or migrate these data operations to audited stored procedures before production. Do not give db_owner.
- Security audit captures login success/failure and bootstrap. Administrative change audit, rate limiting, MFA, secret rotation, lockout recovery, password reset, and production integration tests remain hardening work; **do not claim production security sign-off**.
- Development user-secrets, Swagger, and SQL `TrustServerCertificate=True` are not production defaults.
- Do not run `--bootstrap-admin` for a user with existing credentials.
