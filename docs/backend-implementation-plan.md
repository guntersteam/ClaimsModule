# Phase 3 — Backend Implementation Plan (Step 1: analysis)

> **Status: approved 2026-11-26. The decisions are in §10 and take precedence over the earlier sections where they
> differ.** **[S]** = Claims Module Candidate Specification (the FRS);
> **Q-nn / R-nn** = decisions already approved in [domain-analysis.md](domain-analysis.md) §5 and
> [ARCHITECTURE.md](../ARCHITECTURE.md) §10; **DB-Qn** = the Phase 2 decisions in
> [database-schema-review.md](database-schema-review.md). New questions for this phase are **P3-n** (§8).

## 1. Current state

| Area | State | Phase 3 work |
|---|---|---|
| Domain | **Skeletons only**: state, events and repository interfaces, but **no behaviour** (stripped in Phase 1). | Implement aggregate behaviour, value-object validation, the state machine, authority rules and the domain services `ClaimValidator` / `ReservingService`, all as already designed in ARCHITECTURE.md §3–§4. Restore the domain unit tests. |
| Application | Ports, pipeline behaviours (logging → validation → transaction), domain-event bridge, error types. **No use cases.** | All commands, queries, validators and DTOs; the audit-trail and GL-trigger event handlers; read-side query ports. |
| Persistence | DbContext/UoW, schema, 5 repositories, audit service, claim-number generator, 62 integration tests. | Read-side query services and the SLA query. Switch the test builders to the domain factories (DB-Q12). No schema change unless P3-3 is approved. |
| Infrastructure | `JobExecutionContext` only. | Hangfire jobs and scheduler; Azure Blob and local storage. |
| API | Composition root, HTTP user and correlation context. | JWT bearer + `POST /api/auth/mock-login` (Q-33); role policies; controllers; [S] §10.4 error mapping; correlation-id middleware; Hangfire server and dashboard. |

Earlier decisions that bind this phase:

- **Intake (Q-01):** every Critical rule rejects FNOL with 422.
- **Opening (Q-04):** Draft→Open auto-assigns the handler.
- **Reserves (Q-09/10/11, R-01..03):** semantics as decided (positive amount; Add / Adjust / Reverse; tier by \|delta\|; balance = Σ effective deltas).
- **Defaults Q-05/07/08/13–16/21/28/29/40:** see domain-analysis §5.
- **SLA (Q-20):** audit entries only, plus a computed `isSlaBreached`.
- **Tenancy (DB-Q11):** strict tenancy; jobs receive the organisation and correlation id as arguments.

## 2. Use cases, handlers and FRS traceability

### 2.1 Commands

