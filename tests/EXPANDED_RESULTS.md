# Backend authentication review — 10 October 2026

Historical before-fix run: **38 tests, 35 passed, 3 failed, 0 skipped**. This comprises 13 existing unit tests (all passed) and 25 real HTTP/SQL integration tests (22 passed, 3 failed). The three defects below have subsequently been repaired: the final run passed all 40 tests. See FIX_RESULTS.md for changes and final verification.

The real API was built and run from validation-copy with a process-only connection to .\MAXSYSTEM / LogisticsERP_AuthIntegration, bound to 127.0.0.1:5187. JWT keys and account passwords were random and never written to files. Source backend code was not changed. No application records in LogisticsERP_Test were modified during this expanded run.

## Confirmed defects and proposed repairs

### P1 — Password change can partially commit

Location: src/LogisticsERP.Api/Endpoints/AuthEndpoints.cs, lines 18–24.

Test: Password_Change_Is_Atomic_When_Token_Revocation_Fails.

A temporary trigger rejected refresh-token revocation for exactly one disposable test user. The endpoint returned HTTP 500, but the preceding credential update had already persisted a different password hash. The trigger was removed in finally. This proves a password can change even though the request fails and refresh-session invalidation fails.

Repair: explicitly begin a SQL transaction; conditionally update the credential by UserID and original SecurityStamp; require exactly one affected credential row; revoke tokens on the same connection/transaction; commit only when both steps succeed. Return a conflict for an unsuccessful conditional update. Roll back on errors. Preserve the failure-injection test as a regression test.

The endpoint also ignores whether its conditional credential update matched any row. This is a separate static concurrency concern: a stamp changed after the user was loaded can result in a reported 204 without a password change. An end-to-end deterministic reproduction of that race has not yet been performed.

### P1 — Creating a user fails with enabled audit triggers

Location: src/LogisticsERP.Api/Endpoints/AuthEndpoints.cs, line 35.

Test: Authorized_User_Creation_Works_With_Deployed_Audit_Triggers.

Expected HTTP 201; actual HTTP 500. API log reports SQL error 334: sec.AppUser has an enabled trigger and the insert uses OUTPUT without INTO. This is the deployed Phase 2 audit trigger, not a test-only trigger.

Repair: capture INSERTED.UserID into a table variable with OUTPUT ... INTO, then SELECT the captured ID. Keep the audit trigger enabled and preserve the existing user/credential transaction. Verify the returned ID, credential row, company, and audit entry.

### P1 — Creating a role fails with enabled audit triggers

Location: src/LogisticsERP.Api/Endpoints/AuthEndpoints.cs, line 57.

Test: Authorized_Role_Creation_Works_With_Deployed_Audit_Triggers.

Expected HTTP 201; actual HTTP 500. SQL error 334 has the same cause on sec.Role. Repair with OUTPUT INSERTED.RoleID INTO a table variable followed by SELECT. Keep the audit trigger enabled.

## Passing coverage

- Original six integration scenarios: login/me identity, invalid/unknown login, missing/malformed/tampered JWT, refresh rotation/replay, logout semantics, and baseline RBAC.
- Five incorrect-password attempts, subsequent lockout (429), audit event count, and simulated lock expiry followed by successful login/reset of failed count.
- Inactive accounts and users with no credentials rejected.
- Correctly signed expired JWT (outside clock skew), wrong issuer and wrong audience rejected.
- Security stamp changes and user deactivation reject old access tokens; inactive users cannot refresh.
- Refresh storage matches SHA-256 (32 bytes); rotation preserves family and replacement links; replay persists family revocation.
- Unknown, oversized, empty and expired refresh tokens rejected.
- Two concurrent refresh requests produce exactly one 200 and one 401; the winner's descendant is revoked afterward. This is a two-request concurrency test, not a load test.
- Logout requires authentication, cannot revoke another user's refresh token, and preserves separate sessions. Access JWT remains valid after logout under the current contract.
- All six permission policies deny an authenticated user with no grants. Read permissions allow users/roles/permissions/audit reads and do not grant writes.
- Inactive role, removed role permission, and inactive permission are reflected immediately despite existing JWT claims. The shared permission's original state was restored in finally.
- AUTH_USERS_MANAGE permits deactivating a disposable target, revokes its sessions, and prevents self-deactivation.
- AUTH_USER_ROLES_MANAGE assignment and AUTH_ROLES_MANAGE permission updates succeed and invalidate existing target sessions.
- Two fresh companies: user lists are scoped; foreign user deactivation, foreign role modification and cross-company assignment return 404; a mismatched companyId returns 403. Foreign user state remains unchanged.
- Normal password change invalidates both active login sessions, rejects the old password, and accepts the new one.

## Artifacts and rerunning

- AdvancedAuthIntegrationTests.cs adds 19 tests. It is copied into the local project tests folder.
- Run-ExpandedAuthIntegration.ps1 renews disposable credentials and starts/stops the isolated API. Run it from PowerShell 7 in this workspace; it requires the existing validation-copy build layout and dedicated database. It does not recreate or overwrite the database. Fixtures/audit records remain in the isolated database; passwords are not retained.
- test-results/expanded-auth.trx contains the latest machine-readable results. initial-expanded-auth.trx preserves the first expanded run.
- api-test.stdout.log contains the SQL 334 and injected 59090 diagnostics from the latest run; api-test.stderr.log is the companion error log.

Remaining deeper coverage: deterministic password-change stamp race, refresh failure after transaction commit but before response delivery, deadlock/timeout behavior under load, full tenant ownership assertions on roles/audit lists, and production security hardening. Tests ran using the current Windows administrator connection; least-privilege runtime SQL access was not validated. The findings above are sufficient to prioritize repairs but are not production security sign-off.
