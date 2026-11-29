# Claims Management System — Backend Implementation

> **Phase 3: application use cases, API, Hangfire background processing.** This document describes the code as
> implemented. **[S]** = Claims Module Candidate Specification (the FRS). **Q-nn / R-nn** = decisions in
> [docs/domain-analysis.md](docs/domain-analysis.md) §5 and [ARCHITECTURE.md](ARCHITECTURE.md) §10. **DB-Qn** = the
> Phase 2 decisions. **P3-n** = the Phase 3 decisions in
> [docs/backend-implementation-plan.md](docs/backend-implementation-plan.md) §10.

## 1. Implemented application use cases

| Area | Use cases |
|---|---|
| **Intake** | FNOL with an optional initial reserve; explicit re-validation; acknowledging a warning. |
| **Lifecycle** | Every [S] §4 transition: Draft→Open, Open↔UnderInvestigation, →PendingPayment, Close, Withdraw, Reopen. |
| **Maintenance** | Add/remove party; assign handler; link policy after intake; edit notes; reserve-limit override. |
| **Reserves** | Submit (Add / Adjust / Reverse); approve; reject; retract; manual GL retry; reserve summary and history. |
| **Documents** | Upload to Blob/local storage; list with a 1-hour read URL; signed local download. |
| **Queries** | Claims list (filter, search, page); claim detail; audit trail; reference data; policy search; handler list. |
| **Background** | GL posting, failure marking, SLA monitoring, GL recovery sweep, idempotency purge, per-tenant fan-out. |
| **Cross-cutting** | Audit trail from domain events, `Idempotency-Key`, JWT + mock login, correlation ids, [S] §10.4 errors. |

Business rules live in the Domain:
- **Aggregates:** `Claim`, `ReserveComponent`, `ClaimDocument`.
- **Domain services:** `ClaimValidator` (BR-C rules that need the policy and reference data) and `ReservingService`
  (reserve rules that need the claim, policy and all components).

Handlers load aggregates, call one domain operation and save. They never re-implement a rule.

## 2. Handler-to-FRS mapping

### 2.1 Commands