| Handler | Use case | FRS reference | Business rules enforced (owner) | Expected outcome |
|---|---|---|---|---|
| `CreateClaimCommand` | FNOL intake | §5.1–5.4, §10.1 | BR-C-01, -03, -05, -07 (validator + `Claim.Fnol`); BR-C-02/-06 warnings (`ClaimValidator`); BR-C-04 (counter); optional initial reserve via `ReservingService` (BR-R-01/02/05, BR-C-06/Q-17) | 201 with id, number and warnings. 422 on any Critical. Claim, children, initial reserve and audit in **one transaction**; GL job enqueued after commit when the reserve is auto-approved. |
| `ChangeClaimStatusCommand` | Status transition | §4.1–4.3, BR-ST-01..04, §10.1 | State machine; Open: no Critical issues + Claimant, auto-assign (Q-04); PendingPayment: approved reserve; Close: CC-01..04 with `acknowledgeOpenReserves` (Q-08); Withdraw: reason, no pending (Q-29); Reopen: Supervisor+ and reason, then auto-Open | 200 with new status. 422 lists valid next statuses or blocking conditions. 409 on a concurrent change. |
| `AddClaimPartyCommand` | Add party | §10.1, BR-P-02 | Name rules (Q-27); locked on Closed/Withdrawn (Q-28) | 201; `PARTY_ADDED` audit entry. |
| `RemoveClaimPartyCommand` | Soft-remove party | §10.1, BR-P-01 | Last active Claimant can't be removed → 422 | 204; `PARTY_REMOVED` audit entry. |
| `UploadClaimDocumentCommand` | Upload document | §13, BR-D-01..03, §10.1 | MIME allowlist, ≤ 50 MB, sanitised name, path `{org}/{claim}/{doc}/{name}` (Q-31); allowed in any status (Q-28) | 201 with metadata. Blob stored, DB row and audit committed; the blob is deleted if the DB commit fails. |
| `SubmitReserveTransactionCommand` | Open/adjust reserve | §6.1–6.3, BR-R-01/02/05, BR-C-06, §10.2 | Add/Adjust/Reverse semantics (Q-09); claim status (Q-16); policy linked; $10M aggregate forces approval (`ReservingService`) | 201 with transaction and approval status (+ BR-R-05 warning). Auto-approved → GL job enqueued after commit. |
| `ApproveReserveCommand` | Approve reserve | §6.4, BR-R-02/03/05, §8 | Approver role covers \|delta\| (Supervisor ≤ $100k, Manager ≤ $10M, Q-15); no self-approval; aggregate limit needs the override | 200. 403 if not Supervisor/Manager; 422 for authority, self-approval or limit. GL job enqueued after commit. |
| `RejectReserveCommand` | Reject reserve | §6.4, BR-R-04 | Pending only; same authority as approval; not by the submitter (Q-40); reason required | 200; history row stays as Rejected / posting Cancelled. |
| `RetractReserveCommand` | Retract reserve | §6.4 rule, §10.2 | Pending only; submitter only | 200; status Cancelled. |
| `PostReserveToGeneralLedgerCommand` *(job)* | Simulated GL posting | §6.5, §12.1, BR-R-06 | Only effective transactions; idempotent by key and posting status | `PostingStatus = Posted`, `PostingJobId`, `GL_POSTING_SIMULATED`, exactly once. |
| `MarkReservePostingFailedCommand` *(job)* | Retries exhausted | §12.1 failure handling | No-op if already Posted or Failed | `PostingStatus = Failed`, `GL_POSTING_FAILED`. |
| `DetectSlaBreachesCommand` *(job)* | SLA monitoring | §12.2, Q-20 | Draft/Open, not updated for 48 h, no breach entry in the last 24 h | `SLA_BREACH_DETECTED` per claim; claim untouched. |
| *(P3-4)* `ValidateClaimCommand`, `GrantReserveLimitOverrideCommand`, `RetryReservePostingCommand`, `UpdateClaimNotesCommand` | Gaps the FRS implies (Q-19) | §5.4, BR-R-05/§3, §11.3, §11.3 | See P3-4 | — |

### 2.2 Queries (read side: query ports implemented in Persistence, projections via AutoMapper)

| Handler | Endpoint | FRS reference | Behaviour |
|---|---|---|---|
| `ListClaimsQuery` | `GET /api/claims` | §10.1, §11.1 | Filters: status (multi), loss `dateFrom`/`dateTo`, `assignedHandlerId`, `causeOfLossCode`, `policyId`, `search` (claim number or client name). Paged (page, pageSize) with total count. Rows: id, number, client, policy, loss date, cause, status, `totalReserves` (Σ current balances), computed `isSlaBreached`. Default order: newest first. |
| `GetClaimDetailQuery` | `GET /api/claims/{id}` | §10.1, §11.3 | Claim, loss event, parties, risk objects, validation issues, reserve summary, documents, 10 most recent audit entries, valid next statuses, `isSlaBreached`. 404 if missing or another tenant's. |
| `ListClaimAuditEntriesQuery` | `GET /api/claims/{id}/audit` | §10.1, §14 | Paged, reverse-chronological. |
| `GetClaimReservesQuery` | `GET /api/claims/{id}/reserves` | §10.2, §11.3 | Per component: current balance and pending amount; full transaction history. |
| `ListClaimDocumentsQuery` | `GET /api/claims/{id}/documents` | §10.1, §13 | Metadata + fresh 1-hour read URL (SAS, or the signed local URL). |
| `ListCauseOfLossCodesQuery` | `GET /api/reference/cause-of-loss-codes` | §10.3 | Active codes, optional `perilCategory`. |
| `ListClaimStatusesQuery` | `GET /api/reference/claim-statuses` | §10.3 | Statuses with valid next statuses (from the domain state machine). |
| `SearchPoliciesQuery` | `GET /api/policies/search?q=` | §10.3, §5.5 | Number or client-name match, tenant-scoped. |

### 2.3 Event handlers

