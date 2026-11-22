# Claims Management System — Domain Analysis

> Requirements catalogue, workflows, business rules and the specification issue register behind
> [ARCHITECTURE.md](../ARCHITECTURE.md). The domain model, architecture, decisions and open questions live there.
>
> **Sources**
> - **[S]** `Claims_Module_Candidate_Specification.docx` v1.0 (May 2026). `§x.y` references point here.
> - **[T]** `Tech-assesment.docx`: §2.3 stack, §2.4 architecture, §3.1 scope, §3.5 Hangfire, §3.6 Blob storage, §3.7.4 frontend.
>
> Notation: **Q-nn** = specification issue with its resolution (✅ = decided by the stakeholder, otherwise the
> recommended default applies), **A-nn** = assumption, **D-nn** = architectural decision (see ARCHITECTURE.md §8).

## Contents

1. [Requirements](#1-requirements)
2. [Business domain summary](#2-business-domain-summary)
3. [Business workflows](#3-business-workflows)
4. [Business rules, constraints and invariants](#4-business-rules-constraints-and-invariants)
5. [Specification issues: ambiguities, gaps, inconsistencies](#5-specification-issues-ambiguities-gaps-inconsistencies)

---

## 1. Requirements

### 1.1 Functional requirements

| # | Area | Requirement | Source |
|---|------|-------------|--------|
| F-01 | FNOL intake | Create a claim in one transaction, including the loss event, parties, risk objects and an optional initial reserve. Returns 201 with the generated ClaimNumber. | §5, §10.1 |
| F-02 | Policy lookup | Search simulated policies by policy number or client name. Unknown-policy intake is allowed. | §5.2, §5.5, §10.3 |
| F-03 | Claim numbering | `CLM-{YYYY}-{0000000}`: unique per organisation, atomic, no gaps, never reused. | §5.3, BR-C-04 |
| F-04 | Intake validation | Critical issues block the transition and Warning issues don't. Validation runs on create and from an explicit "validate" call. | §5.4, §8 |
| F-05 | Claim lifecycle | Explicit state machine. An invalid transition returns 422 with the valid next statuses. Closing returns 422 with the blocking conditions. | §4, BR-ST-01..04 |
| F-06 | Parties | Add a party, or soft-remove one (`IsActive = false`). Removing the last Claimant is rejected. | §7.5, §10.1 |
| F-07 | Risk objects | Asset type + description, captured at intake. | §5.2, §9.4 |
| F-08 | Reserves | Open or adjust a reserve per component. Append-only transaction history; the balance is derived. | §6, §9.5–9.6 |
| F-09 | Reserve authority | Auto-approved up to $10k, Supervisor up to $100k, Manager above that. No self-approval. Approve, reject and retract flows. | §6.3–6.4, BR-R-02..04 |
| F-10 | Aggregate limit | Total reserves per claim are capped at $10M. Exceeding it raises a Warning and needs a Manager override flag before approval. | BR-R-05 |
| F-11 | GL posting simulation | A Hangfire job runs on approval. It is idempotent per key, writes `GL_POSTING_SIMULATED` and sets `PostingStatus = Posted`. When retries are exhausted it sets `Failed` and writes `GL_POSTING_FAILED`. | §6.5, §12.1, [T] §3.5 |
| F-12 | SLA monitoring | A recurring job every 15 minutes finds Draft/Open claims not updated for 48 hours and writes `SLA_BREACH_DETECTED` (deduplicated over 24 hours). | §12.2, [T] §3.5 |
| F-13 | Documents | Multipart upload to Blob storage or the local fallback. A 1-hour SAS URL is used for retrieval, so bytes never pass through the API. MIME allowlist, 50 MB limit. | §7.4, §13, [T] §3.6 |
| F-14 | Audit log | Append-only `ClaimAuditLog` covering the 16 event types. Writes go only through `IAuditLogService`. | §7.6, §14 |
| F-15 | Read APIs | Paginated, filterable claims list; claim detail; audit (reverse-chronological); reserves summary and history; reference data. | §10 |
| F-16 | Roles | handler, supervisor and manager, enforced in the backend (approval) and the frontend (UI gating). | §3 |

### 1.2 Non-functional requirements

| # | Concern | Requirement | Source |
|---|---------|-------------|--------|
| N-01 | Architecture | Clean Architecture with 5 projects: `ClaimsModule.Domain/Application/Infrastructure/Persistence/API`. | [T] §2.4 |
| N-02 | CQRS | MediatR. Every state change is a Command and every read is a Query. FluentValidation on commands. | [T] §2.4, §8 |
| N-03 | Consistency | Unit of Work coordinates persistence. Domain events are raised on significant transitions. | [T] §2.4 |
| N-04 | Concurrency | `ROWVERSION` on aggregate roots (Claims, ClaimReserveComponents). Atomic claim number counter. | §5.3, §15.1 |
| N-05 | Multi-tenancy | `OrganisationId NOT NULL` on every business table. One seeded org, with its id taken from configuration. | §15.1, §15.4 |
| N-06 | Data conventions | Sequential GUID PKs, `DECIMAL(19,4)` money, UTC `DATETIMEOFFSET(7)`, soft delete with a global filter, audit columns, Fluent API only. | §15 |
| N-07 | Idempotency | `Idempotency-Key` header on writes. GL job key `Reserve:{id}:Change:{seq}`. Duplicate-safe SLA job. | §10, §12 |
| N-08 | Audit integrity | No UPDATE/DELETE on the audit table. CorrelationId is propagated to every audit entry in a request. | §14.2 |
| N-09 | Security | JWT Bearer auth (mock issuer acceptable), role checks, filename sanitisation, MIME allowlist. | §3, §10, §13 |
| N-10 | Error contract | 422 with a `{type,title,status,errors{field:[msg]}}` body for every validation or business-rule failure. | §10.4 |
| N-11 | Operability | Migrations reproducible from scratch. Seed data via `HasData` or migration scripts, never startup code. Storage provider set by configuration. | §15.4, §13 |
| N-12 | Deployment | Azure App Service or Container Apps, SQL Server 2022 / Azure SQL, CI pipeline. | [T] §2.3 |

### 1.3 Mandated technology ([T] §2.3)

.NET 9 / C# 13, ASP.NET Core Web API, MediatR 12+, EF Core 9, FluentValidation, AutoMapper, Hangfire, SQL Server 2022, Azure Blob Storage. Frontend is Angular 18+ (out of scope for this backend foundation). See **D-14** for package-licensing pins and **Q-36** for the .NET 9 support status.

---

## 2. Business domain summary

The system records **claims**: formal requests for compensation after a **loss event**. A claim:

1. is opened through **FNOL intake**, optionally linked to a **policy** from the (simulated) policy system;
2. names the **parties** involved (at least one **Claimant** before it can go live) and the **risk objects** (damaged assets);
3. moves through a **lifecycle**, from Draft through Open, UnderInvestigation and PendingPayment to Closed, plus Reopened and Withdrawn;
4. carries a financial liability estimate, the **reserves**, split into **components** (Indemnity, Expense, ALAE, SubrogationRecoverable). Each change to a reserve is an immutable **transaction** that may need **approval** according to **authority thresholds**. Approved changes are **posted** to the General Ledger, which is simulated here.
5. collects supporting **documents** and keeps an immutable **audit trail** of everything that happens to it.

### 2.1 Ubiquitous language

| Term | Meaning in this model |
|------|----------------------|
| **Claim** | Central record. Identified to users by its **ClaimNumber**. Owns its loss event, parties, risk objects and validation issues. |
| **FNOL** | First Notice of Loss: the intake that creates a claim in **Draft**. |
| **Loss Event** | The incident (date, description, location, cause, estimated amount). There is exactly one per claim in this scope. |
| **Cause of Loss Code** | Reference code for the peril (e.g. `COL-FIRE`). It must be *active* to be used. |
| **Policy** | Contract with an effective period and coverage types. It belongs to the *Policy Administration* context and is simulated here. |
| **Claim Party** | A person or company involved in the claim, in a **role**: Claimant, Insured, ThirdParty, Witness or Attorney. |
| **Risk Object** | The damaged asset: Vehicle, Property, Person, Equipment or Other. |
| **Validation Issue** | A rule finding against the claim, with severity **Critical** (blocks the transition) or **Warning** (informational). |
| **Reserve Component** | A per-claim bucket of estimated cost of one type. Its **balance** is derived from its transactions. |
| **Reserve Transaction** | An immutable change to a component's reserve (the spec's "ReserveHistory" row). It has an approval status and a GL posting status. |
| **Authority Level** | The approval tier a transaction needs: Auto, Supervisor or Manager. |
| **Aggregate Reserve Limit** | The $10M cap on a claim's total approved reserves. A Manager **override** lifts it. |
| **GL Posting** | The simulated journal entry *DR Change in Outstanding Reserves / CR Outstanding Loss Reserves*. |
| **SLA Breach** | A Draft or Open claim that hasn't been touched for more than 48 hours. |
| **Audit Log Entry** | An immutable record of a business action on a claim. |

---

## 3. Business workflows

### 3.1 FNOL intake (§5)

```mermaid
sequenceDiagram
    actor U as Handler
    participant API
    participant H as CreateClaim handler
    participant P as Policy / Reference lookup
    participant C as Claim (aggregate)
    participant R as Reserving
    participant DB as Unit of Work
    U->>API: POST /api/claims (policy?, loss, parties, risk objects, initial reserve?)
    API->>H: CreateClaimCommand (FluentValidation: shape + field-level Critical rules)
    H->>P: load Policy (optional), verify CauseOfLossCode is active
    Note over H: any Critical rule fails (incl. no Claimant) → 422, nothing is created
    H->>DB: next ClaimNumber (atomic counter, same transaction)
    H->>C: Claim.Fnol(...)  → Draft, Warning issues recorded (no policy, loss date outside period, no risk objects)
    opt initial reserve supplied
        H->>R: submit initial transaction (policy must be linked: BR-C-06)
    end
    H->>DB: SaveChanges → domain events → audit entries (same transaction) → COMMIT
    DB-->>H: after commit: enqueue GL posting if auto-approved
    H-->>API: 201 {claimId, claimNumber, status: Draft, warnings[]}
```

The intake form has three steps, but that is a UX concern only (§5.2): the API takes everything in a single call. **Every Critical rule rejects the request with 422** (Q-01), so a newly created Draft carries Warnings only. The created claim is always **Draft**. Opening it is a separate transition.

### 3.2 Claim lifecycle (§4)

```mermaid
stateDiagram-v2
    [*] --> Draft : FNOL created
    Draft --> Open : no Critical issues and ≥1 active Claimant (if no handler is assigned, the acting user becomes the handler, Q-04)
    Open --> UnderInvestigation
    Open --> PendingPayment : ≥1 approved reserve
    Open --> Closed : closure conditions CC-01..04
    Open --> Withdrawn : withdrawal reason
    UnderInvestigation --> Open : manual revert
    UnderInvestigation --> PendingPayment : ≥1 approved reserve
    UnderInvestigation --> Closed : closure conditions
    UnderInvestigation --> Withdrawn : withdrawal reason
    PendingPayment --> Closed : closure conditions
    Closed --> Reopened : supervisor+ and reopen reason
    Reopened --> Open : automatic, immediately
    Withdrawn --> [*]
```

Closure conditions: **CC-01** no `PendingApproval` reserves; **CC-02** no unresolved Critical issues; **CC-03** at least one Claimant; **CC-04** any non-zero balance produces a warning, which needs explicit confirmation plus a justification.

### 3.3 Reserve management (§6)

```mermaid
stateDiagram-v2
    direction LR
    [*] --> AutoApproved : |delta| ≤ $10k (and aggregate limit not exceeded)
    [*] --> PendingApproval : > $10k, or aggregate limit would be exceeded
    PendingApproval --> Approved : approver with sufficient authority, not the submitter, override set if limit exceeded
    PendingApproval --> Rejected : approver + rejection reason
    PendingApproval --> Cancelled : submitter retracts
    AutoApproved --> [*]
    Approved --> [*]
    Rejected --> [*] : submitter may submit a NEW transaction
    Cancelled --> [*]
```

GL posting status of a transaction: `Pending → Posted | Failed`, or `Cancelled` when the transaction is rejected or retracted. Only `AutoApproved` and `Approved` transactions are posted and count towards the balance (**Q-11**).

**Reserve transaction semantics (Q-09, decided).** The request `amount` is always positive (this is where BR-R-01 applies). The stored `ReserveHistory.Amount` is a **signed delta**, and the balance is the sum of the effective deltas (§6.6, §9.6).

| `transactionType` | Request `amount` | Delta (Indemnity / Expense / ALAE) | Delta (SubrogationRecoverable, balance ≤ 0) | Rejected when |
|---|---|---|---|---|
| **Add** (also opens a new component) | required, > 0 | `+amount` | `−amount` | – |
| **Adjust** | required, > 0: the **new target balance** (magnitude) | `amount − balance` | `−amount − balance` | delta = 0 |
| **Reverse** | not allowed | `−balance` (zeroes the component) | `−balance` | balance already 0 |

The authority tier comes from `|delta|`, never from the running total (§6.3, Q-10). Because `amount > 0`, Adjust can't target zero; zeroing a component is what Reverse is for. The current balance used for these calculations is the effective balance (approved + auto-approved) at submission time; see R-01 for pending transactions.

### 3.4 GL posting simulation (§6.5, §12.1)

1. The transaction becomes effective (auto-approved or approved), the transaction **commits**, and then `PostGLReserveChangeJob(reserveTransactionId, claimId, idempotencyKey)` is enqueued.
2. The job loads the reserve component. If the transaction is already `Posted`, it does nothing. Otherwise the component marks it posted (setting `PostingJobId`), which raises the `GL_POSTING_SIMULATED` audit entry in the same DB transaction.
3. If the job throws, Hangfire's automatic retries take over. When they are exhausted, a failure filter sets `PostingStatus = Failed` and writes `GL_POSTING_FAILED`.

Idempotency is guaranteed by the status check plus `ROWVERSION` on the component. If two concurrent runs happen, one fails with a concurrency conflict, and on retry it sees `Posted` and does nothing.

### 3.5 SLA monitoring (§12.2)

Every 15 minutes the job selects claims where `Status IN (Draft, Open) AND UpdatedAt < now − 48h` and has had no `SLA_BREACH_DETECTED` entry in the last 24 hours, then writes one audit entry per claim. **The claim status is not changed, and nothing SLA-related is stored on the claim** (**Q-20**, decided). The job doesn't modify the claim row, so it doesn't reset its own clock.

For the dashboard, the claim list and detail DTOs expose a **read-only computed `isSlaBreached`** flag, evaluated at query time with the same predicate (`Status ∈ {Draft, Open}` and `UpdatedAt` (or `CreatedAt` if never updated) older than 48 hours).

### 3.6 Documents (§13)

Upload: validate the MIME type and the 50 MB size, sanitise the filename, store the file through `IStorageService` (Blob or the local fallback), persist the `ClaimDocument` metadata, and audit `DOCUMENT_UPLOADED`. The document list returns a fresh 1-hour SAS URL for each document.

---

## 4. Business rules, constraints and invariants

"Enforced by" names the model element that will own the rule once domain behaviour is implemented (see ARCHITECTURE.md §3–§4 and §9). Names such as `ClaimRules`, `ReserveAuthority` and the domain services are planned and not yet in the code.

| Rule | Statement (condensed) | Kind | Enforced by |
|------|----------------------|------|-------------|
| BR-C-01 | Loss date not in the future | Critical | Command validator plus `LossEvent` invariant |
| BR-C-02 | Loss date within policy period, else Warning | Warning | `ClaimValidator` (domain service) |
| BR-C-03 / BR-P-01 / BR-ST-02b / CC-03 | At least one active Claimant: required at intake (Q-01) and kept by the "last claimant" rule, re-checked before Open and Closed | Critical / transition guard | Command validator + `Claim` |
| BR-C-04 | Atomic, gap-free, per-org claim number in the given format | Invariant + infrastructure | `ClaimNumber` VO + `IClaimNumberGenerator` |
| BR-C-05 | Cause of loss code exists and is active | Critical | Command validator plus `ClaimValidator` |
| BR-C-06 | No policy means a Warning, and reserves are blocked | Warning / precondition | `ClaimValidator`; `ReservingService` |
| BR-C-07 | Loss description at least 20 characters | Critical | Command validator plus `LossEvent` invariant |
| BR-R-01 | Request amount > 0 (Add, Adjust); signed delta derived per §3.3; Indemnity/Expense/ALAE balance ≥ 0, Subrogation balance ≤ 0 | Invariant | Command validator + `ReserveComponent` |
| BR-R-02 | Authority tiers 10k / 100k / >100k | Policy | `AuthorityLevel` VO / `ReservingService` |
| BR-R-03 | No self-approval | Invariant | `ReserveComponent.Approve` |
| BR-R-04 | Rejected stays in history; re-submission creates a new transaction | Invariant | `ReserveComponent` (append-only) |
| BR-R-05 | Claim total of $10M or less unless the Manager override is set | Cross-aggregate invariant | `ReservingService` + `Claim.ReserveLimitOverride` |
| BR-R-06 | GL posting idempotent per key | Invariant | `ReserveComponent.MarkPosted` + job |
| §6.4 rule | Pending transactions are immutable; changing one means retract then resubmit | Invariant | `ReserveTransaction` |
| §6.6 | Reserve history is append-only; balance = Σ effective transactions | Invariant | `ReserveComponent` |
| BR-ST-01 | Only the transitions in §4.2 are allowed; 422 lists the valid ones | Invariant | `ClaimStatusTransitions` (inside `Claim`) |
| BR-ST-03 / CC-01..04 | Closure conditions | Transition guard | `Claim.Close` with `ReservePosition` VO |
| BR-ST-04 | Reopen needs Supervisor or higher plus a reason, then goes straight to Open | Transition guard | `Claim.Reopen` |
| §4.2 | Open → PendingPayment needs at least one approved reserve | Transition guard | `Claim` with `ReservePosition` |
| §10.1 | Removing the last active Claimant returns 422 | Invariant | `Claim.RemoveParty` |
| BR-D-01..03 | Blob path, filename sanitisation, SAS 1h, provider fallback | Invariant + infrastructure | `ClaimDocument` + `IStorageService` |
| §13 | MIME allowlist, 50 MB | Validation | Command validator + `ClaimDocument` |
| BR-A-01/02 | Audit is append-only; every significant action is audited | Integrity | `IAuditLogService` + DB / interceptor guard |
| §15 | Tenant, soft delete, audit columns, money precision, row versions | Persistence convention | Persistence layer |

---

## 5. Specification issues: ambiguities, gaps, inconsistencies

Each item has an id that ARCHITECTURE.md §10 refers back to. Items are grouped by how much they affect the model.

### 5.1 High impact (they shape the model or the API contract)

| Id | Issue | Evidence | Recommended default |
|----|-------|----------|---------------------|
| **Q-01** | **Are Critical issues at intake rejected (422) or recorded on a Draft claim?** §5.4 says a future loss date leaves the claim in Draft (so it gets created). §8 says these rules are FluentValidation validators on commands, which reject the request, and §10.4 shows a 422 for exactly these fields. An unknown cause code also can't be persisted because of the FK (§9.2). | §5.4 vs §8, §10.4, §9.2 | ✅ **Decided: reject all Critical.** Every Critical rule (BR-C-01, -03, -05, -07, reserve amount and component) rejects the create request with 422. Warnings are recorded as validation issues on the Draft claim and returned in the 201 response. The rules are re-evaluated before Draft→Open, so a Critical issue can still appear later (for example, a cause code deactivated after intake), and CC-02 stays meaningful. |
| **Q-02** | **Do Warnings block Draft→Open?** BR-C-02 says the warning "must be cleared or acknowledged before transitioning to Open". §5.4 says Warnings don't block. | BR-C-02 vs §5.4, BR-ST-02 | Warnings **never block**. "Acknowledged" means the confirmation dialog at submission (§11.2). |
| **Q-03** | **Waiving Critical issues:** §4.2 says "(or all waived)", but nothing says who waives, how, or through which endpoint. | §4.2 | Not supported in this phase. Validation issues are value objects that can be promoted to entities with a `Waived` state later. |
| **Q-04** | **Handler assignment.** §4.1 makes "handler set" an entry condition of Open, but §4.2 doesn't, and there is no endpoint to assign a handler. | §4.1 vs §4.2, §10.1 | ✅ **Decided: auto-assign on open.** If `AssignedHandlerId` is null at Draft→Open, the acting user becomes the assigned handler, recorded in the `STATUS_CHANGED` audit entry. No separate assign-handler use case for now. |
| **Q-09** | **Reserve amount semantics.** Is `amount` a *delta* or a *new balance*? BR-R-01 says amount > 0, but ReserveHistory.Amount allows negatives (decreases), and §6.1 says reserves are "adjusted throughout". `TransactionType` Add/Adjust/Reverse isn't defined. | §6, §9.6, §10.2, BR-R-01 | ✅ **Decided.** The request `amount` is always positive. **Add** means balance += amount (it also opens a component). **Adjust** means amount is the new target balance, and delta = target − balance (rejected if 0). **Reverse** has no amount, and delta = −balance. SubrogationRecoverable mirrors the sign (balance ≤ 0). The stored amount is the signed delta. The full table is in §3.3. |
| **Q-11** | **Balance basis:** is it the sum of "posted/approved" transactions, i.e. approved only, or posted only? | §6.6, §9.5 | ✅ **Decided:** balance = Σ of the approved deltas (`AutoApproved` + `Approved`). GL posting doesn't affect the balance. |
| **Q-12** | **PreviousBalance/NewBalance on pending transactions.** Pending transactions can be approved out of order, so values captured at submission would be wrong. | §9.6 | Set them when the transaction **becomes effective** (auto-approval or approval). They stay null while pending. |
| **Q-13** | **$10M aggregate: gross or net?** SubrogationRecoverable is negative. Does pending count? | BR-R-05 | Algebraic (net) sum of effective transactions across components, plus the new transaction. Other pending transactions are not counted. |
| **Q-14** | **Manager override flag:** no endpoint, no audit event type, and no lifetime (permanent or one-off) is defined. | §3, BR-R-05 | `Claim.GrantReserveLimitOverride(manager)` is a permanent flag on the claim. The endpoint and audit event type come in a later phase. |
| **Q-15** | **Transactions over $10M.** §3 caps Manager authority at $10M, while §6.3 has no upper bound. | §3 vs §6.3 | Apply the §3 limit: a Manager may approve up to $10M per transaction. Larger transactions can be submitted but nobody can approve them, so they can only be rejected or retracted. |
| **Q-16** | **Which claim statuses allow reserve activity?** Not specified, but an initial reserve is allowed at intake, when the claim is Draft. | §5.2, §6 | Draft, Open, UnderInvestigation and PendingPayment. Not Closed or Withdrawn. |
| **Q-17** | **Initial reserve at FNOL with no policy linked** conflicts with BR-C-06 (reserves blocked until a policy is linked). | §5.2 vs BR-C-06 | Reject the whole create request with 422, keeping it a single transaction. The frontend hides the initial reserve when "Unknown Policy" is toggled. |
| **Q-20** | **SLA job effect.** [T] §3.5 says "flags them with a **SlaBreached status**". [S] §12.2 says "**Do not change claim status**", and SlaBreached isn't in the status list. | [T] §3.5 vs [S] §12.2, §4.1 | ✅ **Decided:** follow [S]. The job writes only `SLA_BREACH_DETECTED`, at most once per claim per 24 hours. The dashboard gets a read-only **computed** `isSlaBreached` in the query DTOs; it is never stored and never a status. |

### 5.2 Medium impact

| Id | Issue | Recommended default |
|----|-------|---------------------|
| **Q-05** | Who may perform status transitions? §3 gives "manage claim status transitions" to the Supervisor, but §4.2 says "Handler transitions". | Every role may transition, except Reopen, which needs Supervisor or higher (Manager inherits it). The more specific §4.2 and BR-ST-04 win. |
| **Q-06** | Reopened → Open happens "immediately", so the amber *Reopened* badge (§11.1) can never be seen. | Follow the spec: two transitions in one operation, both audited (`CLAIM_REOPENED` and `STATUS_CHANGED`). |
| **Q-07** | Reason **codes** are required for withdraw, reopen and close, but no code lists exist. | A required, non-empty free-text reason (max 500 characters). |
| **Q-08** | CC-04 says the user must "explicitly confirm closure with open reserves", but the request body is only `{targetStatus, reason?}`. | Add an optional `acknowledgeOpenReserves: bool`. `reason` doubles as the justification and is required when acknowledging. |
| **Q-10** | Authority tier for **decreases** and negative SubrogationRecoverable amounts. | ✅ **Decided:** the tier comes from `|delta|` of the individual transaction, never from the running total. |
| **Q-18** | BR-C-06 implies a policy can be linked after intake, but there is no endpoint. | `Claim.LinkPolicy(...)` exists in the domain; the endpoint comes in a later phase. |
| **Q-19** | Missing endpoints for behaviour the spec describes: explicit **validate** (§5.4), editing **notes** (§11.3), adding risk objects after intake, **GL retry** for Failed (§11.3), assign handler (Q-04), link policy (Q-18), override (Q-14). | The domain supports them; endpoints are added in a later phase (ARCHITECTURE.md §9). |
| **Q-21** | Which activities count as "updated" for the SLA (`Claims.UpdatedAt`)? Children, reserves and documents live in other rows or aggregates. | Any change in the Claim aggregate, plus reserve and document activity, touches the claim (`Claim.RecordActivity()`). This also gives cross-aggregate concurrency protection (D-07). |
| **Q-28** | Can parties or documents change on Closed or Withdrawn claims? | ✅ **Decided:** party, risk-object and policy changes and reserve activity are blocked in Closed/Withdrawn. Document uploads are still allowed. |
| **Q-29** | Withdrawing a claim with `PendingApproval` reserves isn't covered. | Apply CC-01 to Withdraw too (pending reserves must be resolved first). |
| **Q-31** | Blob path `{org}/{claim}/{filename}` overwrites when two files share a name. | `{org}/{claim}/{documentId}/{sanitisedFilename}`, which keeps the spec's prefix and adds uniqueness. |
| **Q-33** | Who issues the JWTs? The frontend uses a mock auth service, but the backend must validate a Bearer token. | ✅ **Decided:** `POST /api/auth/mock-login`, enabled by the config flag `Auth:MockLoginEnabled` (not tied to the Development environment, because the deployed Azure app needs it for reviewer test accounts). The signing key comes from configuration or Key Vault, tokens are short-lived, and the backend does real JWT validation (ARCHITECTURE.md §9). |
| **Q-40** | Does **reject** need the same authority as approve? Can a submitter reject their own transaction? | Reject needs the same authority tier. A submitter who wants to cancel should use **retract** instead of rejecting their own transaction. |

### 5.3 Low impact / clarifications

| Id | Issue | Recommended default |
|----|-------|---------------------|
| Q-22 | Loss date (`DATETIMEOFFSET`) compared against policy dates (`DATE`): in which time zone? | Compare the calendar date of the loss in its recorded offset; both bounds inclusive. |
| Q-23 | Does the claim sequence reset every year, and which year counts? | One counter per organisation per calendar year (UTC year of FNOL creation). |
| Q-24 | `Claims.ReportedDate` vs `LossEvents.ReportDate` | Both are set to the server time of FNOL creation (no user input in §5.2). |
| Q-25 | `Severity` (Catastrophic/Critical/Standard/Minor): who sets it, and when? | Nullable; no use case in this phase. |
| Q-26 | Is `IsPrimary` on risk objects unique? | At most one primary risk object per claim. |
| Q-27 | Name rules per `PartyType` | Person requires FirstName and LastName; Company requires CompanyName. |
| Q-30 | When does a reserve component become `Closed`? | Not driven in this phase; components stay `Active`. |
| Q-32 | The local storage fallback must "return a local URL", while bytes "must NOT be proxied". | Dev only: a static-file endpoint with a time-limited signed token that imitates SAS. |
| Q-34 | Does reference data have `OrganisationId`? | Cause-of-loss codes are global reference data. Policies are tenant-scoped. |
| Q-35 | On close, `STATUS_CHANGED` **and** `CLAIM_CLOSED`? | Both. The generic and the specific event serve different consumers. |
| Q-39 | `Idempotency-Key` header for all writes: no storage contract given. | Feature phase: an `IdempotencyRecords` table and a MediatR behaviour. Not part of the foundation. |
| Q-41 | Does "approved reserve" (PendingPayment guard) include `AutoApproved`? | Yes. |
| Q-42 | Draft claims can't be withdrawn, closed or deleted, so abandoned drafts trigger SLA forever. | Follow the spec; raise it with the business. |
| Q-43 | The SLA scope excludes UnderInvestigation, PendingPayment and Reopened. | Follow the spec literally. |
| Q-44 | One reserve component per type per claim? | Yes: unique `(ClaimId, Component)`. |
| Q-45 | Does `ReserveId` in the idempotency key mean the component or the transaction? | The component, because `ChangeSequence` is per component. That gives `Reserve:{ReserveComponentId}:Change:{ChangeSequence}`. |
| Q-46 | §6.6 says "you do not UPDATE a reserve record", yet `ApprovalStatus` and `PostingStatus` on history rows must change. | Monetary facts (amount, sequence, submitter) are immutable. Workflow fields (approval, posting) are the only mutable columns, and they change only through aggregate methods. |
| **Q-36** | **.NET 9 (STS) reached end of support on 10 Nov 2026**, but [T] mandates it. | ✅ **Decided:** .NET 9 / EF Core 9 as mandated. Moving to .NET 10 LTS later only means bumping the target framework. |
| **Q-38** | `Tech-assesment.docx` contains only §2.3, 2.4, 3.1, 3.5, 3.6 and 3.7.4. | ✅ **Confirmed:** that excerpt plus [S] are the complete requirements. |