| Handler | Use case | FRS reference | Business rules (owner) | Expected outcome |
|---|---|---|---|---|
| `CreateClaimCommand` | FNOL intake | §5.1–5.4, §10.1 | BR-C-01/03/05/07 Critical → 422 (Q-01; validator + `ClaimValidator`); BR-C-02/06 warnings stored on the Draft; BR-C-04 gap-free number per organisation and year; initial reserve through `ReservingService` (BR-R-01/02/05; policy required) | 201 with id, number and warnings. Claim, children, number, reserve and audit commit in one transaction; the GL job is enqueued after commit when the reserve is auto-approved. |
| `ValidateClaimCommand` | Re-run validation | §5.4 ("validate endpoint"), P3-4 | Same rule set; an issue keeps its id and acknowledgement while its inputs are unchanged | 200 with the current issues; new issues are audited `VALIDATION_ISSUE_ADDED`. |
| `AcknowledgeValidationIssueCommand` | Acknowledge a warning | BR-C-02, P3-4 | Warnings only (Critical → 422 `ISSUE_NOT_ACKNOWLEDGEABLE`); unknown issue → 404 | 200; `VALIDATION_ISSUE_ACKNOWLEDGED` (who, when). |
| `ChangeClaimStatusCommand` | Status transition | §4.1–4.3, BR-ST-01..04 | State machine (invalid → 422 with `validNextStatuses`). **Open:** no Critical issues, active Claimant, BR-C-02 acknowledged, auto-assign (Q-04). **PendingPayment:** an approved reserve. **Close:** CC-01..04 with `acknowledgeOpenReserves` (Q-08). **Withdraw:** reason, no pending reserves (Q-29). **Reopen:** Supervisor+ (BR-ST-04) and reason, then Open. | 200 with the new status; `STATUS_CHANGED` / `CLAIM_CLOSED` / `CLAIM_REOPENED`; 409 on a concurrent change. |
| `AddClaimPartyCommand` | Add party | §10.1, BR-P-02, Q-27/28 | Name and contact rules; Closed/Withdrawn claims are locked | 201; `PARTY_ADDED`. |
| `RemoveClaimPartyCommand` | Remove party (soft) | §10.1, BR-P-01 | The last active Claimant can't be removed | 204; `PARTY_REMOVED`. |
| `AssignClaimHandlerCommand` | Assign handler | §4.1, P3-4, P3-7 | Supervisor/Manager (403); handler must exist in the user directory (422); not on Closed/Withdrawn | 200; name denormalised; `HANDLER_ASSIGNED`. |
| `LinkClaimPolicyCommand` | Link policy after intake | BR-C-06, P3-4 | First link: any role. Relink: assigned handler or Supervisor/Manager (403), only while the claim has no reserve transactions (422). Validation re-run; BR-C-02 acknowledgement resets. | 200 with the issues; `POLICY_LINKED` (old/new). |
| `UpdateClaimNotesCommand` | Edit notes | §11.3, P3-4 | Length limit; locked on Closed/Withdrawn | 204; `NOTES_UPDATED`. |
| `GrantReserveLimitOverrideCommand` | Override the $10M aggregate | BR-R-05, §3, P3-4 | Manager only | 204; `RESERVE_LIMIT_OVERRIDE_GRANTED`. |
| `SubmitReserveTransactionCommand` | Open/adjust reserve | §6.1–6.3, BR-R-01/02/05, BR-C-06, §10.2 | Add/Adjust/Reverse semantics (Q-09/R-03); claim status Draft…PendingPayment (Q-16); policy linked; tier by \|delta\|; aggregate > $10M forces approval | 201 with the transaction, approval status and BR-R-05 warning. Auto-approved → GL job after commit. |
| `DecideReserveTransactionCommand` (Approve) | Approve reserve | §6.4, BR-R-02/03/05, §8 | Supervisor/Manager (403); role authority covers \|delta\|; no self-approval; aggregate limit needs the override (422) | 200; `RESERVE_APPROVED`; GL job after commit. |
| `DecideReserveTransactionCommand` (Reject) | Reject reserve | §6.4, BR-R-04, Q-40 | Pending only; same authority as approval; reason required | 200; Rejected, posting Cancelled; `RESERVE_REJECTED`. |
| `DecideReserveTransactionCommand` (Retract) | Retract reserve | §6.4, §10.2 | Pending only; submitter only (403) | 200; Cancelled; `RESERVE_RETRACTED`. |
| `RetryReservePostingCommand` | Retry a failed GL posting | §11.3, P3-5 | Any role; Failed only (422); Failed→Pending through the component row version (409 on a double click) | 202; `GL_POSTING_RETRIED` (who, previous failure reason); one new job after commit. |
| `UploadClaimDocumentCommand` | Upload document | §13, BR-D-01..03 | MIME allowlist, ≤ 50 MB, sanitised name, path `{org}/{claim}/{doc}/{name}`; any status (Q-28) | 201; `DOCUMENT_UPLOADED`; the blob is deleted if the DB commit fails. |
| `PostReserveToGeneralLedgerCommand` *(job)* | Simulated GL posting | §6.5, §12.1, BR-R-06 | Key and claim must match the transaction; already Posted → no-op | Posted + `PostingJobId` + `GL_POSTING_SIMULATED`, once. |
| `MarkReservePostingFailedCommand` *(job)* | Retries exhausted | §12.1 | No-op unless Pending | Failed + `GL_POSTING_FAILED`. |
| `RecoverPendingGlPostingsCommand` *(job)* | Lost enqueue | P3-2 | Approved/AutoApproved, posting Pending, `ApprovedAt` older than the threshold; never Failed | Re-enqueues the posting with the same key; logs each one. |
| `DetectSlaBreachesCommand` *(job)* | SLA monitoring | §12.2, Q-20/21 | Draft/Open, no update for 48 h, no breach entry in the last 24 h | `SLA_BREACH_DETECTED` per claim; the claim row is untouched. |
| `PurgeIdempotencyRecordsCommand` *(job)* | Idempotency retention | P3-3 | Records older than the retention period (24 h) | Rows deleted for that organisation. |

### 2.2 Queries