| Handler | Trigger | FRS reference | Outcome |
|---|---|---|---|
| `AuditTrailHandler` | Every domain event, **before commit** | BR-A-02, §14.1 | One audit entry per event (16 event types), atomic with the change. |
| `GlPostingTrigger` | `ReserveTransactionAutoApproved` / `Approved`, **after commit** | §6.5, §12.1 | Enqueues `PostGLReserveChangeJob`. |

### 2.4 API (thin controllers → MediatR)

- **Endpoints:** every route of [S] §10.1–10.3 above.
- **Auth:** `POST /api/auth/mock-login` behind `Auth:MockLoginEnabled` (Q-33).
- **Local storage:** `GET /api/files/{token}`, a signed, expiring local-storage download that is only active with the LocalFileSystem provider (Q-32).
- **Role gating ([S] §3):**
  - approve/reject require `supervisor`/`manager` (403);
  - all endpoints need an authenticated user;
  - amount authority, self-approval and reopen rules come from the domain (422).
- **Errors:** [S] §10.4 for 422 (`type`, `title`, `status`, `errors{field:[…]}`); 400 for malformed JSON; 404, 403, 409.
- **Correlation:** the `X-Correlation-ID` header is accepted or generated, and echoed in the response.

## 3. Domain behaviour to implement (from the approved design)

- **`Claim`:**
  - `Fnol`, `RecordValidationResult`;
  - the lifecycle: `Open`, `StartInvestigation`, `RevertToOpen`, `MoveToPendingPayment`, `Close`, `Withdraw`, `Reopen`;
  - `AddParty`, `RemoveParty`, `AddRiskObject`, `UpdateNotes`, `GrantReserveLimitOverride`;
  - the cross-aggregate hooks `RecordActivity`, `EnsureAcceptsReserveActivity`;
  - the state machine and rule catalogue with the [S] §8 messages.
- **`ReserveComponent`:** `CalculateDelta` (Q-09), `Submit`, `Approve`, `Reject`, `Retract`, `MarkPosted`, `MarkPostingFailed` (+ `ResetFailedPosting` if P3-5 is approved). `RequiredAuthority` is persisted (DB-Q10).
- **`ClaimDocument.Upload`:** with sanitisation and the allowlist.
- **Value-object validation:** `Money`, `ClaimNumber`, `PartyName`, `ContactDetails`, `PolicyPeriod.Covers`.
- **Domain services:** `ClaimValidator` and `ReservingService` (cross-aggregate rules, D-04).
- **Events:** as in ARCHITECTURE.md §5.

## 4. Background jobs (Hangfire, SQL Server storage)

| | `PostGLReserveChangeJob` | `SlaMonitoringJob` |
|---|---|---|
| Purpose / FRS | Simulated GL journal for an approved reserve change, [S] §6.5, §12.1, [T] §3.5 | Flag stale claims, [S] §12.2 |
| Trigger | Enqueued **after commit** when a transaction becomes effective (auto or manual approval) | Recurring `*/15 * * * *`, id `sla-monitoring` (AddOrUpdate on start, so no duplicate schedules) |
| Arguments (serialisable only) | `organisationId`, `correlationId`, `reserveTransactionId`, `claimId`, `idempotencyKey` | see P3-1 |
| Side effects | `ReserveHistory.PostingStatus = Posted`, `PostingJobId`, audit `GL_POSTING_SIMULATED`, in one transaction | Audit `SLA_BREACH_DETECTED` only |
| Retry | Hangfire default automatic retry (10 attempts), as [S] §12.1 prescribes | Default; safe because the run is idempotent |
| Failure | On the final attempt: separate transaction sets `PostingStatus = Failed` + `GL_POSTING_FAILED`, then rethrows so Hangfire records the failure | Exception propagates → retry; nothing is partially committed |
| Idempotency | Loads the transaction by id and checks the **idempotency key** and **posting status before any write**. Already Posted → no-op. The status change and audit entry commit together. | 24-hour de-duplication against the audit log, inside a serialised section (below) |
| Concurrency | Two workers posting the same transaction: both may read Pending, but the component's **RowVer** lets only one commit; the other gets a concurrency conflict, Hangfire retries, and the retry sees Posted → no-op. The unique `IdempotencyKey` index also blocks duplicate history rows. | Overlapping runs (manual + scheduled, two servers) are serialised by a **transaction-scoped SQL Server application lock** (`sp_getapplock`) per organisation. The second run then sees the first run's entries. No new infrastructure. |

