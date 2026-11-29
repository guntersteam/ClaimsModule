# Phase 4 — Frontend Implementation Plan (Step 1: analysis)

> **Status: approved 2026-11-27. The decisions are in §12 and take precedence over the earlier sections where they
> differ.**
>
> **Sources:**
> - **[S]** Claims Module Candidate Specification (the FRS): §3 roles, §4 lifecycle, §5 FNOL, §6 reserves, §11
>   frontend behaviour, §13 documents, §14 audit.
> - **[T]** Tech assessment: §2.3 stack ("Angular 18+", "Angular Material (or equivalent)", "Reactive Forms",
>   "State Management: candidate's choice"), §3.7.4 general frontend requirements.
>
> **Earlier decisions** are cited as Q-nn ([docs/domain-analysis.md](domain-analysis.md) §5) and P3-n
> ([docs/backend-implementation-plan.md](backend-implementation-plan.md) §10). New questions are **F-n** (§11).

## 1. Current state

| Item | Finding |
|---|---|
| Angular application | **None in the repository.** Phase 4 starts from scratch. |
| Tooling on this machine | Node 24.19.0, npm 11.17.0, Angular CLI 22.1.5 (global). |
| Backend contract | Phase 3 API ([BACKEND_IMPLEMENTATION.md](../BACKEND_IMPLEMENTATION.md) §4). Enums are serialised as strings. Paging returns `{ items, page, pageSize, totalCount }`. Errors follow [S] §10.4 (`type`, `title`, `status`, `errors`, `ruleCodes`, `validNextStatuses`, `traceId`). |
| Auth contract | `GET /api/auth/mock-users`, `POST /api/auth/mock-login` → `{ accessToken, expiresAt, user: { username, userId, displayName, role, organisationId } }`. The JWT is valid for 60 minutes; there is no refresh endpoint. |
| Mock users | `hannah.handler`, `henry.handler` (Handler), `sam.supervisor` (Supervisor), `mia.manager` (Manager), all in one organisation. |
| Cross-origin | The API has **no CORS policy**. Local download URLs are relative (`/api/files/local?...`). See F-1. |

## 2. Proposed project and architecture

- **Location and stack:**
  - `src/ClaimsModule.Web/` (Angular workspace, npm), next to the .NET projects; it is not part of the .sln.
  - Angular 22 (the installed CLI; meets "18+"), standalone components, zoneless change detection (the CLI default),
    strict TypeScript, `OnPush` everywhere, `@if`/`@for (… ; track …)` control flow.
  - UI: Angular Material 22 (Material 3 theme) with a custom primary palette ([S] §11.4).
- **Lazy loading.** [S] §11.4 asks for "lazy-loaded feature modules (ClaimsList, ClaimDetail, FnolIntake)". With
  standalone Angular the equivalent is one lazily loaded route chunk per feature (`loadChildren` of a feature
  `routes.ts`). Each becomes its own bundle; there are no `NgModule`s.
- **State.** Signals plus small feature-scoped stores (injectable services provided at route level); RxJS
  `switchMap`/`exhaustMap` for request flows, so stale responses are dropped and double submits are ignored. No NgRx:
  three screens with mostly server-owned state don't justify it ([T] §2.3 leaves the choice to us).
- **Data access.** One typed API service per backend area under `core/api/`. Components never call `HttpClient`
  ([S] §11 intro). The base URL comes from the environment configuration (`/api` behind the dev proxy).

```text
src/ClaimsModule.Web/src/app/
  core/
    api/            claims-api, reserves-api, documents-api, reference-data-api, auth-api, api models (DTOs, enums, problem details)
    auth/           session store, auth interceptor, auth guard, permissions service (role rules in one place)
    http/           error interceptor → notification service (snackbar), idempotency-key helper
  shared/
    components/     status-badge, approval-badge, posting-badge, page-state (loading / empty / error), confirm-dialog,
                    reason-dialog, authority-indicator, copy-button, money-input
    pipes/          user-name (id → display name), file-size, money
  layout/           app shell, header (user + role, role switcher, navigation)
  features/
    login/          mock user picker
    claims-list/    page, filter bar, claims table
    fnol-intake/    stepper page; steps: policy & loss, parties & risk objects, reserve & review; policy typeahead
    claim-detail/   page, header (transition, assign handler, link policy), validation-issues panel,
                    tabs: overview, parties, reserves (cards, history, add-reserve drawer), documents (upload), audit
  app.routes.ts, app.config.ts
```