| Handler | FRS reference | Behaviour |
|---|---|---|
| `ListClaimsQuery` | §10.1, §11.1 | Filters: status (multi), loss `dateFrom`/`dateTo`, `assignedHandlerId`, `causeOfLossCode`, `policyId`, `search` (claim number or client name, LIKE with escaping). Page size 20 by default, maximum 100. Newest first. Each row has `totalReserves`, `assignedHandlerName` and a computed `isSlaBreached`. |
| `GetClaimDetailQuery` | §10.1, §11.3 | Claim, loss event, parties, risk objects, issues, reserve summary, documents, 10 latest audit entries, valid next statuses. 404 for a missing claim or another tenant's. |
| `ListClaimAuditEntriesQuery` | §10.1, §14 | Paged, newest first. |
| `GetClaimReservesQuery` | §10.2, §11.3 | Per component: balance and pending amount; full history with posting status. |
| `ListClaimDocumentsQuery` | §10.1, §13 | Metadata plus a fresh 1-hour URL (SAS, or a signed local URL). The blob path is never exposed. |
| `ListCauseOfLossCodesQuery`, `ListClaimStatusesQuery` | §10.3 | Active codes with an optional `perilCategory` filter; statuses with their valid next statuses, from the domain state machine. |
| `SearchPoliciesQuery` | §10.3, §5.5 | Policy number or client name, tenant-scoped. |
| `ListHandlersQuery` | P3-7 | Users from the mock user directory in the caller's organisation. |

### 2.3 Domain-event handlers

| Handler | When | FRS reference | Outcome |
|---|---|---|---|
| `AuditTrailHandler` | Before commit, for every domain event | BR-A-02, §14.1 | One audit entry per event (22 event types), atomic with the change. |
| `GlPostingTrigger` | After commit; `AutoApproved`, `Approved`, `PostingRetried` | §6.5, §12.1 | Enqueues `PostGlReserveChangeJob`. |

## 3. Business rules per handler

Rule codes and messages come from the domain catalogues (`ClaimRules`, `ReserveRules`, `DocumentRules`) with the
[S] §8 wording. A 422 body lists the codes in `ruleCodes` and the messages per field in `errors`.

- **Input shape** (required fields, lengths, email format, the `Reverse` amount must be null): FluentValidation in
  the Application layer → 422 `ValidationError`.
- **Invariants:**
  - Claim: status, claimant, lock on Closed/Withdrawn, handler.
  - Reserves: authority, self-approval, delta, sign, the aggregate limit through `ReservingService`.
  - Documents: MIME type, size, file name.
  - Raised as `DomainException` → 422.
- **Authorization:**
  - Coarse role gates are endpoint policies → 403: approve/reject/assign = Supervisor or Manager; override = Manager.
  - Rules that depend on data are `DomainAuthorizationException` → 403: retract by someone other than the submitter;
    relink by someone other than the assigned handler; reopen is a rule (BR-ST-04) → 422.
- **Tenancy:**
  - Every read and write is filtered by the caller's organisation, so another tenant's claim is 404.
  - A request without an organisation claim can't write (DB-Q11).

## 4. API endpoints

All endpoints require a JWT, except `POST /api/auth/mock-login`, `GET /api/auth/mock-users` and the signed local
download. Writes accept `Idempotency-Key`.