**Scenarios the design must cover**

- **Same job enqueued twice:** the second run is a no-op.
- **Retry after an exception:** the transaction rolled back, so the retry redoes the operation cleanly.
- **Business operation committed but Hangfire never recorded success** (crash): the re-run sees Posted, so it's a no-op.
- **Two workers at once:** the row version (GL) or the application lock (SLA) lets only one through.
- **Older execution:** it can't overwrite newer data because every update goes through `RowVer`.
- **Manual trigger during an automatic run:** handled by the lock (SLA) or the status check (GL).

**Known gap — the dual write (P3-2).** The GL job is enqueued after the business transaction commits, which keeps
jobs from ever seeing uncommitted data (D-06). If the process dies between that commit and the enqueue, the posting
stays `Pending` with no job.

## 5. Transaction boundaries

- **Commands:** every command runs in one DB transaction (`UnitOfWorkBehavior`). Audit entries are written inside it
  (pre-commit event handlers). Integrations (Hangfire enqueue) run after commit.
- **Claim numbers:** generated inside the FNOL transaction, so a failed FNOL leaves no gap.
- **Document upload:** the blob upload happens before the DB commit; on a DB failure the blob is deleted (best effort,
  logged).
- **Jobs:** each job execution is one command, so one transaction. Failure marking is a second, separate command.

## 6. Packages to add (justified)

| Package | Why | Notes |
|---|---|---|
| `Hangfire.Core`, `Hangfire.SqlServer`, `Hangfire.AspNetCore` 1.8.x | [T] §2.3 / §3.5 mandate Hangfire. | Pin `Newtonsoft.Json` ≥ 13.0.1 (Hangfire transitive vulnerability). |
| `Azure.Storage.Blobs` | [T] §3.6 / [S] §13 Blob storage. | 12.26.x, to avoid .NET 10 transitive packages. |
| `Microsoft.AspNetCore.Authentication.JwtBearer` 9.0.x | JWT validation (Q-33). | — |
| `Swashbuckle.AspNetCore` 9.0.x | Lets reviewers explore and try the API (Bearer support). Optional. | Exposed only in Development, or when enabled by config. |

## 7. Testing strategy

| Layer | Tests | Runs against |
|---|---|---|
| Domain | Restored unit tests: state machine, closure conditions, authority, self-approval, Q-09 semantics, aggregate limit, posting idempotency, value objects | in-memory |
| Application handlers | Every command and query through the **real MediatR pipeline and real persistence**: success, 422 rules, invalid transitions, 404/other tenant, 403 roles, domain invariants, FRS edge cases | LocalDB / CI SQL Server (throwaway DB per run) |
| Jobs | GL: run twice; retry after a simulated failure; concurrent execution (parallel workers on one transaction); failure after partial processing; re-execution after a simulated crash; duplicate enqueue; Failed after the last attempt. SLA: twice; concurrent runs; 24-hour de-duplication; no claim update. | LocalDB, real transactions and row versions |
| API | Thin integration tests (`WebApplicationFactory`): auth/roles, the §10.4 error body, correlation header, a happy path per controller | LocalDB |
| Architecture | Existing dependency tests, extended for the new projects | — |

Hangfire's own processing isn't required for the job tests. The job classes are invoked directly with their
serialisable arguments in fresh DI scopes, which matches how Hangfire activates them. Hangfire registration and the
recurring schedule are checked separately.

## 8. Questions requiring a decision (P3-n)

### P3-1 — SLA job across organisations *(§12.2 vs DB-Q11 strict tenancy)*

- **Specified.** §12.2: "Find all claims with Status IN (Draft, Open)…" — one recurring job for the whole system.
  DB-Q11 says jobs run with an organisation passed as an argument, and no read is ever unfiltered.
- **Options.**
  - **(a) Fan-out.** The recurring job reads only the distinct `OrganisationId`s that have Draft/Open claims (a single
    explicit cross-tenant query returning ids only). It enqueues one tenant-scoped SLA job per organisation, and all
    claim reads and writes run tenant-filtered.
  - **(b) One system-wide job** that ignores the tenant filter. This contradicts DB-Q11.
  - **(c) Organisations from configuration** (`Tenancy:Organisations`). There is no organisation table, so a new
    tenant would be missed until configured.
- **Recommendation: (a).**

