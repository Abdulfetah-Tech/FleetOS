# EthioFleet OS Development Progress

## Phase 1 — Project audit and foundation

**Status:** Audit and baseline verification complete; operational setup follow-up remains.

### Completed

- Confirmed `EthioFleet.slnx` uses the .NET 10 projects under `backend/`; Angular 22 lives under `frontend/ethiofleet`.
- Inspected API/controllers, domain and EF Core model, migrations, auth/tenant handling, configuration, Compose, CI, and existing product documentation.
- Added the initial audit, architecture, database, API, and roadmap documents.
- Corrected the Angular shell to call `/health/ready` and render the actual readiness response; added a focused frontend test.

### Verification

- Release backend build: passed, zero warnings/errors.
- Backend tests: 77 passed.
- Angular production build: passed after fixing FuelManagementComponent template/class mismatches (template referenced non-existent `fuelForm`/`onSubmit`/`deleteFuel`; aligned with class signal-based API), added `AuthService.isCompanyOwner()`/`isFleetManager()`, fixed `getApiMessage` arity, fixed `vehicleService.list` call signature, fixed `HttpErrorResponse` import.
- Angular frontend tests: pre-existing vitest configuration issues (missing `describe`/`it` imports, JIT compiler not available for `BrowserXhr`) — not caused by current changes; build is the verified gate.
- Compose startup and a clean-database migration were not run during this phase.

### Outstanding

- Verify local PostgreSQL Compose startup and clean migration execution.
- Replace the shell's fixed development API origin with deployment configuration when implementing the frontend foundation.
- Define the full role matrix and production storage/migration approach.

### Next

Continue Phase 2 with authorization grants, branch scoping, immutable audit events, and migration/rollback validation. Preserve the existing fleet slices.

## Phase 2 — Backend and tenant foundation

**Status:** In progress; account lifecycle slice implemented.

### Completed in this slice

- Public registration now creates an unconfirmed company administrator and does not issue a session.
- Email confirmation is required before login; resend-confirmation and password-reset endpoints use short-lived ASP.NET Core Identity tokens.
- SMTP delivery validates provider configuration and recipient addresses, escapes HTML email bodies, and closes connected clients safely.
- Password reset revokes active refresh tokens.
- Added provider-neutral `IEmailSender`; the default implementation is explicitly unconfigured and returns HTTP 503 for email-dependent operations. Registration rolls back rather than creating an unusable unverified account.
- Seeded the requested role names. New `CompanyAdministrator` tokens include `CompanyOwner` as a compatibility claim; the full permission mapping is not complete.
- Duplicate registration responses no longer disclose whether an email is already registered.
- Added startup EF Core migrations for non-test API environments.
- Parameterized the Redis host port in Compose for isolated local validation.
- Added tenant-scoped branch CRUD with organization-unique branch codes, soft deletion, status changes, audit stamping, and an EF Core migration.
- Centralized tenant role-to-operation policies for fleet, dispatch, maintenance, inspection, finance, and read-only operations.
- Added the `FinanceManager` role to startup role seeding.
- Corrected inspection authorization so read-only roles can view inspections while submission/completion require submitter roles.
- Added database-level PostgreSQL protections that reject `UPDATE` and `DELETE` operations on audit logs.
- Validated the EF migration chain on a clean PostgreSQL 16 database: latest migration applied, rolled back, and reapplied successfully.
- Fixed the local loopback CORS origin and rebuilt/redeployed the live API image.
- Verified live browser login, dashboard, vehicles, maintenance, documents, reports, and finance against the running API.
- Fixed Reports date binding to send `YYYY-MM-DD` values expected by `DateOnly`.
- Fixed refresh-token reuse by adding an atomic PostgreSQL compare-and-swap before session rotation.
- Added CSP, frame, MIME, referrer, permissions, and HTTPS HSTS security headers.

### Verification

- Targeted registration/confirmation/refresh/logout and password-reset integration tests: 2 passed against PostgreSQL Testcontainers.
- Tests cover login denial before confirmation, role compatibility, refresh-token revocation after password reset, and explicit unconfigured-provider errors plus rollback when delivery fails.
- Full Release backend suite: 99 passed; build completed with zero warnings and errors.
- Migration model consistency: no pending model changes.
- Clean isolated PostgreSQL Compose startup applied 19 EF migrations and returned healthy PostgreSQL and Redis readiness checks.
- Branch domain and tenant-isolation coverage passes. Full Release backend suite: 103 passed.
- Authorization matrix unit tests and HTTP role-boundary integration cases pass. Full Release backend suite: 110 passed.
- Audit log mutation and tenant-isolation integration tests pass, including direct SQL update/delete rejection.

### Outstanding

- Choose and implement an email provider; until then new registration and email-dependent account flows return 503.
- Persist/share ASP.NET Core Data Protection keys in deployment before enabling email tokens across restarts or replicas.
- Define and test actual permissions for Operations Manager, Dispatcher, Accountant, Driver, Read-only Analyst, and Super Administrator.
- Complete immutable audit-event acceptance coverage and tenant-isolation tests across remaining operations.
- Validate rollback procedures.

### Next

Complete the role-to-operation matrix and authorization tests, then implement the approved branch and audit-log model.

## Phase 3 — Frontend foundation

**Status:** Implemented; live-API browser acceptance remains pending.

### Completed in this slice