| Method and route | Use case | Roles |
|---|---|---|
| `POST /api/claims` | `CreateClaimCommand` | any |
| `GET /api/claims` | `ListClaimsQuery` | any |
| `GET /api/claims/{id}` | `GetClaimDetailQuery` | any |
| `PUT /api/claims/{id}/status` | `ChangeClaimStatusCommand` | any (Reopen: Supervisor+) |
| `PUT /api/claims/{id}/handler` | `AssignClaimHandlerCommand` | Supervisor, Manager |
| `PUT /api/claims/{id}/policy` | `LinkClaimPolicyCommand` | any (relink: assigned handler or Supervisor+) |
| `PUT /api/claims/{id}/notes` | `UpdateClaimNotesCommand` | any |
| `POST /api/claims/{id}/validate` | `ValidateClaimCommand` | any |
| `POST /api/claims/{id}/validation-issues/{issueId}/acknowledge` | `AcknowledgeValidationIssueCommand` | any |
| `PUT /api/claims/{id}/reserve-limit-override` | `GrantReserveLimitOverrideCommand` | Manager |
| `GET /api/claims/{id}/audit` | `ListClaimAuditEntriesQuery` | any |
| `POST /api/claims/{id}/parties` | `AddClaimPartyCommand` | any |
| `DELETE /api/claims/{id}/parties/{partyId}` | `RemoveClaimPartyCommand` | any |
| `POST /api/claims/{id}/reserves` | `SubmitReserveTransactionCommand` | any |
| `GET /api/claims/{id}/reserves` | `GetClaimReservesQuery` | any |
| `POST /api/claims/{id}/reserves/{txnId}/approve` | `DecideReserveTransactionCommand` | Supervisor, Manager |
| `POST /api/claims/{id}/reserves/{txnId}/reject` | `DecideReserveTransactionCommand` | Supervisor, Manager |
| `POST /api/claims/{id}/reserves/{txnId}/retract` | `DecideReserveTransactionCommand` | submitter |
| `POST /api/claims/{id}/reserves/{txnId}/retry-posting` | `RetryReservePostingCommand` | any |
| `POST /api/claims/{id}/documents` (multipart) | `UploadClaimDocumentCommand` | any |
| `GET /api/claims/{id}/documents` | `ListClaimDocumentsQuery` | any |
| `GET /api/files/local?path&expires&signature` | Signed local download (Q-32; only with the LocalFileSystem provider) | anonymous, HMAC-signed |
| `GET /api/reference/cause-of-loss-codes`, `GET /api/reference/claim-statuses` | Reference data | any |
| `GET /api/reference/reserve-authority-thresholds` | `GetReserveAuthorityThresholdsQuery` (added in Phase 4, decision F-4) | any |
| `GET /api/policies/search?q=` | `SearchPoliciesQuery` | any |
| `GET /api/users/handlers` | `ListHandlersQuery` | any |
| `POST /api/auth/mock-login`, `GET /api/auth/mock-users` | Reviewer test accounts (Q-33), behind `Auth:MockLoginEnabled` | anonymous |
| `/hangfire` | Dashboard (P3-6), behind `Hangfire:DashboardEnabled` | Basic Auth |

**Error contract** ([S] §10.4): `{ type, title, status, errors, traceId }`.

| Status | `type` |
|---|---|
| 422 | `ValidationError` (plus `ruleCodes` / `validNextStatuses` for rule violations) |
| 404 | `NotFound` |
| 403 | `Forbidden` |
| 409 | `ConcurrencyConflict` / `IdempotencyConflict` |
| 500 | `ServerError` (no details) |

`X-Correlation-ID` is accepted or generated, echoed in the response, written on every audit entry and passed to jobs.

**CORS (added in Phase 4, decision F-1).** The `Cors:AllowedOrigins` setting is empty by default, so no CORS headers
are sent. When set (e.g. the Azure Static Web Apps URL), the API:
- allows GET/POST/PUT/DELETE;
- allows the `Authorization`, `Content-Type`, `Idempotency-Key` and `X-Correlation-ID` headers;
- exposes `X-Correlation-ID`.

## 5. Background jobs and their business purpose

| Job | Business purpose | FRS | Input (serialisable only) |
|---|---|---|---|
| `PostGlReserveChangeJob` | Post the simulated GL journal for an effective reserve change: DR Change in Outstanding Reserves / CR Outstanding Loss Reserves | §6.5, §12.1 | `organisationId`, `correlationId`, `reserveTransactionId`, `claimId`, `idempotencyKey` (+ Hangfire `PerformContext`, `CancellationToken`) |
| `SlaMonitoringJob` | Flag Draft/Open claims with no update for 48 h | §12.2 | `organisationId`, `correlationId` |
| `GlPostingRecoveryJob` | Re-enqueue effective postings still Pending after the threshold (a lost enqueue) | P3-2 | `organisationId`, `correlationId` |
| `IdempotencyPurgeJob` | Delete `IdempotencyRecords` past retention | P3-3 | `organisationId`, `correlationId` |
| `TenantFanOutJob` | Recurring entry point: enqueue one of the jobs above per organisation | P3-1 | none |

**Jobs hold no business logic.** Each one:

1. sets the tenant and correlation context (`JobExecutionContext.Begin`);
2. sends one command through the normal MediatR pipeline (validation + transaction);
3. logs with the correlation id, idempotency key and job id.

Exceptions are never swallowed. Dependencies come from DI; Hangfire activates jobs in a fresh scope.

