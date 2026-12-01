# Authentication integration tests

These HTTP tests target a running instance of the real API. They do not replace authentication or SQL services with mocks. They are skipped unless ERP_AUTH_INTEGRATION_ALLOW_WRITES=YES. Do not enable this flag against LogisticsERP_Test without explicit approval. No integration requests have been run during preparation.

Use a separate, disposable SQL Server database containing the existing ERP schema, company fixtures, and Phase 2 authentication tables. The supplied Phase2_Auth_Deployment.sql explicitly selects LogisticsERP_Test: do not execute it unmodified against a new database. Prepare a reviewed copy with the intended database name. Configure an independently launched API with that database connection and a test-only JWT signing key. Never print or commit credentials.

Provision two disposable active users with credentials: ADMIN has AUTH_USERS_READ; NO_PERMISSION has no effective AUTH_USERS_READ grant. Set environment variables in the process running tests:

- ERP_AUTH_INTEGRATION_URL: dedicated API base URL
- ERP_AUTH_ADMIN_COMPANY, ERP_AUTH_ADMIN_USERNAME, ERP_AUTH_ADMIN_PASSWORD
- ERP_AUTH_NO_PERMISSION_COMPANY, ERP_AUTH_NO_PERMISSION_USERNAME, ERP_AUTH_NO_PERMISSION_PASSWORD
- ERP_AUTH_INTEGRATION_ALLOW_WRITES: YES only after approving writes to the isolated database

Run: dotnet test tests/LogisticsERP.Tests/LogisticsERP.Tests.csproj --filter FullyQualifiedName~AuthIntegrationTests

Login and logout leave audit, refresh-token and last-login records. Cleanup revokes issued tokens where possible; it cannot roll back HTTP requests or erase these records. Reset the disposable database between runs. Serial execution avoids shared-fixture interference. The URL flag is an authorization safeguard, not proof of database isolation: verify the API connection before enabling it.

## Additional coverage to implement with dedicated SQL fixtures

- Wrong password: five failed attempts produce lockout; next login returns 429. Reset only a dedicated user's counters; verify no cross-user impact.
- Inactive account and missing credentials return 401.
- JWT expired by more than 30-second clock skew, wrong issuer/audience, stale stamp, and deactivated user return 401. Generate tokens using a test-only signing key.
- Refresh unknown/malformed/expired returns 401. SQL assertions verify SHA-256 storage, same family, replacement link, and family revocation.
- Concurrent refresh: only one rotation succeeds; replay invalidates the winner's refresh token. Check persisted state as well as HTTP results.
- Logout requires bearer authentication; another user's refresh token cannot be revoked. Other independent login sessions remain available.
- Exercise all six permission policies, read/write distinction, inactive role/permission, and permission removal while JWT is still valid.
- Two-company fixtures: lists are scoped to the token's company; foreign user/role IDs cannot be changed; mismatching companyId returns 403.
- Password change and role updates invalidate existing access and refresh tokens. Verify changes commit atomically.

## Preliminary review findings

- Change-password uses a multi-statement command without an explicit transaction and does not check the conditional password update's affected-row count. A concurrent stamp change can yield 204 without changing the password; a later statement failure can leave partial state. Reproduce with a SQL fixture before changing production code.
- Logout revokes one refresh token, not an access token. The prepared test documents the current contract; decide whether immediate access revocation is required.
- Refresh commits rotation before loading permissions and generating the access token. A subsequent failure may leave a new token persisted but undelivered. Add fault-injection coverage.
- Existing unit tests are not security integration coverage or production sign-off.