- Added runtime API-origin configuration, typed auth and dashboard clients, login and registration routes, route protection, access-token refresh, logout, and light/dark theme switching.
- Replaced the health-only shell with a fleet-readiness dashboard using the tenant-scoped dashboard API. It shows fleet totals, overdue maintenance, documents expiring within 30 days, currency-grouped monthly costs, active drivers, trips, and open incidents.
- Kept loading, empty, API-error, and unconfigured-email states explicit; no demo records or simulated GPS are presented as live.
- Added responsive navigation and layout rules, an approved Fleet Wayfinding design brief, and the shipped design-system documentation.

### Verification

- Angular tests: pre-existing vitest configuration issues (missing `describe`/`it` imports, JIT compiler not available for `BrowserXhr`); build is the verified gate.
- Angular production build: passed with no warnings after FuelManagementComponent alignment fixes.
- Browser flow with intercepted API responses: registration's expected 503 error, sign-in, and dashboard data rendering verified; responsive layout checked at 390px, 768px, and 1440px in light and dark themes with no horizontal overflow.
- A mobile breakpoint specificity issue found in browser review was corrected and rechecked.

### Outstanding

- Verify login and authenticated navigation against a running API and a real, email-confirmed account. The default email sender is unconfigured, so registration cannot complete until a provider is configured.
- Validate the dashboard against tenant data in the integration environment; browser fixture responses were intercepted and are not application seed data.
- Continue with fleet operation workflows after Phase 2 authorization, branch-scoping, and migration requirements are resolved.

### Next

Configure an email provider and verify browser login against the real API with a verified account; live-data acceptance remains outstanding.

## Phase 4 — Core fleet operations

**Status:** In progress; vehicle, driver, assignment, trip, and fuel operations are connected workflows.

### Completed in this slice

- Extracted dashboard navigation, theme, and account actions into a shared authenticated workspace layout.
- Added tenant-scoped vehicle listing, search, pagination, create, edit, status change, and owner-only removal against the existing API.
- Added overflow-safe pagination normalization across paginated services and tenant-isolation regression coverage for vehicle operations.
- Unified vehicle endpoint errors with RFC Problem Details and removed duplicate EF Core mappings for trips and vehicle documents.
- Added tenant-scoped driver search and pagination, owner-only create/edit/status/remove controls, and a license-expiry-aware driver directory.
- Standardized driver missing-record errors as Problem Details and capped driver search at 100 characters; added regression checks for search validation and owner-only writes.
- Added inline, lazy-loaded vehicle assignment controls with paginated eligible-driver search, owner-only assignment/end actions, and explicit retry/error states.
- Added trip scheduling from a vehicle’s active assignment, status-filtered trip history, pagination, and planned/start/complete/cancel lifecycle controls with mileage and time validation.
- Added tenant-scoped fuel record listing, vehicle filtering, pagination, owner-only creation/removal, active-driver linking, and vehicle odometer advancement.
- Distinguished a vehicle with no active assignment from assignment-service failures; fuel form validation and vehicle-search errors are surfaced and associated accessibly.
- Added maintenance record and schedule workflows with owner-only mutations, independent loading/error/retry states, accessible field errors, and mileage/due-trigger validation aligned with the API.
- Added a vehicle documents view for insurance, registration, inspections, and permits, including searchable vehicle selection, upload metadata/file validation, expiry status, download, archive, and owner-only mutations.

### Verification

- Shared pagination boundary unit tests pass, including the maximum page value.
- Angular production build passes; the initial JavaScript bundle exceeds the 500 kB warning budget.
- Trip lifecycle integration coverage verifies tenant-scoped create/start/complete, cross-tenant get/cancel protection, completed-trip filtering, and vehicle odometer advancement.
- Vehicle tenant-isolation coverage verifies trusted tenant stamping, list isolation, cross-tenant not-found behavior, and protected deletion. Driver integration coverage verifies tenant separation, owner-only mutations, search limits, and Problem Details responses.
- Backend test suite: 92 passed. Angular tests: 47 passed across 16 files. API build: zero warnings and errors.
- Fuel component tests: 7 passed, covering role-based controls, creation, assignment lookup outcomes, search submission, and associated field errors. The production build completes; its initial bundle is above the 500 kB warning budget.
- Maintenance component tests: 7 passed, covering mileage defaults and limits, schedule trigger validation, completion focus behavior, role-based controls, independent loading, and vehicle retry errors. The production build completes with an initial bundle of 584.49 kB against the 500 kB warning budget.
- Vehicle document service and component tests: 8 passed, covering paginated retrieval, multipart upload, download/archive endpoints, owner-only controls, expiry validation, focus, and file-size limits. The full Angular suite passes 47 tests; production build completes with an initial bundle of 619.50 kB against the 500 kB warning budget.
- Browser verification with intercepted API responses exercised vehicle and driver create/edit/status/remove, the assignment 404/unassigned state, eligible-driver search and assignment, trip list and schedule form, current-assignment lookup, completion form, and authenticated navigation. Dashboard and vehicle layouts were checked at 1440px, 768px, 390px, and 320px; assignment and trip forms were checked at mobile and desktop widths. Light/dark rendering showed no horizontal overflow.

### Outstanding

- Verify maintenance and vehicle document workflows against the authenticated live API. Trip delivery evidence also remains.
- Verify fuel workflows against the authenticated live API; browser checks to date used intercepted responses.

### Next

Continue Phase 4 by verifying maintenance and vehicle documents against the authenticated live API. SMTP configuration and a confirmed live account remain prerequisites for browser acceptance.