## 3. Screen-to-FRS mapping

| Screen / component | Business workflow | FRS reference | API operations |
|---|---|---|---|
| Login (mock user picker) | Sign in as a seeded user | §11.4, [T] §3.7.4, Q-33 | `GET /api/auth/mock-users`, `POST /api/auth/mock-login` |
| App shell header | Show the signed-in user and role; role switcher; navigation; sign out | §11.4 | `POST /api/auth/mock-login` (switch) |
| Claims List (dashboard) | Find, filter and open claims; start FNOL | §11.1, §10.1, P3-7, Q-20 | `GET /api/claims`, `GET /api/reference/claim-statuses`, `GET /api/reference/cause-of-loss-codes`, `GET /api/users/handlers` |
| FNOL Intake — Step 1 | Policy lookup or unknown policy; loss details | §11.2 step 1, §5.1–5.5, BR-C-01/02/05/06 | `GET /api/policies/search?q=`, `GET /api/reference/cause-of-loss-codes` |
| FNOL Intake — Step 2 | Parties and risk objects | §11.2 step 2, BR-C-03, BR-P-02 | — (client-side) |
| FNOL Intake — Step 3 | Optional initial reserve, review, submit | §11.2 step 3, §6.3, Q-17, P3-3 | `POST /api/claims` (with `Idempotency-Key`) |
| Claim Detail — header | Claim number, status, policy, loss, handler; status transitions incl. the closure pre-flight; assign handler; link policy | §11.3 header, §4.1–4.3, BR-ST-01..04, CC-01..04, P3-4 | `GET /api/claims/{id}`, `PUT …/status`, `PUT …/handler`, `PUT …/policy`, `GET /api/users/handlers`, `GET /api/policies/search` |
| Claim Detail — validation issues panel | See issues, acknowledge BR-C-02, re-validate | §5.4, BR-C-02, P3-4 | `POST …/validation-issues/{issueId}/acknowledge`, `POST …/validate` |
| Tab 1 — Overview | Loss details, severity, estimated amount, notes (editable), risk objects | §11.3 tab 1 | `PUT …/notes` |
| Tab 2 — Parties | List; add inline; remove (not the last Claimant) | §11.3 tab 2, BR-P-01/02 | `POST …/parties`, `DELETE …/parties/{partyId}` |
| Tab 3 — Reserves | Summary cards, history, add reserve (drawer), approve/reject, retract, GL retry, limit override | §11.3 tab 3, §6, §3, BR-R-01..06, P3-4/5 | `GET …/reserves`, `POST …/reserves`, `POST …/{txnId}/approve`, `…/reject`, `…/retract`, `…/retry-posting`, `PUT …/reserve-limit-override` |
| Tab 4 — Documents | List, upload with progress, download in a new tab | §11.3 tab 4, §13, BR-D-01..03 | `GET …/documents`, `POST …/documents` (multipart) |
| Tab 5 — Audit Log | Paged, reverse-chronological, read-only | §11.3 tab 5, §14 | `GET …/audit?page&pageSize` |
| Not found / error page | Unknown route, claim not found or another tenant's | §10.4 | — |

## 4. Screens in detail

### 4.1 Login

- **Access:** anonymous; this is the only public route.
- **Behaviour:**
  - Shows the mock users as cards (name, role).
  - Clicking one calls `mock-login`, stores the session and returns to `returnUrl`.
  - States: loading users; error (API down / mock login disabled → explanation).

### 4.2 App shell

- **Header:**
  - app name, link to Claims, "Log New Claim" action;
  - the signed-in user's name and a role chip;
  - a menu with the **role switcher** (other mock users) and sign out.
- **Global feedback:** a progress bar during navigation; snackbars from the notification service.

### 4.3 Claims List ([S] §11.1)