## 6. Hangfire scheduling and triggering

- **Storage.** SQL Server, same database, schema `HangFire`. Hangfire creates its tables on start; they are not part
  of the EF migrations.
- **Server.** On unless `BackgroundJobs:ServerEnabled = false`.

| Trigger | Mechanism | Default |
|---|---|---|
| GL posting | `GlPostingTrigger` enqueues **after commit** when a transaction becomes effective (auto-approval, approval) or a failed posting is retried | — |
| SLA monitoring | Recurring `sla-monitoring` → `TenantFanOutJob.DispatchSlaMonitoringAsync` → one `SlaMonitoringJob` per organisation | `*/15 * * * *` |
| GL recovery | Recurring `gl-posting-recovery` → per-organisation `GlPostingRecoveryJob` | `*/15 * * * *`, threshold 5 min |
| Idempotency purge | Recurring `idempotency-purge` → per-organisation `IdempotencyPurgeJob` | `0 * * * *`, retention 24 h |

- **Registration.** Recurring jobs are registered with `AddOrUpdate` at start-up, under fixed ids, so restarts and
  multiple instances never create duplicate schedules. All values are configurable in the `BackgroundJobs` section.
- **Fan-out.** It reads organisation ids through `IOrganisationQueries`, the **only unfiltered read** in the system
  (ids only; see ARCHITECTURE.md §7).

### Retry behaviour and failure handling

| Job | Retry | Final failure |
|---|---|---|
| `PostGlReserveChangeJob` | `AutomaticRetry(Attempts = 10, OnAttemptsExceeded = Fail)`, as [S] §12.1 prescribes | On the 10th retry a **new DI scope** runs `MarkReservePostingFailedCommand` (Failed + `GL_POSTING_FAILED`), then the exception is rethrown so Hangfire records the job as Failed. A user can retry from the claim page. |
| `SlaMonitoringJob`, `GlPostingRecoveryJob` | 3 attempts, `DisableConcurrentExecution(300 s)` | Nothing is partially committed (one transaction); the next schedule runs again. |
| `IdempotencyPurgeJob`, `TenantFanOutJob` | 3 attempts | Safe to repeat. |

## 7. Idempotency strategies

| Job / operation | Strategy | Guaranteed by |
|---|---|---|
| GL posting | The business key is `ReserveTransaction.IdempotencyKey` (`Reserve:{componentId}:Change:{n}`, unique index). The command checks that key and the claim match, and returns early if already **Posted**, before any write. Posted, the job id and the audit entry commit in one transaction. | DB status + unique key + row version |
| Duplicate enqueue (recovery sweep, manual retry, Hangfire retry) | All carry the same key; whichever run commits first wins and the rest are no-ops. | as above |
| Crash after the GL accepted but before the commit | The re-run calls the GL again **with the same idempotency key** and then commits Posted. The local DB never double-posts; the external ledger must de-duplicate on the key (BR-R-06), which the simulated GL does. | key passed to the GL |
| SLA monitoring | 24-hour de-duplication against existing `SLA_BREACH_DETECTED` entries, read inside the per-organisation lock. | DB lock + audit query |
| Recovery sweep | Only re-enqueues; idempotency is the posting job's. Never touches Failed. | posting job |
| Purge | Deleting old rows is naturally idempotent. | — |
| HTTP writes (`Idempotency-Key`, P3-3) | `IdempotencyRecords (OrganisationId, Key)` PK. `RequestHash` = SHA-256 of method + path + body. Same key + same hash → stored response replayed (`Idempotent-Replayed: true`); different hash → 422. 2xx is stored in the command transaction; 4xx is stored after rollback; 5xx is never stored. | PK + application lock |

Hangfire job ids, recurring ids and in-memory flags are **not** relied on for business idempotency.

## 8. Concurrency protection