### P3-2 — Lost GL posting between commit and enqueue *(D-06, §6.5)*

- **Options.**
  - **(a) Accept the gap.** The transaction stays Approved + Pending forever and nothing visible flags it.
  - **(b) A recovery sweep** (recurring, e.g. every 15 min). It re-enqueues postings of effective transactions still
    `Pending` 5+ minutes after approval. The posting job is idempotent, so duplicates are harmless. No schema change.
  - **(c) Transactional outbox.** A new table written in the business transaction plus a dispatcher. This needs a
    schema change.
- **Recommendation: (b).**

### P3-3 — `Idempotency-Key` header for write operations *(§10 intro)*

- **Specified.** §10: "All write operations are idempotent where an Idempotency-Key header is provided." There is no
  storage design (Q-39 deferred it).
- **Options.**
  - **(a) Implement now.** New table `IdempotencyRecords (OrganisationId, Key, RequestHash, StatusCode, ResponseBody,
    CreatedAt)`, unique `(OrganisationId, Key)`, written in the command transaction; a replay returns the stored
    response, and a mismatched body gives 422. **Schema change → needs your approval.**
  - **(b) Defer** and document it as not implemented.
- **Recommendation: (a)**. It is an explicit API requirement.

### P3-4 — Endpoints the FRS implies but §10 does not list *(Q-19)*

| Endpoint | FRS basis | Recommendation |
|---|---|---|
| `POST /api/claims/{id}/validate` | §5.4: "may also be called explicitly via the validate endpoint" | Implement |
| `PUT /api/claims/{id}/reserve-limit-override` (Manager) | BR-R-05 and §3: without it, a reserve over the $10M aggregate can never be approved | Implement |
| `POST /api/claims/{id}/reserves/{txnId}/retry-posting` | §11.3: "Failed (with retry button for Failed)" | Implement (see P3-5) |
| `PUT /api/claims/{id}/notes` | §11.3: "Claim notes field (editable)" | Implement |
| Link policy after intake; add risk objects after intake | Implied by BR-C-06; no UI in §11 | Don't implement now |

### P3-5 — GL retry semantics *(§11.3)*

- **Options.**
  - **(a)** Any authenticated role may retry a **Failed** posting. The domain resets it `Failed → Pending` and
    enqueues a new job with the same idempotency key. Retrying a non-Failed posting gives 422.
  - **(b)** Same, restricted to Supervisor/Manager.
- **Recommendation: (a).** §11.3 shows the button without role gating.

### P3-6 — Hangfire storage and dashboard

- **Storage.** Hangfire tables live in the **same database, schema `HangFire`**, created by Hangfire on start. They
  are not part of the EF migrations, so the claims schema stays unchanged.
- **Dashboard.** Exposed only in Development, or when `Hangfire:DashboardEnabled = true`.
- **Recommendation:** as described. The alternative is a separate Hangfire database.

### P3-7 — "Assigned handler (text search)" filter *(§11.1 vs §10.1)*

- **Specified.** The UI describes a text search; the API parameter is `assignedHandlerId`. There is no user or
  handler table, so names can't be searched.
- **Recommendation:** filter by `assignedHandlerId` (exact), as in §10.1. A text search would need a user directory
  that doesn't exist.