- **Access:** all roles.
- **Columns:**
  - Claim Number, Policy Number, Client Name, Loss Date, Cause of Loss, Status (colour-coded badge per §11.1),
    Total Reserve Amount;
  - plus a small SLA-breach icon from the computed `isSlaBreached` (Q-20).
- **Filter bar:**
  - Status (multi-select);
  - loss date from/to;
  - assigned handler (dropdown of `GET /api/users/handlers` plus an "Assigned to me" toggle — P3-7, never a raw
    GUID);
  - cause of loss (dropdown);
  - search (claim number or client name, which the API supports).
- **Paging:** total count and a page-size selector (10 / 20 / 50 / 100; the API maximum is 100).
- **URL state:** filters and paging live in the URL query string, so Back and refresh keep them.
- **Rows:** clickable, keyboard-reachable, open the claim detail. "Log New Claim" is the primary action.
- **States:** loading (skeleton rows), empty ("No claims match these filters" + reset), error (retry).
- **Sorting:** the API has no sort parameter, so the list is fixed newest-first and has no sortable headers (G-5).

### 4.4 FNOL Intake ([S] §11.2)

- **Access:** all roles.
- **Form:** a Material stepper of reactive forms; each step validates on its own before Next.
- **Step 1 — Policy & loss:**
  - policy typeahead (debounced `GET /api/policies/search`); selecting a policy fills number, client and effective
    dates;
  - **in-force badge:** green if the loss date is within the effective period and the policy is active, amber
    otherwise;
  - an "Unknown Policy" toggle clears the policy and hides the initial reserve (Q-17);
  - loss date-time picker (not in the future); searchable cause-of-loss dropdown;
  - description with a live counter (min 20); location; optional estimated amount (≥ 0).
- **Step 2 — Parties & risk objects:**
  - inline "add" rows with Person/Company name rules and email format;
  - added items shown as cards with remove buttons;
  - inline warning while no Claimant exists (it blocks Next);
  - advisory, non-blocking, while no risk object exists; one risk object can be marked primary.
- **Step 3 — Initial reserve & review:**
  - optional component + amount, with the live **authority indicator** (✓ auto-approved ≤ $10,000 / ⚠ Supervisor /
    ⚠ Manager);
  - a read-only review summary.
  - **Create Claim** is disabled until steps 1–2 are valid. A confirmation dialog appears when warnings are
    expected: unknown policy (BR-C-06) or loss date outside the policy period (BR-C-02).
  - Submit sends one `Idempotency-Key` per submission and reuses it on retry (P3-3); the button is disabled while
    pending.
  - **On success:** go to Claim Detail with a snackbar showing the claim number.
  - **On 422:** map `errors` keys to their steps, show messages inline and at the top of the step, and jump to the
    first step with an error. Entered values are kept.

### 4.5 Claim Detail ([S] §11.3)

- **Header:**
  - claim number with a copy button; status badge; SLA icon; policy number and client; loss date and cause;
    assigned handler.
  - **Transition menu:** built from `validNextStatuses`; Reopen is shown only to Supervisor/Manager (BR-ST-04). Each
    choice opens a confirmation dialog, which asks for a reason for Close, Withdraw and Reopen (Q-07).
  - **Close dialog = pre-flight checklist** CC-01..04, derived from the loaded claim and reserves:
    - CC-01: no pending approvals;
    - CC-02: no Critical issues;
    - CC-03: an active Claimant;
    - CC-04: open balances need a "confirm closure with open reserves" checkbox plus the justification.
  - **Open dialog:** lists unacknowledged BR-C-02 warnings with Acknowledge buttons.
  - **Assign handler:** Supervisor/Manager only.
  - **Link policy:**
    - shown when no policy is linked;
    - "Change policy" for the assigned handler or Supervisor/Manager while no reserve transactions exist (P3-4).
- **Validation issues panel:** only when issues exist. It shows severity, rule, message, acknowledged by/at, an
  Acknowledge button for warnings, and Re-validate.
- **Tab 1 Overview:**
  - loss event details; estimated loss;
  - severity badge ("Not assessed" while null, G-7);
  - risk objects, read-only (G-6);
  - notes with an edit/save toggle (disabled on Closed/Withdrawn).
