# Limited SQL runtime account — 11 October 2026

Server: .\MAXSYSTEM

Login/user: LogisticsERP_AuthTestApi

Default and authorized database: LogisticsERP_AuthIntegration

Database role: logistics_auth_runtime

Verified: SQL authentication works, sysadmin=0, db_owner=0, source database access=0, financial read permission=0, user delete permission=0, database ALTER permission=0. The real API passed all 27 HTTP/SQL integration tests under this login; all 13 unit tests also passed. Latest total: 40 passed, 0 failed, 0 skipped. Administrative fixture setup and fault injection use a separate Windows connection, never the API login.

## Grants

| Object | Permissions |
|---|---|
| sec.AppUser | SELECT, INSERT, UPDATE |
| sec.Role | SELECT, INSERT, UPDATE |
| sec.UserRole | SELECT, INSERT |
| sec.Permission | SELECT |
| sec.RolePermission | SELECT, INSERT, UPDATE |
| sec.AuthCredential | SELECT, INSERT, UPDATE |
| sec.AuthRefreshToken | SELECT, INSERT, UPDATE |
| sec.AuthSecurityEvent | SELECT, INSERT |
| Database metadata | VIEW DEFINITION, for the existing readiness object inventory |

DELETE is denied on schema sec. SELECT/INSERT/UPDATE/DELETE/EXECUTE are denied on schema fin. No database-wide data reader/writer roles and no server administrator role were assigned. Normal audit triggers run via SQL ownership chaining.

The login uses CHECK_POLICY=ON and CHECK_EXPIRATION=OFF for this dedicated application test account. The role is scoped to Phase 2 authentication, not future business or financial endpoints. The source database connection and Visual Studio user-secrets were not changed. Existing application records in LogisticsERP_Test were not modified.

## Credential and rerunning

The random SQL password is saved in sql-runtime.credential.xml beside this document using Windows DPAPI via Export-Clixml. It can be decrypted by the current Windows user on this computer; treat it as a local credential artifact and keep it out of Git and shared exports. The password has not been printed in chat or saved as plaintext.

Run Test-LimitedSqlAccount.ps1 from PowerShell 7 in this workspace to retrieve the credential in memory, verify the grants, launch the isolated API temporarily, and run the suite. Run-ExpandedAuthIntegration.ps1 accepts ERP_AUTH_API_CONNECTION for the API and uses ERP_AUTH_FIXTURE_CONNECTION for privileged test preparation. It stops the API and removes temporary environment settings afterward. Results are preserved in test-results/limited-sql-auth.trx.

No action is required in Visual Studio to use the existing application connection. Switching Visual Studio to this account would also switch to the isolated integration database and is a separate configuration step.
