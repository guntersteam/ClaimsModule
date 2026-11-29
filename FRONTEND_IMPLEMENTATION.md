# Claims Management System — Frontend Implementation

> **Phase 4: Angular SPA.** This describes the code as implemented in `src/ClaimsModule.Web`.
>
> - **[S]** = Claims Module Candidate Specification (the FRS); **[T]** = Tech assessment.
> - **Decisions:** Q-nn ([docs/domain-analysis.md](docs/domain-analysis.md) §5), P3-n
>   ([docs/backend-implementation-plan.md](docs/backend-implementation-plan.md) §10), F-n
>   ([docs/frontend-implementation-plan.md](docs/frontend-implementation-plan.md) §12).
>
> **Stack:**
> - Angular 22.1: standalone components, zoneless, signals, strict TypeScript;
> - Angular Material 22 (Material 3);
> - Reactive Forms; RxJS 7.8;
> - Vitest (`ng test`), Playwright 1.65, angular-eslint.

```powershell
cd src/ClaimsModule.Web; npm ci; npm start          # http://localhost:4200, /api proxied to http://localhost:5285
```

## 1. Implemented features

| Area | What the user can do |
|---|---|
| **Sign-in** | Pick a seeded test user ([S] §11.4, Q-33). The API issues a real JWT; the header shows name and role; the role switcher signs in as another user. |
| **Claims list** | Paginated table with the §11.1 columns and colour-coded status badges; filters for status (multi), loss-date range, assigned handler (dropdown + "Assigned to me", P3-7), cause of loss and search; total count; page-size selector; empty, loading and error states; clickable rows; "Log New Claim". |
| **FNOL intake** | Three-step stepper (§11.2): policy typeahead with in-force badge or "Unknown policy"; loss date and time; searchable cause of loss; description counter; parties and risk objects as cards; optional initial reserve with live authority indicator; review table; warning confirmation; one POST with an `Idempotency-Key`; 422 errors shown per step. |
| **Claim detail** | Always-visible header (§11.3): copyable claim number, status, SLA flag, policy, loss, handler; status transitions with confirmation, reasons and the closure pre-flight checklist; assign handler; link or relink policy; validation-issues panel (acknowledge, re-validate). |
| **Tab 1 — Overview** | Loss event, severity, estimated amount, editable notes, risk objects (read-only). |
| **Tab 2 — Parties** | Parties list; inline add; remove with confirmation (the last Claimant is protected). |
| **Tab 3 — Reserves** | Summary cards (amber while pending); history with signed amounts, approval and GL badges, submitter and approver names; slide-in Add Reserve panel (Add/Adjust/Reverse, live authority indicator); Approve/Reject (Supervisor/Manager, never on one's own transaction); Retract (submitter); Retry for Failed postings; Manager-only aggregate-limit override. While a GL posting is pending, the tab re-checks every 3 s. |
| **Tab 4 — Documents** | List; upload dialog with MIME and size pre-check and a progress bar; download opens the API-issued URL in a new tab. |
| **Tab 5 — Audit log** | Paged, newest first, read-only; event badge, user, link to the related entity. |

## 2. Screen-to-FRS mapping

| Screen / component | Business workflow | FRS reference | API operations |
|---|---|---|---|
| `LoginPage` | Mock sign-in | §11.4, [T] §3.7.4, Q-33 | `GET /api/auth/mock-users`, `POST /api/auth/mock-login` |
| `ShellComponent` | Signed-in context, role switcher, navigation, sign-out | §11.4 | `POST /api/auth/mock-login` |
| `ClaimsListPage` + `ClaimsFilterBarComponent` | Find and open claims | §11.1, §10.1, P3-7, Q-20 | `GET /api/claims`, `GET /api/reference/cause-of-loss-codes`, `GET /api/users/handlers` |
| `FnolIntakePage` step 1 + `PolicySearchComponent` | Policy lookup / unknown policy; loss details | §11.2, §5.1–5.5, BR-C-01/02/05/06 | `GET /api/policies/search`, `GET /api/reference/cause-of-loss-codes` |
| `FnolIntakePage` step 2 + `PartyFormComponent`, `RiskObjectFormComponent` | Parties and risk objects | §11.2, BR-C-03, BR-P-02, Q-26/27 | — |
| `FnolIntakePage` step 3 + `AuthorityIndicatorComponent` | Initial reserve, review, submit | §11.2, §6.3, Q-17, P3-3 | `GET /api/reference/reserve-authority-thresholds`, `POST /api/claims` |
| `ClaimHeaderComponent`, `TransitionDialogComponent` | Status transitions, closure checklist | §11.3, §4.1–4.3, BR-ST-01..04, CC-01..04, Q-07/08/29 | `GET /api/claims/{id}`, `PUT …/status` |
| `ClaimHeaderComponent` + `AssignHandlerDialog`, `LinkPolicyDialog` | Assign handler; link or relink policy | P3-4, P3-7, BR-C-06 | `PUT …/handler`, `PUT …/policy`, `GET /api/users/handlers`, `GET /api/policies/search` |
| `ValidationIssuesPanelComponent` | Acknowledge warnings; re-validate | §5.4, BR-C-02, P3-4 | `POST …/validation-issues/{id}/acknowledge`, `POST …/validate` |
| `OverviewTabComponent` | Loss details, severity, notes | §11.3 tab 1 | `PUT …/notes` |
| `PartiesTabComponent` | Add and remove parties | §11.3 tab 2, BR-P-01/02 | `POST …/parties`, `DELETE …/parties/{id}` |
| `ReservesTabComponent` + `AddReservePanelComponent` | Reserve lifecycle and GL status | §11.3 tab 3, §6, §3, BR-R-01..06, P3-4/5 | `GET/POST …/reserves`, `…/{txn}/approve`, `/reject`, `/retract`, `/retry-posting`, `PUT …/reserve-limit-override` |
| `DocumentsTabComponent` + `UploadDocumentDialog` | Upload and download documents | §11.3 tab 4, §13 | `GET/POST …/documents`, the issued download URL |
| `AuditTabComponent` | Audit history | §11.3 tab 5, §14 | `GET …/audit?page&pageSize` |
| `NotFoundPage` | Unknown routes | — | — |

## 3. Application structure

```text
src/ClaimsModule.Web/
  src/app/
    app.config.ts / app.routes.ts   router (component input binding), HttpClient + interceptors, date adapter, form-field defaults, page titles
    core/
      api/        typed DTOs (models/, one file per API area, re-exported by models/index.ts), ApiError, one service per backend area, API_BASE_URL, idempotency keys
      auth/       SessionStore, authInterceptor, authGuard, PermissionsService, UserDirectory
      http/       errorInterceptor, NotificationService (snackbars)
    shared/       badges, state panel, confirm dialog, copy button, authority indicator, party form, policy search, pipes, form helpers, labels
    layout/       ShellComponent (lazy), NotFoundPage
    features/
      login/          LoginPage
      claims-list/    page, filter bar, URL filter model
      fnol-intake/    page (stepper), risk-object form, request model, leave-confirmation guard
      claim-detail/   page, route-scoped store, header, dialogs, issues panel, display-only rules, tabs/*
  src/environments/environment.ts   apiBaseUrl
  proxy.conf.json                   dev proxy /api → API
  e2e/                              Playwright suite (fresh DB per run)
```

- **Lazy loading.** The login page, the shell, and each feature are separate chunks ([S] §11.4: ClaimsList,
  ClaimDetail, FnolIntake). Production initial bundle: 588 kB raw / 135 kB transferred.
- **Dependencies only point inwards:** `features → shared → core`. Components never use `HttpClient` ([S] §11).

## 4. Main components and responsibilities

| Component / service | Responsibility |
|---|---|
| `ClaimsListPage` | Derives the filter from the URL; requests with `switchMap` (stale responses dropped); re-queries when the user changes ("Assigned to me"); table, paginator, states. |
| `ClaimsFilterBarComponent` | Form ↔ URL synchronisation; search debounce; date range emitted only when complete. |
| `FnolIntakePage` | Three step forms with cross-field validators; builds one request (`fnol-model.ts`); warning confirmation; idempotent submit; 422 errors mapped to steps; leave guard. |
| `ClaimDetailStore` (route-scoped) | Claim and reserves loaded together and reloaded after every change via `switchMap`; `perform()` blocks double submits, reports success, reloads after 409; `version` signal refreshes the documents and audit tabs. |
| `ClaimHeaderComponent` | Header facts; transition menu from `validNextStatuses` filtered by role; dialogs. |
| `TransitionDialogComponent` | Checklists (CC-01..04, Open preconditions, withdrawal), reasons, CC-04 confirmation; acknowledges BR-C-02 in place. |
| `ReservesTabComponent` / `AddReservePanelComponent` | Reserve UI, role gating via `PermissionsService`, delta-based indicator, polling while a GL posting is pending. |
| `DocumentsTabComponent` / `UploadDocumentDialogComponent` | Fresh read URLs; download in a new tab (bytes never pass through the app); upload progress. |
| `AuditTabComponent` | Paged audit list; related-entity link switches tab and highlights the row (`?tab=…&highlight=…`). |

## 5. API services and backend endpoints

| Service | Endpoints |
|---|---|
| `ClaimsApi` | `GET/POST /api/claims` (POST with `Idempotency-Key`); `GET /api/claims/{id}`; `PUT …/status`, `…/handler`, `…/policy`, `…/notes`, `…/reserve-limit-override`; `POST …/validate`, `…/validation-issues/{issueId}/acknowledge`; `GET …/audit`; `POST/DELETE …/parties` |
| `ReservesApi` | `GET/POST /api/claims/{id}/reserves` (POST with `Idempotency-Key`); `POST …/{txn}/approve`, `/reject`, `/retract`, `/retry-posting` |
| `DocumentsApi` | `GET/POST /api/claims/{id}/documents` (multipart, progress events) |
| `ReferenceDataApi` | `GET /api/reference/cause-of-loss-codes`, `/claim-statuses`, `/reserve-authority-thresholds`; `GET /api/policies/search`; `GET /api/users/handlers`. Static lists are cached per session; failures aren't cached; the cache is cleared when the user changes. |
| `AuthApi` | `GET /api/auth/mock-users`, `POST /api/auth/mock-login` |

- **Base URL.** `API_BASE_URL` comes from `environment.apiBaseUrl` (`/api`). Locally the dev proxy forwards it to
  the API; a separately hosted deployment (Azure Static Web Apps) points it at the App Service and lists its own
  origin in the API's `Cors:AllowedOrigins` (F-1).
- **Models.** `core/api/models/*.models.ts` (claim, reserve, document, audit, reference data, auth, paging) mirror the Phase 3 DTOs: string enums, ISO dates, numbers for money.
- **Backend changes made in this phase** (approved F-1/F-4, see §11): the CORS policy and the thresholds endpoint.
  No other contract changed.

## 6. Authentication and authorisation

- **Session.**
  - `SessionStore` signs in through `mock-login`.
  - It keeps `{ token, expiresAt, user }` in `sessionStorage`: it survives a reload and ends with the tab.
  - A timer signs the user out at token expiry.
  - Switching user clears the reference-data cache (the directory is organisation-scoped).
- **`authInterceptor`.**
  - Adds `Authorization: Bearer …` to API calls only (never to other hosts or the login endpoints).
  - A 401 ends the session and redirects to `/login?reason=expired&returnUrl=…`.
- **`authGuard`.** Protects every route except `/login` and keeps the return URL.
- **`PermissionsService`.** Every UI rule in one place, matching the backend rules:
  - approve/reject for Supervisor/Manager, hidden on one's own transactions (no self-approval);
  - disabled for a Supervisor on Manager-tier amounts (`requiredAuthority`);
  - retract for the submitter;
  - reopen, assign handler: Supervisor+;
  - override: Manager;
  - relink: assigned handler or Supervisor+, only before reserves exist;
  - locked claims (Closed/Withdrawn).

  **Hiding a button is not security**: the API enforces every rule, and its 403/422 responses are shown.

## 7. Form validation

| Kind | Implementation |
|---|---|
| Required / format / length | Validators matching the API validators (description ≥ 20 trimmed, email, max lengths, amount > 0, estimated amount ≥ 0); messages in `mat-error`. |
| Cross-field | Policy or "Unknown policy"; Person ⇒ first/last name, Company ⇒ company name; date + optional time not in the future; Reverse ⇒ no amount, Adjust ⇒ ≥ 0; at most one primary risk object. |
| Business rules (UX hints) | In-force badge (BR-C-02); Claimant required to advance (BR-C-03); authority indicator from the API thresholds (§6.3, Q-10 \|delta\|, BR-R-05 aggregate hint); closure checklist CC-01..04; Open checklist; withdrawal blocked by pending approvals. |
| Backend only | Claim number, aggregate limit enforcement, approval authority and self-approval, transition validity, tenancy. |

- **Server errors.** 422 `errors` are mapped onto controls (`applyServerErrors`, case-insensitive keys);
  unmatched messages appear at the top of the form or step. Values are kept after a failed request.
- **Double submits.** Buttons disable while a request is pending; the claim store ignores a second action while one
  is in flight.
- **Idempotency.** FNOL and reserve submissions reuse their `Idempotency-Key` when the same submission is retried
  (P3-3).

## 8. State management

- **No global state library.** Signals plus RxJS suffice: three screens with server-owned state ([T] §2.3 leaves the
  choice open; NgRx would add ceremony without benefit).
- **URL as state.** The list filters and paging and the detail tab live in the URL, so back/refresh/share work.
- **Feature-scoped store.** `ClaimDetailStore` is provided by the detail route, so its state dies with the page.
- **Stale responses.** Every reload goes through `switchMap`, so an older response never overwrites newer data;
  audit paging cancels the previous request.
- **Subscriptions.** `takeUntilDestroyed`, `toSignal` or single-shot HTTP observables; no manual subscription
  management.

## 9. Reusable components

| Shared component | Used by |
|---|---|
| `BadgeComponent`, `StatusBadgeComponent` | List, header, tabs, dialogs (status colours per §11.1; text always present) |
| `StatePanelComponent` | Every data view (loading / empty / error with retry) |
| `ConfirmDialogComponent` | Destructive or irreversible actions, optionally collecting a reason |
| `PartyFormComponent` | FNOL step 2 and the Parties tab |
| `PolicySearchComponent` | FNOL step 1 and the link-policy dialog |
| `AuthorityIndicatorComponent` | FNOL step 3 and the Add Reserve panel |
| `CopyButtonComponent`; `UserNamePipe`, `HumanizePipe`, `FileSizePipe` | Header, tables |

## 10. Testing

**Unit and component tests** (Vitest, `npx ng test --watch=false`): **86 passed, 0 failed** (7 files), run on
2026-11-27.

| File | Covers |
|---|---|
| `core/api/api-services.spec.ts` | Every API method: URL, method, params (repeated `status`), bodies, `Idempotency-Key` headers, multipart fields, progress, caching / no caching of failures |
| `core/core.spec.ts` | Bearer only on API calls; 401 → sign-out without an error snackbar; ApiError mapping of the §10.4 body; snackbar severities; suppression; guard redirect with `returnUrl`; session persistence and expiry (fake timers); every permission rule |
| `shared/shared.spec.ts` | Labels, file sizes, audit tones, server-error mapping, validators, status colours, authority indicator tiers (thresholds from the API, \|delta\|, aggregate limit) |
| `features/feature-logic.spec.ts` | URL filter parse/serialise/API query; FNOL request building, unknown policy, in-force badge, warning prediction, date+time, error-to-step routing; closure/Open/withdraw checklists; reserve delta (Add/Adjust/Reverse, subrogation); document pre-checks; audit links |
| `features/pages.spec.ts` | Claims list through the router: loading → table, §11.1 columns, SLA flag, URL filters → API params, empty state, role switch re-query, error + retry, row navigation; login page (users, sign-in, return URL, expired notice, error panel) |
| `features/fnol-intake/fnol-intake.page.spec.ts` | Create disabled until valid; BR-C-01; full submit with the same `Idempotency-Key` on retry; navigation and success snackbar; warning dialog for unknown policy; 422 inline and per step; description counter; authority indicator |
| `features/claim-detail/claim-detail.spec.ts` | Real `ClaimDetailStore` over mocked HTTP: approve/reject hidden for handlers, shown to supervisors, never on own transaction, disabled on Manager tier; approve → reload; Retry sends one request on double click; Add Reserve blocked without a policy; override for Managers; transition dialog CC-01 block, CC-04 reason + confirmation, BR-C-02 acknowledge; last Claimant protected and party add; upload allowlist and progress |

**End-to-end** (Playwright, `npm run e2e`; decision F-3): **6 passed, 0 failed** in about 1 minute, run on 2026-11-27
with `E2E_SQL_SERVER=(localdb)\ClaimsModuleTests`.

- **Setup.** A fresh SQL Server database per run (created and migrated by the API start command, dropped in global
  teardown), the API with the Hangfire server, and the Angular dev server on ports 5299/4299. It drives the installed
  Edge (`E2E_BROWSER_CHANNEL`).
- **Scenarios.**
  - sign-in + role switch + sign-out;
  - FNOL → Draft → Open (auto-assign) → found by search in the list;
  - BR-C-02 on the expired `POL-2023-000099` → acknowledge → Open;
  - reserve > $10k: the handler can't approve; a supervisor's own reserve has no Approve; the supervisor approves
    the handler's reserve → **GL Posted**, awaited by Playwright's polling assertions while the UI re-checks (no
    fixed sleeps);
  - document upload → list → download through the issued URL (content compared);
  - audit entries;
  - unauthenticated redirect.
- **Smoke mode.** `E2E_BASE_URL=https://… npm run e2e` runs the same suite against a deployed app; no servers or
  database are started.

**Other checks:**
- `ng lint`: clean.
- `ng build --configuration production`: no warnings.
- `npm audit --omit=dev`: 0 vulnerabilities. Dev tooling has 7 moderate advisories (one `minimatch` ReDoS through
  typescript-eslint, used only when linting; the only offered fix is a breaking `--force`).
- Manual browser check against the real API: login, FNOL, detail, role switch, approve, GL Posted, Open
  transition, audit; console free of errors.
- Responsive check at 1400, 768 and 375 px: no page-level horizontal overflow on the list, FNOL and detail pages;
  tables scroll inside their cards.

**CI:** a `frontend` job (npm ci → lint → test → production build) was added to `.github/workflows/ci.yml`; E2E
stays local (F-3). CI has not been run (nothing pushed).

## 11. Architectural decisions

- **Standalone and zoneless.** Standalone components with lazy route chunks replace "feature modules" (same intent
  as §11.4).
- **OnPush and signals** in every component; `@for` with `track`.
- **Two approved backend changes:**
  - **Thresholds endpoint (F-4).** `GET /api/reference/reserve-authority-thresholds` returns the domain's
    `ReserveAuthority` values, so the indicator never duplicates them.
  - **CORS (F-1).** A configuration-driven policy `Cors:AllowedOrigins`, empty by default. It allows `Authorization`,
    `Content-Type`, `Idempotency-Key` and `X-Correlation-ID`, and exposes `X-Correlation-ID`.
  - Both are covered by 3 API integration tests; the API suite is 57/57.
- **Display-only hints in the frontend** (F-4): the closure checklist, Open preconditions and warning prediction are
  derived from loaded data; the API's 422 stays authoritative.
- **User names from the directory.** Reserve, document and audit DTOs carry ids, so names are resolved from
  `GET /api/users/handlers` (all users of the organisation): "System" for job entries, "Unknown user" otherwise.
- **Separate date and time controls in FNOL.** Two pickers can't share one `FormControl`, because sibling value
  accessors don't receive each other's writes. They are combined at submit; the time is optional (00:00).
- **GL status refresh.** The API has no push channel, so the Reserves tab re-checks every 3 s (at most 40 times)
  while an approved posting is Pending.
- **Budget.** The initial-bundle warning budget is 650 kB (raw), because Material's snackbar/overlay is needed
  globally by the error interceptor (§11.4); 135 kB transferred.

## 12. Known limitations and open questions

- **Responsive range.** Designed for ≥ 1280 px ([S] §11.4) and usable on tablet. On phones the tables scroll
  horizontally inside their cards and form rows stack. Checked at 1400, 768 and 375 px; there are no automated
  visual or responsive tests.
- **Risk objects** can't be added after intake (the API has no endpoint; P3-4 deferred them).
- **Severity** is never set by the API (Q-25), so the badge shows "Not assessed".
- **Reopened badge.** The API reopens straight to Open (Q-06), so the amber "Reopened" colour is styled but never
  shown.
- **Sorting.** The claims list has no sortable columns, because `GET /api/claims` has no sort parameter (fixed
  newest-first).
- **Fonts** (Roboto, Material Icons) load from Google Fonts; an offline deployment would need to self-host them.
- **Not built:** the Azure Static Web Apps configuration (`environment` for the App Service URL, SWA routing) is
  deployment work. The E2E smoke mode is ready for it, but nothing has been deployed or run against Azure.