- **Tab 2 Parties:**
  - role badge, name, contact, active/inactive;
  - inline Add Party form;
  - Remove with confirmation, disabled with a tooltip for the last active Claimant.
- **Tab 3 Reserves:**
  - **Summary cards:** one per component, showing current balance and pending amount; amber while pending.
  - **History table:** Date | Type | Component | Amount (green +, red −) | Approval badge | GL posting badge
    (Pending / Posted / Failed + Retry) | Submitted By | Approved By. Names are resolved from user ids (G-1).
  - **Approve / Reject** rows (only `PendingApproval`):
    - only rendered for Supervisor/Manager (§3);
    - disabled with an explanation when the user is the submitter (no self-approval) or when `requiredAuthority`
      is Manager and the user is a Supervisor;
    - Reject asks for a reason.
  - **Retract:** only for the submitter's own pending rows.
  - **Add Reserve:** a side drawer with component, transaction type (Add / Adjust / Reverse — no amount for
    Reverse), amount, reason, and the live authority indicator based on the resulting delta. A BR-R-05 warning from
    the response is shown.
  - **Override:** a "Grant aggregate-limit override" action for Managers.
- **Tab 4 Documents:**
  - **List:** name, type, upload date, uploader, size.
  - **Download:** opens the API-issued URL in a new tab. The list is re-fetched when the tab opens and before a
    download if the URL is older than about 50 minutes (G-4).
  - **Upload dialog:** file picker + document type + notes; client pre-checks the MIME allowlist and 50 MB;
    multipart upload with a progress bar.
- **Tab 5 Audit Log:**
  - Paged, newest first.
  - Each entry: timestamp, event-type badge, description, user, and a related-entity link (switches to the
    reserves, documents or parties tab and highlights the row).
- **Errors:** 404 → the not-found page. 409 → snackbar "changed by someone else", then reload the claim.

## 5. Roles and permissions in the UI

All rules live in one `PermissionsService`; the backend still enforces every one of them.

| UI element | Visible / enabled for | Source |
|---|---|---|
| Approve / Reject reserve | Supervisor, Manager (disabled for own transactions, or Supervisor on a Manager-tier transaction) | §3, BR-R-02/03, `requiredAuthority` |
| Retract reserve | Submitter of that pending transaction | §11.3 tab 3 |
| Reopen transition | Supervisor, Manager | BR-ST-04, Q-05 |
| Assign handler | Supervisor, Manager | P3-4 |
| Relink policy (already linked) | Assigned handler, Supervisor, Manager; hidden once reserves exist | P3-4 |
| Aggregate-limit override | Manager | §3, BR-R-05 |
| Everything else | All roles | §3 |

## 6. Forms and validation

| Kind | Where | Examples |
|---|---|---|
| Required input | All forms | Loss date, description, cause code; party role and type; reserve component, amount, reason; reject reason; close/withdraw/reopen reason |
| Format / length | All forms | Email format; description ≥ 20 (live counter); amount > 0; estimated amount ≥ 0; max lengths matching the API validators |
| Cross-field | FNOL, party form, reserve drawer | Person ⇒ first + last name, Company ⇒ company name; "Unknown Policy" ⇒ no policy and no initial reserve; Reverse ⇒ no amount; at most one primary risk object |
| Business rule (UX hint, backend decides) | FNOL step 1, step 2; reserve drawer; close dialog | Loss date not in the future (BR-C-01); in-force badge (BR-C-02); at least one Claimant (BR-C-03); authority tier indicator (§6.3); closure checklist (CC-01..04) |
| Backend only | — | Claim-number generation, aggregate limit (BR-R-05), self-approval and authority on approve, transition validity, tenancy |

- **Server errors:** 422 `errors` keys are mapped onto controls (`setErrors({ server: message })`) and shown in
  `mat-error`; unmatched keys go to a form-level error box.
- **Form state:** values are kept after a failed request; submit buttons are disabled while invalid or pending.

## 7. Cross-cutting behaviour