| Scenario | Protection | Result |
|---|---|---|
| Two workers post the same transaction | `ReserveComponent.RowVer` (any change to a child bumps the root) | One commits; the other gets `ConcurrencyConflictException`; Hangfire retries; the retry sees Posted → no-op. |
| Concurrent approvals, rejections or retracts of one transaction | Same row version | One 200; the rest 409 (or 422 once they see it decided). |
| Double-clicked GL retry | Failed→Pending through the row version | One 202 and one job; the rest 409/422. |
| Concurrent claim updates (status, parties, notes, reserve activity) | `Claims.RowVer`; reserve and document work also bumps the claim (`RecordActivity`) | 409, never a lost update. An older execution can't overwrite newer data. |
| Overlapping SLA runs for one organisation (scheduled + manual, two servers) | `[DisableConcurrentExecution]` (Hangfire) **plus** a transaction-scoped `sp_getapplock` on `sla-monitoring:{org}` with a 30 s timeout, at the DB level | Serialised; the second run sees the first run's entries. If the lock times out, the run throws and Hangfire retries. |
| Same `Idempotency-Key` while the first request is in flight | Transaction-scoped `sp_getapplock` on `idempotency:{org}:{key}` with a zero timeout | 409 `IdempotencyConflict`. |
| Concurrent FNOLs | `ClaimNumberSequences` row updated with `MERGE … WITH (HOLDLOCK)` inside the FNOL transaction | Gap-free and unique (BR-C-04). |

There is no new infrastructure (no Redis or distributed lock service). The only locks are SQL Server application
locks, scoped to the transaction, used where a row version can't express the race (SLA dedup and an in-flight key).

## 9. Transaction boundaries and failure handling

- **Commands.**
  - One DB transaction per command (`UnitOfWorkBehavior`).
  - Audit entries are written inside it by the pre-commit domain-event handlers.
  - Integration work (Hangfire enqueue) runs **after commit**, so jobs never see uncommitted data.
- **FNOL.** The claim, children, claim number, initial reserve and every audit entry are atomic. A failure leaves no
  claim and no number gap.
- **Lost enqueue between commit and enqueue.** The posting stays Pending; the recovery sweep re-enqueues it after 5
  minutes (P3-2, instead of an outbox).
- **Document upload.**
  - The blob is uploaded first; then the DB row and audit entry are committed.
  - If the commit fails, the blob is deleted (best effort, logged).
  - If storage fails: 500, nothing is written, and the `Idempotency-Key` isn't stored, so the client can retry.
- **Jobs.**
  - Each execution is one command, so one transaction; failure marking is a separate transaction in a new scope.
  - Cancellation tokens flow into EF and the GL call. An interrupted worker rolls back, and Hangfire re-runs the job.
- **Idempotent HTTP writes.**
  - Lock, lookup, command and stored 2xx response share one transaction.
  - A 4xx is stored with a separate `INSERT … WHERE NOT EXISTS` after the rollback.

## 10. Tests and coverage

All suites were run on 2026-11-26 against SQL Server LocalDB 2022: `dotnet test ClaimsModule.sln -c Release`,
**210 passed, 0 failed**. The DB suites create and drop a uniquely named database per run.

