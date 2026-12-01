# Authentication fixes — 10 October 2026

Final verification: **40 passed, 0 failed, 0 skipped** (13 existing unit tests and 27 HTTP/SQL integration tests).

## Changes

- User creation captures INSERTED.UserID using OUTPUT INTO a table variable, allowing the existing AppUser audit trigger to run. User and credential creation remain transactional. Regression coverage verifies the returned identity, company/username, credential, audit event and successful login.
- Role creation captures INSERTED.RoleID using OUTPUT INTO a table variable, preserving the Role audit trigger. Regression coverage verifies the returned identity, company/code and audit event.
- Password changes hash the proposed password before opening the transaction. A conditional credential update checks the original security stamp and captures the actual changed row. No match returns HTTP 409. Credential update and all-session refresh revocation share one SQL transaction; commit occurs only after both succeed. An exception or unsuccessful match disposes the uncommitted transaction.
- The revocation-failure regression verifies rollback of password hash and security stamp, preservation of the active refresh token, and continued validity of the original access token.
- Two simultaneous password changes yield exactly one successful change. The persisted password matches that winner and all prior refresh sessions are revoked. Depending on request timing, the other request is rejected with 409, 400 or 401; this test does not deterministically force the 409 branch.
- Invalid current passwords and weak new passwords leave credentials and sessions intact.

## Verification scope

Built and tested the repaired source in validation-copy because the original project's build artifacts are read-only. After verification, the same endpoint source and regression tests were copied to the original D: project. No original build-artifact permissions were changed. One existing warning remains: unused logger parameter in AuthService (CS9113).

All integration requests used the real API bound to 127.0.0.1:5187 and the dedicated .\MAXSYSTEM / LogisticsERP_AuthIntegration database. No application records in LogisticsERP_Test were changed. The API was stopped after testing. Fault-injection triggers were removed, the temporarily disabled permission was restored, and disposable test users' refresh sessions were revoked.

Latest machine-readable evidence: test-results/expanded-auth.trx. Before-fix failures are preserved in test-results/before-fixes-auth.trx. The original endpoint snapshot is AuthEndpoints.before-fixes.cs.txt in this workspace. EXPANDED_RESULTS.md documents the earlier defects and coverage; the three confirmed defects are now repaired.

Remaining work outside these fixes: deterministic security-stamp race testing, refresh failure after commit before response delivery, load/deadlock testing, least-privilege SQL runtime verification, and additional production hardening. Logout continues to revoke a refresh token without immediately revoking its access JWT, as covered by the existing contract test.