- **Auth:**
  - The session (`token`, `expiresAt`, user) is kept in `sessionStorage`.
  - The interceptor adds `Bearer` to API requests only.
  - The guard protects every route except `/login`.
  - On a 401, or when the token expires (timer), the session is cleared and the user is redirected to login with a
    message.
- **Errors ([S] §11.4):**
  - One error interceptor turns every failed call into a typed `ApiError` and shows a Material snackbar:
    error = 5xx, network, 403; warning = 409, 422; info = success messages.
  - Forms also show 422 details inline.
- **Loading:** a spinner or skeleton for every async view; action buttons show a spinner and are disabled while
  pending.
- **Accessibility:** semantic landmarks; labelled controls; keyboard-operable table rows and menus; `aria-live` for
  form-level errors; status badges never rely on colour alone (they carry text).
- **Responsive:** designed for ≥ 1280 px ([S] §11.4) and usable on tablet. On narrow screens tables scroll
  horizontally and form rows stack. See F-2.

## 8. Testing strategy

| Level | Tool | Scope |
|---|---|---|
| Services | Vitest (the Angular CLI default) + `HttpTestingController` | Every API method: URL, method, query params, body, `Idempotency-Key`, response mapping, error mapping |
| Core | Vitest | Auth interceptor (token added, 401 → logout), error interceptor (snackbar severity), guard, permissions service, session expiry |
| Components | Vitest + TestBed + Material test harnesses | Rendering, loading/empty/error states, form validation, permission-dependent buttons, server-error mapping, disabled-while-pending |
| Workflows (component level, mocked API) | Vitest | FNOL three-step flow to submit; status transition with the close checklist; reserve add → approve/reject/retract; document upload |
| End to end against the real API | Playwright (F-3) | Login + role switch; FNOL → detail; open claim; reserve > $10k as handler → approve as supervisor → GL Posted; upload + download; audit entries |
| Lint / types | angular-eslint, `ng build` (strict) | Whole app |

- **CI:** a `frontend` job in `.github/workflows/ci.yml` (npm ci → lint → test → build).
- **E2E in CI:** needs the API and a database, so the E2E suite runs locally (see F-3).

## 9. Backend gaps (handled without a backend change, pending approval)

| Id | Gap | Plan |
|---|---|---|
| G-1 | Reserve, document and audit DTOs carry user **ids**, not names | Resolve them through `GET /api/users/handlers`, which returns every user in the organisation (all roles); fallback "Unknown user", and "System" for job entries. |
| G-2 | Authority thresholds ($10k / $100k / $10M) are not exposed by the API | Display-only constants mirroring [S] §6.3, used only by the indicator. The server's `approvalStatus` / `requiredAuthority` stays authoritative. See F-4. |
| G-3 | No "dry run" for closure conditions or FNOL warnings | The checklist and the warning dialog are derived from already loaded data, as hints. The server's 422 `ruleCodes` are always shown if they differ. See F-4. |
| G-4 | No per-document "get URL" endpoint; URLs come with the list (1 h TTL) | Re-fetch the list on tab open and before a download when the URL is stale. |
| G-5 | `GET /api/claims` has no sort parameter | Fixed newest-first order; no sortable headers. |
| G-6 | Risk objects can't be added after intake (deferred in P3-4) | Read-only list on the Overview tab. |
| G-7 | `severity` is never set (Q-25) | The badge shows "Not assessed" while null. |
| G-8 | No CORS policy | Dev proxy (F-1). |

## 10. Implementation order

1. Workspace, Material theme, lint, test runner, proxy, environment configuration.
2. Core: API models and services, session, interceptors, guard, permissions, notifications.
3. Layout shell, login, role switcher.
4. Shared components and pipes.
5. Claims List.
6. FNOL Intake.
7. Claim Detail: header, transitions and issues panel, then the five tabs.
8. Tests at each step; then the E2E suite (if approved), the CI job, `FRONTEND_IMPLEMENTATION.md`, and verification
   (build, lint, tests, browser console, responsive check).

## 11. Questions requiring a decision (F-n)

