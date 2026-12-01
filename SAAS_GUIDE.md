# SaaS tenants and company printing

## Implemented scope

The application uses a shared SQL Server database. A company is the tenant boundary. Existing branch and linked-party restrictions remain mandatory inside that tenant. Shared governorates, areas and permission definitions remain reference data; shipment, financial, role, user and branding records belong to their company. Billing, subscriptions and custom domains are outside this release.

Platform administrators are separate identities in `sec.PlatformAdmin`. They are not company users or company roles. Their JWT uses a distinct signing key derived with domain separation and a distinct audience. A company token cannot use platform endpoints; a platform token cannot use shipment, financial or company-user endpoints. The platform login has account lockout and IP throttling. Tokens last 15 minutes and remain in browser memory. Platform logout revokes that platform administrator's sessions through its stamp.

## Screens

- `/platform`: platform login, search/paginate companies, create a company with its first administrator, suspend or resume a company.
- `/settings/company-branding`: own-company print identity, logo, address, phone, email, website and registration/tax details.
- `/shipment-print`: single or bulk QR labels and detailed waybills, using the company's saved identity.

Company administrators continue using the existing users, roles, permissions, branch and party-binding screens. They can manage only their own company. Multiple roles are additive but cannot cross company or branch boundaries. The last internal company administrator remains protected. No existing company user is promoted to platform administrator by the upgrade.

## Print and branding permissions

| Permission | Effect |
| --- | --- |
| `OPS_SHIPMENTS_READ` | Existing mandatory shipment visibility permission |
| `OPS_PRINT_QR` | Prepare and print permitted shipments as QR labels |
| `OPS_PRINT_WAYBILL` | Prepare and print permitted shipments as detailed waybills |
| `COMPANY_BRANDING_READ` | Read own-company print identity settings |
| `COMPANY_BRANDING_MANAGE` | Save own-company print identity; also requires all-branch company scope |

The upgrade grants these four new permissions only to active established `SYSTEM_ADMIN` roles. Ordinary employees and linked merchant/courier/agent roles need an explicit grant. Do not grant broad admin roles merely to enable printing. UI checks improve navigation; API format checks enforce the print grant independently. A browser cannot prevent someone printing information already legitimately displayed outside this workflow.

## Tenant lifecycle

Creation atomically creates the company, initial internal administrator, company administrator role and initial branding. Company codes are unique; usernames may be reused in different companies. New companies start without copied operational records. The platform list displays the company number used by the existing login page. Configure branches, warehouses, parties, coverage and pricing before creating live shipments.

Suspension sets the company inactive and invalidates its user security stamps and refresh families. Login and authenticated requests are rejected. Resume does not resurrect old sessions: users must log in again. Status updates use the company's database rowversion so an outdated platform screen cannot overwrite a later status change. Session issuance rechecks the read account stamp under a company lock, preventing a concurrent revocation from issuing a fresh session based on old credentials.

## Logo and print behavior

Upload PNG only, up to 512 KB and 2048 by 2048 pixels. The server checks signature, chunk boundaries, CRC values and completion. External image URLs and SVG are rejected. The logo is stored in the company's branding row, not a publicly shared file path. Saved contact details and logo appear on QR labels and waybills; QR payloads continue to contain only the company/tracking reference, not personal or company contact data. Bulk limits remain 100 distinct shipments per preparation.

Branding updates require `If-Match` with the version returned by the GET. Missing versions return 428; stale versions return 412. Removing the logo stores null. A company without saved branding falls back to its existing company name until its settings are saved. Preparing a new print fetches the current branding; already printed documents are not retroactively changed.

## API

| Method | Route | Access |
| --- | --- | --- |
| POST | `/api/v1/platform/login` | Platform credentials |
| POST | `/api/v1/platform/logout` | Platform JWT |
| GET | `/api/v1/platform/tenants?page=1&pageSize=50&search=` | Platform JWT; max 100 per page |
| POST | `/api/v1/platform/tenants` | Platform JWT; company and initial administrator |
| PUT | `/api/v1/platform/tenants/{id}/status` | Platform JWT; isActive and version |
| GET | `/api/v1/company/branding` | Company JWT and branding read grant |
| PUT | `/api/v1/company/branding` | Company JWT, branding manage, all branches, If-Match |
| POST | `/api/v1/shipment-tools/documents?mode=qr` | Shipment read and QR print grant |
| POST | `/api/v1/shipment-tools/documents?mode=waybill` | Shipment read and waybill print grant |

The corresponding `/api/v1/my/tools/documents` routes retain linked-party ownership checks. `mode` defaults to `qr` for existing callers. Unknown modes return 400. A mixed list with inaccessible shipments is rejected without returning a partial print containing foreign data.

Responses retain the existing `viewModel`, `statusCode`, `statusMessage` envelope. Platform company creation returns 201. The paginated company view contains items, totalCount, page and pageSize. Passwords/hashes are never included in tenant responses, audit details or documentation.

## Upgrade and platform access

Apply `database/Upgrade-SaaS.sql` explicitly to the intended database after backup. It adds three tables, a company rowversion and four permission definitions without deleting existing records. It contains no hardcoded USE statement. New EF model types bring the model count from 98 to 101. API and Application still contain no SQL; EF implementation remains in Data.

One-time first-platform-admin provisioning uses `--bootstrap-platform-admin` with `PlatformBootstrap:Username` and `PlatformBootstrap:Password` supplied through protected configuration. It refuses to reset existing platform accounts or bootstrap a second administrator once one exists. No production bootstrap HTTP route is exposed.

For the prepared local deployment, the platform username is `platform.admin`. Its generated password is saved as Windows-protected credentials in `tests/local-access/platform.admin.credential.xml`, accessible only to the provisioning Windows account. Use `scripts/Show-PlatformAccess.ps1 -CopyPassword` locally. Do not copy the credential XML into source control, support bundles or documents.

Restart the backend after rebuilding and refresh the Angular dev server. Re-login as company administrator so the UI receives new print/branding grants. Production needs HTTPS, secret management, durable protection keys, backups and reviewed hosting; this release does not provision a hosted SaaS service or billing.

## Verification

Validation uses `LogisticsERP_UpgradeValidation`, not the working `LogisticsERP_Test` database. Evidence covers company-token/platform-token separation, company suspension and resume, refresh and JWT revocation, stale updates, cross-company role assignment, branding isolation, independent QR/waybill permissions, PNG validation and an actual Edge workflow creating a company, uploading a logo and exporting an A4 branded waybill. Physical printer verification is a deployment check.