**Minor defaults** (I'll proceed unless you object):

- **Claim detail:** shows the 10 most recent audit entries.
- **Claims list:** default page size 20, maximum 100; default order `ReportedDate` desc.
- **Mock users and tokens:** three mock users (handler, supervisor, manager) in configuration; token lifetime 60
  minutes.
- **Request limit:** 50 MB request-size limit on the upload endpoint.
- **CI:** the CI workflow runs all test projects.

## 9. Implementation order

1. Domain behaviour + domain unit tests.
2. Application commands and queries + audit and GL event handlers.
3. Persistence query services, and the test builders switched to domain factories.
4. Infrastructure: storage, then Hangfire jobs, then scheduler.
5. API: auth, errors, correlation, controllers, Hangfire hosting.
6. Handler, job and API tests on LocalDB.
7. `BACKEND_IMPLEMENTATION.md`; full verification.

## 10. Approved decisions (2026-11-26)

**P3-1 — SLA across organisations.**
- A recurring dispatcher reads distinct `OrganisationId`s with Draft/Open claims. This is the **only allowed
  unfiltered read**: a dedicated `IgnoreQueryFilters()` method that returns ids only, documented in ARCHITECTURE.md.
- It enqueues one per-organisation SLA job with arguments `organisationId` and a new `correlationId`.
- The per-organisation job carries `[DisableConcurrentExecution]`. The transaction-scoped application lock and the
  24-hour de-duplication stay as database-level protection.

**P3-2 — GL recovery sweep, per organisation like SLA.**
- Selects only `PostingStatus = Pending` with `ApprovalStatus` Approved/AutoApproved and `ApprovedAt` older than a
  configurable threshold (default 5 minutes).
- Never touches Failed postings (manual retry covers those). Each re-enqueue is logged.
- ARCHITECTURE.md documents why this replaces an outbox: the posting job is idempotent.

**P3-3 — `Idempotency-Key`: implement.**
- New table `IdempotencyRecords`; schema change approved.
- A concurrent request with the same key while the first is in flight gets **409**.
- Only 2xx and 4xx responses are stored, never 5xx.
- `RequestHash` covers method + route + body.
- A recurring per-organisation job purges records older than 24 hours (configurable).
- The Angular FNOL form will send one key per submission and reuse it on retry (frontend phase).

**P3-4 — Endpoints added.** Validate; reserve-limit override (Manager); GL retry; notes. **Plus:**

| Endpoint | Rules |
|---|---|
| `PUT /api/claims/{id}/handler` | Assigns a handler from the mock user store; name denormalised into `Claims.AssignedHandlerName`. |
| `POST /api/claims/{id}/validation-issues/{issueId}/acknowledge` | Warnings only. |
| `PUT /api/claims/{id}/policy` | Links a policy after intake; re-runs validation. |

**Q-04 kept.** `PUT /handler` sets or changes the handler at any time. If none is set at Draft→Open, the acting user
is still auto-assigned.

**Acknowledge (narrows Q-02).**
- Draft→Open requires the **BR-C-02** warning, when present, to be acknowledged. Other warnings never block.
- An acknowledgement is **reset when the rule's inputs change** (loss date or linked policy). The issue is then
  re-raised unacknowledged and `VALIDATION_ISSUE_ADDED` is logged again.
- Every acknowledgement is audited (who, when).
- Storage: issues get a stable `Id`, `AcknowledgedAt`/`AcknowledgedByUserId` and an input fingerprint inside the
  existing JSON column. No column change.

**New audit event types.** `HANDLER_ASSIGNED`, `POLICY_LINKED`, `VALIDATION_ISSUE_ACKNOWLEDGED`,
`RESERVE_LIMIT_OVERRIDE_GRANTED`, `NOTES_UPDATED`, `GL_POSTING_RETRIED`, each with old and new values.

**Assign handler.** Supervisor/Manager only. Not on Closed/Withdrawn claims.

**Link policy.**
- Allowed only while the claim has **no reserve transactions in any status**; otherwise 422.
- A relink refreshes `PolicyNumber`/`ClientName`, re-runs validation (resetting the BR-C-02 acknowledgement), and
  audits `POLICY_LINKED` with old and new values.
- **Relinking** an already linked policy is limited to the assigned handler or a Supervisor/Manager.
- *Interpretation (documented, not asked):* the **first** link of an unknown-policy claim follows the general rule
  (any role), because no handler is usually assigned yet in Draft.

**P3-5 — GL retry.**
- Any role; Failed postings only.
- Audited as `GL_POSTING_RETRIED` with who retried and the previous failure reason, taken from the last
  `GL_POSTING_FAILED` entry.
- Failed → Pending goes through the component's `RowVer`, so a concurrent second retry returns 409/422 and never
  enqueues twice.

**P3-6 — Hangfire.**
- Same database, schema `HangFire`, created by Hangfire.
- Dashboard enabled when `Hangfire:DashboardEnabled = true` (also in deployed environments), protected by a Basic
  Auth `IDashboardAuthorizationFilter` with credentials from configuration/Key Vault, so reviewers can watch the GL
  and SLA jobs.

**P3-7 — Handler filter.**
- The API filters by `assignedHandlerId`.
- New `GET /api/users/handlers`, backed by the mock user store, feeds the UI dropdown and the "Assigned to me"
  toggle.
- `Claims.AssignedHandlerName` is denormalised at assignment (schema change approved).
- ARCHITECTURE.md documents the mock user store as a stand-in for a real user directory.