Phase 4 added 3 API integration tests (thresholds endpoint; no CORS headers by default; a configured origin gets
the preflight and the exposed header, a foreign origin doesn't). Final run on 2026-11-27: **213 passed**
(Domain 67, Architecture 23, Persistence 66, API 57).

| Project | Tests | Covers |
|---|---|---|
| `ClaimsModule.Domain.UnitTests` | 67 | State machine, closure conditions, Open preconditions, acknowledgement and its reset, handler assignment, policy link/relink, authority tiers, self-approval, Q-09 delta semantics, aggregate limit, retract ownership, posting idempotency (Posted / Failed / retry), value objects, file names. |
| `ClaimsModule.Persistence.IntegrationTests` | 66 | Schema and migrations, mappings, constraints, tenancy filter and write guard, row versions, claim-number counter, audit log, query services. Includes a regression test for children added to a loaded aggregate (see §11). |
| `ClaimsModule.Api.IntegrationTests` | 54 | **Real host (`WebApplicationFactory`), real SQL Server, real MediatR pipeline and JWT.** Every handler through HTTP: success, 422 rules, invalid transitions, 404 / other tenant, 403 roles, domain invariants, the error body, the correlation id. **Jobs:** same job twice; retry after a GL outage; failure after the GL accepted; re-execution after a worker interruption (cancellation); 4 concurrent executions; duplicate enqueue through the recovery sweep; final attempt → Failed using a real Hangfire `PerformContext` (`RetryCount = 10`) stored in Hangfire SQL storage; manual retry; double-clicked retry; concurrent approvals; SLA once / 24-hour repeat / claim untouched / 3 parallel runs / tenant isolation; fan-out per organisation; recurring registration in real Hangfire storage; job attributes. **Idempotency-Key:** replay, different body, stored 4xx, unstored 5xx, in-flight 409 (held app lock), purge. |
| `ClaimsModule.ArchitectureTests` | 23 | Layer dependency rules. |

- **Test doubles.** Only the external boundaries are replaced: the Hangfire **client** (records jobs, which the tests
  execute exactly as Hangfire would, in a fresh scope), the clock (`TimeProvider`), the GL and storage failure
  injection.
- **Manual end-to-end check.** The real host, with the Hangfire **server** running, was started against a fresh
  database:
  - FNOL with an auto-approved reserve → posted by a Hangfire worker within ~1 s;
  - `Idempotency-Key` replay;
  - dashboard 401 without credentials / 200 with Basic Auth;
  - the three recurring jobs visible;
  - Swagger served.
- **Not run.** The GitHub Actions workflow (it runs `dotnet test` on the solution, so it picks up the new project);
  Azure Blob storage (only the local provider was exercised).

## 11. Architectural decisions and deviations

- **Decisions applied:** P3-1…P3-7, the acknowledgement rules, the six new audit event types, link-policy and
  assign-handler roles (plan §10). Q-04 auto-assignment stays alongside the explicit endpoint.
- **Schema changes** (approved P3-3 and P3-7; migration `BackendApplication`):
  - the `IdempotencyRecords` table;
  - the `Claims.AssignedHandlerName` column.
- **The migration also contains `FK_LossEvents_Claims_ClaimId` CASCADE → NO ACTION.** That change was already in
  the committed entity configuration but missing from a migration; `migrations add` picked it up. Soft delete means
  claims are never hard-deleted, so it has no behavioural effect.
- **Fix: key generation.** The Phase 2 convention `HasDefaultValueSql("NEWSEQUENTIALID()")` implicitly marked every
  entity key "generated on add". EF then treated a new child with a domain-assigned id (a party, or a reserve
  transaction on an existing component) as an existing row: UPDATE of 0 rows, so every such request returned 409.
  - Fixed by `ValueGeneratedNever()`. The DB default stays; the DDL is unchanged (only the model snapshot changes).
  - Covered by API tests and a persistence regression test.
- **Fix: host start-up.** `<InvariantGlobalization>true</InvariantGlobalization>` (template default in the API
  project) made `Microsoft.Data.SqlClient` throw `CultureNotFoundException (en-us)` on the first connection. The real
  host could not start; the test host runs with full globalization, which hid it. Removed; found by the manual
  host start.
- **Retract/reject/approve** are one command (`DecideReserveTransactionCommand`) with a decision value, because they
  share loading, authorisation and the response. Each decision calls its own domain method.
- **The mock user store** (`Auth:MockUsers`) backs both login and `IUserDirectory`. It stands in for a real user
  directory (ARCHITECTURE.md §7).

## 12. Outstanding questions and limitations

- **`DisableConcurrentExecution` locks per method, not per argument.** Per-organisation SLA and recovery runs are
  therefore serialised across **all** organisations (up to a 300 s wait). This is correct, but throughput grows
  linearly with the number of tenants. The DB application lock is already per organisation, so the attribute could be
  dropped if this becomes a bottleneck.
- **External GL de-duplication.** A crash after the GL accepted an entry re-sends it with the same idempotency key.
  The simulated GL accepts it; a real GL must de-duplicate on the key.
- **Recovery delay.** A lost enqueue is repaired after 5–20 minutes (threshold + schedule), not immediately.
- **First policy link by any role.** This is an interpretation (no handler is usually assigned in Draft), documented
  in plan §10.
- **Out of scope:** risk objects can't be added after intake (P3-4 "don't implement now"); the frontend items of
  P3-3/P3-7.
- **Test environment.** The default LocalDB instance (`MSSQLLocalDB`) failed to start on the development machine
  (an orphaned `sqlservr` process). The suites ran on a separate LocalDB instance through the
  `ConnectionStrings__ClaimsDb` override, which CI also uses.
- **.NET 9** is past end of support (Q-36).