**F-1 — Dev and hosting integration (G-8).**
- **Options:**
  - (a) The Angular dev server proxies `/api` to the API. There is no backend change, and production hosting is
    decided in the deployment work.
  - (b) Additionally serve the built SPA from the API (`wwwroot` + fallback route). One origin in Azure, but a small
    change to API hosting.
  - (c) Separate static hosting plus a CORS policy in the API (backend change).
- **Recommendation: (a)** for this phase.

**F-2 — Visual design.**
- **Proposal:**
  - Material 3;
  - a custom **navy-blue primary** palette with a neutral surface;
  - a top app bar (no side nav — there are only three screens);
  - compact table density;
  - the status colours exactly as §11.1;
  - responsive down to tablet, basic mobile usability.

**F-3 — End-to-end tests.**
- **Options:**
  - (a) Add Playwright (dev dependency) with a small suite against the real API and a LocalDB database, run
    locally.
  - (b) Unit/component tests only.
- **Recommendation: (a).** It is the only way to verify the real integration and the role gating end to end.

**F-4 — Client-side business hints (G-2, G-3).**
- The FRS explicitly asks for the live authority indicator (§11.2, §11.3) and the closure pre-flight checklist
  (§11.3), but the API exposes neither the thresholds nor a dry run.
- **Options:**
  - (a) Display-only derivation in the frontend (threshold constants, checklist from loaded data); the backend stays
    authoritative.
  - (b) Add read-only backend endpoints for both (backend change in a separate approval).
- **Recommendation: (a).**

**F-5 — UI for the Phase 3 endpoints that §11 doesn't draw.** These are assign handler, link/relink policy,
acknowledge + re-validate, and the aggregate-limit override. They were added (P3-4) precisely so Draft→Open and
reserves can't dead-end.
- **Recommendation:** include them, placed as described in §4.5.

**Minor defaults (I'll proceed unless you object):**
- `src/ClaimsModule.Web`; Angular 22; angular-eslint.
- Session in `sessionStorage`.
- USD formatting; dates in the browser's local time.
- `Idempotency-Key` on FNOL **and** reserve submission.
- The reserve drawer offers Add/Adjust/Reverse (Q-09).
- The audit related-entity link switches tab and highlights the row.

## 12. Approved decisions (2026-11-27)

**F-1 — Integration and hosting.**
- Local development: the Angular dev server proxies `/api` to the API.
- **Approved backend change:** a configuration-driven CORS policy, `Cors:AllowedOrigins`.
  - Empty by default, so nothing changes locally.
  - Allows the `Authorization`, `Content-Type`, `Idempotency-Key` and `X-Correlation-ID` request headers.
  - Exposes `X-Correlation-ID`.
- Deployment target: Azure Static Web Apps (frontend) + App Service (API). The SWA URL becomes the allowed origin.

**F-2 — Design.** Material 3, custom navy primary palette, top app bar, compact tables, §11.1 status colours,
≥ 1280 px design that stays usable on tablet and basic mobile.

**F-3 — End-to-end tests: Playwright**, run locally against the real API.
- **Scenarios:**
  - login + role switch;
  - FNOL → detail; open the claim;
  - reserve > $10k as handler → approve as supervisor → GL Posted;
  - document upload/download; audit entries;
  - the **BR-C-02 scenario:** FNOL on expired `POL-2023-000099` → Acknowledge the warning → Draft→Open;
  - a **self-approval check:** the submitter can't see or use Approve.
- **Rules:**
  - A **fresh database per run.**
  - GL "Posted" is awaited by **polling** the UI/API, never with fixed sleeps.
  - The **base URL is configurable**, so the same suite can run as a smoke test against the deployed Azure app.
- CI keeps running lint, unit/component tests and the build only.

**F-4 — Client-side hints.**
- The closure checklist is derived in the frontend from the loaded claim/reserve data (display-only; the
  backend's 422 stays authoritative).
- **Thresholds — approved backend change:** `GET /api/reference/reserve-authority-thresholds` returns the values the
  domain uses (single source of truth, same rationale as Q-10). The frontend caches the response; the indicator is
  display-only.

**F-5 — Extra UI: include all.** Assign handler, link/relink policy, acknowledge + re-validate, aggregate-limit
override, placed and role-gated as in §4.5.

**Minor defaults** (§11) accepted.
