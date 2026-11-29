# Claims Management System — Architecture

> **Phases 1–4: domain analysis, backend architecture, database and persistence layer, backend application, Angular
> frontend.**
>
> | Layer | Current state |
> |---|---|
> | Domain | Implemented (Phase 3): aggregate behaviour, state machine, rule catalogues, `ClaimValidator`, `ReservingService`. |
> | Application | Implemented (Phase 3): commands, queries, validators, DTOs, audit-trail and GL-trigger event handlers. See [BACKEND_IMPLEMENTATION.md](BACKEND_IMPLEMENTATION.md). |
> | Persistence | Implemented in Phase 2 ([DATABASE_DESIGN.md](DATABASE_DESIGN.md)); query services and the idempotency store added in Phase 3. |
> | Infrastructure | Hangfire jobs and scheduler, Azure Blob and local storage, simulated GL (Phase 3). |
> | API | Controllers, JWT + mock login, role policies, error mapping, correlation ids, `Idempotency-Key`, Hangfire dashboard (Phase 3); configuration-driven CORS and the authority-thresholds endpoint (Phase 4). |
> | Web (`src/ClaimsModule.Web`) | Angular 22 SPA (Phase 4). See [FRONTEND_IMPLEMENTATION.md](FRONTEND_IMPLEMENTATION.md). |
>
> The requirements catalogue, business rules and the full specification issue register (Q-01…Q-46) are in
> [docs/domain-analysis.md](docs/domain-analysis.md).
>
> Sources: **[S]** *Claims Module Candidate Specification* v1.0, **[T]** *Tech assessment* (stack and project layout).

## 1. Domain Overview

A **claim** is a formal request for compensation after a **loss event**. This backend covers one vertical slice of a
claims system:

- **FNOL intake.** A claim is recorded from a reported loss, optionally linked to a policy in a simulated policy
  system, with its parties and damaged assets.
- **Claim lifecycle.** An explicit state machine from Draft to Closed, plus Reopened and Withdrawn.
- **Reserves.** Financial estimates per cost component, held as an append-only transaction history, with three-tier
  approval authority and a $10M aggregate limit per claim.
- **GL posting simulation.** Approved reserve changes are posted by a background job.
- **Documents.** Stored in Blob storage, retrieved through short-lived SAS URLs.
- **Audit and SLA.** An immutable audit trail of business actions, and a recurring job that flags stale claims.

Out of scope per [S] §2: payments, coverage evaluation, subrogation, litigation, fraud, reinsurance and bulk
operations.

```mermaid
stateDiagram-v2
    [*] --> Draft : FNOL
    Draft --> Open : no Critical issues, ≥1 Claimant
    Open --> UnderInvestigation
    UnderInvestigation --> Open
    Open --> PendingPayment : ≥1 approved reserve
    UnderInvestigation --> PendingPayment : ≥1 approved reserve
    Open --> Closed : CC-01..04
    UnderInvestigation --> Closed : CC-01..04
    PendingPayment --> Closed : CC-01..04
    Open --> Withdrawn : reason
    UnderInvestigation --> Withdrawn : reason
    Closed --> Reopened : Supervisor+, reason
    Reopened --> Open : immediately
```

## 2. Core Business Concepts

| Concept | Responsibility | Model element |
|---|---|---|
| Claim | Central record identified by `CLM-YYYY-NNNNNNN`. Drives the lifecycle. | `Claim` (aggregate root) |
| Loss Event | Date, description, location, cause and estimated amount of the incident (1:1 with the claim). | `LossEvent` |
| Claim Party | Claimant, Insured, ThirdParty, Witness or Attorney (person or company). At least one active Claimant. | `ClaimParty` |
| Risk Object | Damaged asset (Vehicle, Property, Person, Equipment, Other). At most one primary. | `ClaimRiskObject` |
| Validation Issue | Critical (blocks transitions) or Warning finding against a claim. | `ValidationIssue` |
| Reserve Component | Per-claim bucket of estimated cost (Indemnity, Expense, ALAE, SubrogationRecoverable). | `ReserveComponent` (aggregate root) |
| Reserve Transaction | Immutable change to a component, with approval and GL posting state. | `ReserveTransaction` |
| Authority Level | Approval tier by \|delta\|: Auto ≤ $10k, Supervisor ≤ $100k, Manager above that. | `AuthorityLevel`, `ReserveAuthority` |
| Policy | Contract with an effective period. Owned by the simulated Policy Administration context. | `Policy` (read-only aggregate) |
| Cause of Loss Code | Peril reference data (e.g. `COL-FIRE`). Must be active. | `CauseOfLossCode` |
| Claim Document | Metadata of an uploaded file. Bytes live in blob storage. | `ClaimDocument` (aggregate root) |
| Audit Log Entry | Immutable record of a business action. | `AuditLogEntry` |

## 3. Aggregate Design

The invariants below are the responsibilities each aggregate takes on when its behaviour is implemented (§9).

| Aggregate root | Contains | Consistency boundary / invariants |
|---|---|---|
| **Claim** | `LossEvent`, `ClaimParty`*, `ClaimRiskObject`*, `ValidationIssue`* | State machine (BR-ST-01). Draft→Open needs no Critical issue and an active Claimant, and auto-assigns the acting user as handler. Closure conditions CC-01..04. Reopen needs Supervisor+ and a reason. The last active Claimant can't be removed. On Closed/Withdrawn claims, party, risk-object and policy changes and reserve activity are rejected; documents may still be uploaded. Only a Manager sets the aggregate-limit override. |
| **ReserveComponent** | `ReserveTransaction`* | One per (claim, type). History is append-only and `ChangeSequence` is monotonic. Balance = Σ effective deltas. Indemnity/Expense/ALAE balances ≥ 0 and the SubrogationRecoverable balance ≤ 0. Pending transactions are immutable. No self-approval. Approver authority must cover \|delta\|. Only the submitter can retract. GL posting is idempotent. |
| **ClaimDocument** | – | MIME allowlist, size ≤ 50 MB, sanitised file name, blob path `{org}/{claim}/{document}/{file}`. |
| **Policy** *(Policy Administration)* | – | Read-only here. `PolicyPeriod` covers the loss date, both bounds inclusive. |
| **CauseOfLossCode** *(Reference Data)* | – | Read-only here. |
| **AuditLogEntry** *(Audit Trail)* | – | Immutable. Created only through `IAuditLogService`, so it has no repository. |

**How aggregates interact**

- They reference each other **by identity only** (`ClaimId`, `PolicyId`, cause `Code`), never through navigation properties.
- Rules that span aggregates go through **domain services**, and their results are saved in **one unit of work**:
  - `ReservingService` reads the Claim (status, linked policy, override flag) plus every component of the claim, for BR-C-06 and the BR-R-05 $10M limit.
  - Claim transitions that depend on reserves receive a `ReservePosition` snapshot built from the claim's components.
- Reserve and document operations will call `Claim.RecordActivity()`. That bumps the claim's version, so a reserve approved while the claim is being closed collides as an optimistic-concurrency conflict (D-07), and the SLA "last updated" stays meaningful.

**Domain services (planned; pure behaviour, so not present as skeletons)**

| Service | Why it is not on an aggregate | Responsibility |
|---|---|---|
| `ReservingService` | Its rules span the Claim and all of the claim's ReserveComponents. | `Submit`, `Approve`, `Reject` and `Retract` a reserve transaction. Checks claim status and linked policy (BR-C-06, Q-16), works out the authority tier, and enforces the $10M aggregate limit and Manager override (BR-R-05). Records activity on the claim. |
| `ClaimValidator` | It needs facts from other contexts (Policy period, cause-of-loss reference data). | `Evaluate(claim, policy, causeOfLoss, now)` returns the validation issues (BR-C-01..07, no risk objects) for the claim to record. |

The claim state machine, authority thresholds and rule-message catalogue are domain logic too. They will live inside the aggregates and value objects (§9).

```mermaid
classDiagram
    direction LR
    class Claim { <<AggregateRoot>> }
    class LossEvent { <<Entity>> }
    class ClaimParty { <<Entity>> }
    class ClaimRiskObject { <<Entity>> }
    class ValidationIssue { <<ValueObject>> }
    class ReserveComponent { <<AggregateRoot>> }
    class ReserveTransaction { <<Entity>> }
    class ClaimDocument { <<AggregateRoot>> }
    class Policy { <<AggregateRoot · Policy ctx>> }
    class CauseOfLossCode { <<AggregateRoot · Reference>> }
    class AuditLogEntry { <<Immutable · Audit>> }
    Claim "1" *-- "1" LossEvent
    Claim "1" *-- "0..*" ClaimParty
    Claim "1" *-- "0..*" ClaimRiskObject
    Claim "1" *-- "0..*" ValidationIssue
    ReserveComponent "1" *-- "1..*" ReserveTransaction
    ReserveComponent ..> Claim : ClaimId
    ClaimDocument ..> Claim : ClaimId
    AuditLogEntry ..> Claim : ClaimId
    Claim ..> Policy : PolicyId + PolicyReference snapshot
    LossEvent ..> CauseOfLossCode : Code
```

## 4. Entities and Value Objects

The types exist now with their state only; the validation listed here is implemented together with the behaviour.

| Element | Kind | Reasoning and validation |
|---|---|---|
| `LossEvent` | Entity (in Claim) | Has its own identity ([S] §9.2) and is reachable only through the claim. Validates: loss date not in the future (BR-C-01), description ≥ 20 characters (BR-C-07), cause code present, field lengths. |
| `ClaimParty` | Entity (in Claim) | Addressed by id (`DELETE …/parties/{id}`) and has state (`IsActive`, soft removal). |
| `ClaimRiskObject` | Entity (in Claim) | Individually referenceable and carries the primary flag. Description is required (≤ 500 characters). |
| `ReserveTransaction` | Entity (in ReserveComponent) | Referenced by approve/reject/retract, the GL job and the audit log. Monetary facts are immutable; only the approval and posting workflow fields change. |
| `ValidationIssue` | Value object | Identified entirely by (rule code, field), with no lifecycle of its own. The set is replaced on each re-evaluation. |
| `ClaimNumber` | Value object | Format `CLM-YYYY-NNNNNNN`, sequence 1…9,999,999. Parse and format. |
| `Money` | Value object | `decimal` with at most 4 decimal places and the DECIMAL(19,4) range. Implicit USD (A-02). |
| `PolicyReference` | Value object | Snapshot of policy id, number and client name taken at link time. This is the anti-corruption boundary with Policy Administration. |
| `PolicyPeriod` | Value object | Effective date ≤ expiration date. `Covers(lossDate)` compares calendar dates, inclusive (Q-22). |
| `PartyName`, `ContactDetails` | Value objects | A Person needs first and last name; a Company needs a company name (Q-27). Email format, length limits. |
| `Actor` | Value object | User id + role. Passed to domain methods whose rules depend on who acts. |
| `ReservePosition` | Value object | Claim-wide reserve snapshot (pending?, approved?, non-zero balance?, net total) used by the claim's transition guards. |
| `GlIdempotencyKey` | Value object | `Reserve:{componentId}:Change:{sequence}` (BR-R-06). |
| Enumerations | Value types | `ClaimStatus`, `PartyRole`, `AssetType`, `ReserveComponentType`, `ReserveTransactionType`, `ApprovalStatus`, `PostingStatus`, `AuthorityLevel`, `UserRole`, and others. |

Reserve transaction semantics (decision Q-09). The request amount is always positive:

| Type | Delta (Indemnity / Expense / ALAE) | Delta (SubrogationRecoverable) |
|---|---|---|
| **Add** | `+amount` | `−amount` |
| **Adjust** (amount is the target) | `amount − balance` | `−amount − balance` |
| **Reverse** (no amount) | `−balance` | `−balance` |

## 5. Domain Events

All events are immutable records deriving from `ClaimDomainEvent` (`ClaimId`, `OrganisationId`, `ActorUserId`,
`OccurredAt`, `EventId`).

| Event | Raised by | Trigger | Consumer (planned) |
|---|---|---|---|
| `ClaimCreated` | Claim | `Claim.Fnol` | Audit `CLAIM_CREATED` |
| `ClaimStatusChanged` | Claim | Any transition (Reopen raises two) | Audit `STATUS_CHANGED` |
| `ClaimClosed` / `ClaimReopened` | Claim | `Close` / `Reopen` | Audit `CLAIM_CLOSED` / `CLAIM_REOPENED` |
| `ClaimPartyAdded` / `ClaimPartyRemoved` | Claim | `AddParty` / `RemoveParty` | Audit `PARTY_ADDED` / `PARTY_REMOVED` |
| `ValidationIssueRaised` | Claim | A new issue appears on evaluation | Audit `VALIDATION_ISSUE_ADDED` |
| `ReserveTransactionSubmitted` | ReserveComponent | Any submission | Audit `RESERVE_CREATED` |
| `ReserveTransactionAutoApproved` | ReserveComponent | Submission within auto authority | Audit `RESERVE_AUTO_APPROVED`; **GL posting** |
| `ReserveTransactionApproved` | ReserveComponent | `Approve` | Audit `RESERVE_APPROVED`; **GL posting** |
| `ReserveTransactionRejected` / `…Retracted` | ReserveComponent | `Reject` / `Retract` | Audit `RESERVE_REJECTED` / `RESERVE_RETRACTED` |
| `ReserveTransactionPosted` / `…PostingFailed` | ReserveComponent | GL job outcome | Audit `GL_POSTING_SIMULATED` / `GL_POSTING_FAILED` |
| `ClaimDocumentUploaded` | ClaimDocument | `ClaimDocument.Upload` | Audit `DOCUMENT_UPLOADED` |

**Domain events vs integration events**

- **Domain events** are in-process. The Unit of Work dispatches them **before commit** as `DomainEventNotification<T>`, so audit entries commit atomically with the change they describe.
- **Integration events** cross a context boundary and are published **after commit** as `CommittedDomainEventNotification<T>`. The only one in scope is *ReserveChangeApproved*: any `IReserveTransactionBecameEffective` event enqueues the simulated General Ledger posting job.
- `SLA_BREACH_DETECTED` is not a domain event. It is an observation by a scheduled job, which changes no aggregate state (Q-20).

## 6. Bounded Contexts

| Context | Type | Responsibility | Code |
|---|---|---|---|
| **Claims Management** | Core | Intake, lifecycle, parties, validation, **reserving** (shares the claim language; its rules depend on claim state). | `Domain.Claims`, `Domain.Reserves`, `Domain.Documents` |
| Policy Administration | Upstream, simulated | Policies and coverage periods. Read-only for Claims. | `Domain.Policies` |
| Reference Data | Generic | Cause-of-loss codes. Claim statuses come from the state machine. | `Domain.ReferenceData` |
| General Ledger | Downstream, simulated | Receives reserve movements as journal entries. | Hangfire job (planned) |
| Audit Trail | Supporting | Immutable per-claim log fed by domain events. | `Domain.Auditing`, `IAuditLogService` |
| Document Storage | Generic | Binary storage and SAS URLs. | `IStorageService` |
| Identity & Access | Generic, mocked | User, role and organisation (tenant). | `ICurrentUser` |

```mermaid
flowchart LR
    subgraph CM["Claims Management (core)"]
        INT["Intake & Lifecycle"]
        RES["Reserving"]
        DOC["Documents"]
    end
    POL["Policy Administration<br/>(simulated)"] -- "lookup → PolicyReference (ACL)" --> INT
    REF["Reference Data"] -- "cause-of-loss lookup" --> INT
    RES -- "after commit: ReserveChangeApproved" --> GL["General Ledger<br/>(simulated job)"]
    DOC -- "IStorageService" --> STO["Blob / local storage"]
    CM -- "domain events (in transaction)" --> AUD["Audit Trail"]
    IAM["Identity & Access"] -. "ICurrentUser" .-> CM
```

Everything is one deployable modular monolith; contexts are namespaces plus explicit contracts (D-01).

## 7. Backend Architecture

```mermaid
flowchart TD
    API["ClaimsModule.API<br/>composition root, controllers, middleware"] --> APP
    API --> INF
    API --> PER
    INF["ClaimsModule.Infrastructure<br/>storage, Hangfire, integrations"] --> APP
    PER["ClaimsModule.Persistence<br/>EF Core, Unit of Work, repositories"] --> APP
    APP["ClaimsModule.Application<br/>commands, queries, ports, behaviours"] --> DOM["ClaimsModule.Domain<br/>model, events, domain services, repository interfaces"]
```

| Project | References | Responsibility | Current content |
|---|---|---|---|
| `ClaimsModule.Domain` | none, and no packages | Aggregates, entities, value objects, domain events, domain services, repository interfaces. | Full behaviour (Phase 3) |
| `ClaimsModule.Application` | Domain | Use cases (MediatR commands/queries), validators, DTOs, mapping profiles. Ports implemented by outer layers. | 19 commands, 9 queries, event handlers, behaviours |
| `ClaimsModule.Persistence` | Application | EF Core DbContext + Unit of Work, configurations, migrations, seed data, repositories, query services. | DbContext/UoW, 2 migrations, 5 repositories, query services, audit log, claim-number generator, idempotency store |
| `ClaimsModule.Infrastructure` | Application | Azure Blob and local storage, Hangfire jobs and GL scheduler, other external services. | 5 job classes, scheduler, storage providers, simulated GL, job context |
| `ClaimsModule.API` | Application, Infrastructure, Persistence | Controllers, request/response contracts, auth, error mapping, DI composition. | 8 controllers, JWT/mock login, idempotency filter, dashboard |
| `tests/ClaimsModule.Domain.UnitTests` | Domain | Domain behaviour. | 67 tests |
| `tests/ClaimsModule.ArchitectureTests` | API (whole graph) | Enforces the dependency rules in this section. | 23 tests |
| `tests/ClaimsModule.Persistence.IntegrationTests` | Persistence, Infrastructure | Schema, mappings, constraints, tenancy, concurrency, counter, audit log, on a throwaway SQL Server database. | 66 tests |
| `tests/ClaimsModule.Api.IntegrationTests` | API | Handlers, API and Hangfire jobs end to end on the real host and a throwaway SQL Server database. | 57 tests |
| `src/ClaimsModule.Web` (npm, outside the .sln) | API over HTTP only | Angular SPA: claims list, FNOL intake, claim detail. | 86 Vitest tests, 6 Playwright E2E scenarios |

**Namespaces** follow `ClaimsModule.<Layer>.<Feature>[.<Sub>]`:

- **Domain features:** `Claims`, `Reserves`, `Documents`, `Policies`, `ReferenceData`, `Auditing`. `Common` holds the building blocks and `Shared` holds `Money` and `Actor`. Events live in `.Events` and domain services in `.Services`.
- **Application features** are vertical slices: `<Feature>/Commands/<UseCase>/` and `<Feature>/Queries/<UseCase>/` hold the request, its validator and its handler (e.g. `Claims/Commands/CreateClaim/{CreateClaimCommand, CreateClaimCommandValidator, CreateClaimCommandHandler}`); `<Feature>/Dtos`, `<Feature>/Abstractions` (feature ports) and `<Feature>/Mappings` hold the shared types. Namespaces match the folders.
- **One top-level type per file**, named after the type, in every project.
- **Naming** follows [S] §15.3: `VerbNounCommand`, `GetNounQuery` / `ListNounsQuery`, `…Dto`.

**Application building blocks (present)**

- `Abstractions/Messaging`:
  - `ICommand<T>` is a state change and runs in a transaction.
  - `IQuery<T>` is read-only.
- `Abstractions` (one file per port): `IUnitOfWork`, `ICurrentUser`, `ICorrelationContext`, `IClaimNumberGenerator`, `IDomainEventDispatcher`, `IAuditLogService`, `IGlPostingScheduler`, `IStorageService`.
- `Behaviors`: `LoggingBehavior` → `ValidationBehavior` (FluentValidation, 422) → `UnitOfWorkBehavior` (wraps commands in a transaction).
- `DomainEvents`: the MediatR bridge (`DomainEventDispatcher`), which keeps the Domain free of MediatR.
- `Common/Exceptions`: `RequestValidationException` (422), `NotFoundException` (404), `ForbiddenAccessException` (403), `ConcurrencyConflictException` (409). Domain rule violations are `DomainException` (422).

**Explicit exceptions and stand-ins (Phase 3)**

- **The only unfiltered read (P3-1).** `IOrganisationQueries.ListOrganisationIdsAsync` (Persistence
  `OrganisationQueries`) uses `IgnoreQueryFilters()` and returns **organisation ids only**: the distinct ids that
  have claims or idempotency records. The recurring `TenantFanOutJob` uses it to enqueue one tenant-scoped job per
  organisation. No other code path may bypass the tenant filter; every per-organisation job reads and writes through
  the normal filters.
- **GL recovery sweep instead of an outbox (P3-2).** The GL job is enqueued after commit (D-06), so a crash in
  between can lose the enqueue. Instead of a transactional outbox (a new table plus a dispatcher), a recurring
  per-organisation sweep re-enqueues effective postings still `Pending` 5+ minutes after approval. This is safe
  because the posting job is idempotent: it checks the posting status and idempotency key before any write, and the
  component's row version rejects a concurrent duplicate. The sweep never touches `Failed` postings; those are
  retried by a user.
- **Mock user store (P3-7, Q-33).** `Auth:MockUsers` in configuration (`ConfigurationUserDirectory`) is the user
  directory for mock login, handler assignment (`IUserDirectory`) and `GET /api/users/handlers`. It stands in for a
  real identity provider and user directory. The handler's display name is denormalised into
  `Claims.AssignedHandlerName` at assignment, so reads never need the directory.

**Request flow**

1. HTTP request → correlation-id middleware → JWT auth / role policy → controller (maps the request to a command).
2. MediatR pipeline: logging → validation → transaction.
3. The handler loads aggregates through repositories, calls domain methods or domain services, then calls `IUnitOfWork.SaveChangesAsync`.
4. `SaveChangesAsync` dispatches domain events to the audit handlers, applies audit columns and saves.
5. Commit. After commit, the integration events are published (Hangfire enqueue).
6. Exception mapping produces the [S] §10.4 error body.

## 8. Key Architectural Decisions

| Id | Decision | Reasoning |
|---|---|---|
| D-01 | Modular monolith; contexts as namespaces and aggregates. | The scope doesn't justify distribution; the boundaries stay explicit. |
| D-02 | Five projects as mandated by [T] §2.4: Persistence separate from Infrastructure. | Isolates EF Core from external integrations. |
| D-03 | Reserves are their own aggregate (`ReserveComponent`), not part of Claim. | [S] §15.1 names it an aggregate root. History grows without bound, and approvals and GL jobs write concurrently. |
| D-04 | Cross-aggregate rules will live in domain services (`ReservingService`, `ClaimValidator`) and be saved in one unit of work. | Strong consistency where the spec demands it, without merging aggregates. |
| D-05 | The domain assigns ids using SQL-Server-ordered sequential GUIDs. | Events and idempotency keys need ids before saving; the ordering avoids index fragmentation ([S] §15.1). |
| D-06 | Domain events are dispatched before commit (audit) and integration events after commit (jobs). | Audit never diverges from state, and jobs never see uncommitted data. |
| D-07 | `AggregateRoot.HasUnsavedChanges` (present) plus a planned `Claim.RecordActivity()` make any aggregate change bump the root's version. | Optimistic concurrency covers child and cross-aggregate changes. SLA "updated" semantics (Q-21). |
| D-08 | Claim numbers come from a counter row (`ClaimNumberSequences`, per organisation and year) incremented inside the command transaction. | [S] §5.3 forbids gaps, and a SQL `SEQUENCE` does not roll back. |
| D-09 | No strongly typed ids, no Result monad, no generic repository, no specification pattern. | They would add abstraction without matching value at this size. |
| D-10 | Repositories on the write side only; reads go through query services returning DTOs. | CQRS without leaking EF into Application. |
| D-11 | Rule violations are `DomainException` with a rule code (422); warnings are returned in successful responses. | Matches [S] §10.4 and keeps handlers linear. |
| D-12 | Endpoint role gating returns 403; amount authority and self-approval return 422 from the domain. | Access control vs business rule with spec-defined messages. |
| D-13 | Validation issues are an owned value-object collection of the claim, stored as a JSON column (`Claims.ValidationIssues`). | Required by CC-02 and `VALIDATION_ISSUE_ADDED`, although missing from [S] §9 (A-01). |
| D-14 | MediatR 12.5.0 (last Apache-2.0 release). AutoMapper 15.1.4 (patched for GHSA-rvv3/6vhm/gpwp; commercial licence with a free tier, key via `AutoMapper:LicenseKey`). | Meets "MediatR 12+" without a licence key, and avoids vulnerable AutoMapper 14. |
| D-15 | Critical rules reject the FNOL request (422); only warnings are stored on a Draft (Q-01). | Stakeholder decision; consistent with [S] §8 and §10.4. |

## 9. Future Implementation Scope

**Phase 2 — Database (Persistence): done.** See [DATABASE_DESIGN.md](DATABASE_DESIGN.md).

**Phase 3 — Backend application: done.** Everything listed below under "domain behaviour", "application use cases",
"infrastructure", "API" and "spec gaps" is implemented, except adding risk objects after intake (deferred, P3-4). See
[BACKEND_IMPLEMENTATION.md](BACKEND_IMPLEMENTATION.md).

**Phase 4 — Angular frontend: done.** See [FRONTEND_IMPLEMENTATION.md](FRONTEND_IMPLEMENTATION.md).

**Remaining:** Azure deployment (Static Web Apps + App Service, decision F-1). The scope originally planned for Phase 3 is kept below for
reference.

- **Domain behaviour:**
  - aggregate operations: `Claim.Fnol`, `Open`, `StartInvestigation`, `RevertToOpen`, `MoveToPendingPayment`, `Close`, `Withdraw`, `Reopen`, `AddParty`, `RemoveParty`, `AddRiskObject`, `LinkPolicy`, `GrantReserveLimitOverride`, `RecordActivity`, `RecordValidationResult`; `ReserveComponent` delta calculation, submit, approve, reject, retract, mark posted / posting failed; `ClaimDocument.Upload`;
  - the claim state machine, authority thresholds, rule-message catalogue, value-object validation and file-name sanitisation;
  - the `ReservingService` and `ClaimValidator` domain services (§3);
  - domain unit tests for all of the above.
- **Application use cases** ([S] §10):
  - Claims: `CreateClaimCommand`, `ListClaimsQuery` (with a computed `isSlaBreached`), `GetClaimDetailQuery`, `ChangeClaimStatusCommand`, `ListClaimAuditEntriesQuery`.
  - Parties and documents: `AddClaimPartyCommand`, `RemoveClaimPartyCommand`, `UploadClaimDocumentCommand`, `ListClaimDocumentsQuery`.
  - Reserves: `SubmitReserveTransactionCommand`, `ApproveReserveCommand`, `RejectReserveCommand`, `RetractReserveCommand`, `GetClaimReservesQuery`.
  - Reference data and policies: `ListCauseOfLossCodesQuery`, `ListClaimStatusesQuery`, `SearchPoliciesQuery`.
  - Supporting handlers: the audit-trail handler (domain events → audit entries) and the GL posting trigger.
- **Infrastructure:**
  - `AzureBlobStorageService` and `LocalFileSystemStorageService` behind `IStorageServiceResolver`: new files go to `Storage:Provider`, reads go to the provider recorded on each document (`ClaimDocuments.StorageProvider`); the local download endpoint works whatever the write provider is;
  - Hangfire with `PostGLReserveChangeJob` (idempotent, `GL_POSTING_FAILED` after retries) and `SlaMonitoringJob` (every 15 minutes, 24-hour deduplication).
  - Package notes found while preparing these: pin `Azure.Storage.Blobs` 12.26.x to avoid .NET 10 transitive packages, and pin `Newtonsoft.Json` ≥ 13.0.1 for Hangfire.
- **API:**
  - JWT bearer validation plus `POST /api/auth/mock-login` behind `Auth:MockLoginEnabled` (Q-33);
  - role policies;
  - correlation-id middleware;
  - mapping of every error to the 422/404/403/409 contract;
  - Swagger;
  - controllers.
- **Spec gaps (Q-19):** the `Idempotency-Key` store (Q-39), GL safety-net re-enqueue, and the endpoints the spec implies but doesn't list: validate, link policy, notes, risk objects, override, GL retry.
- **Beyond the backend:** integration tests against SQL Server, the Angular frontend, CI/CD and Azure deployment.

## 10. Open Questions and Assumptions

**Stakeholder decisions (2026-11-20):**

- **Q-01:** every Critical rule rejects intake with 422.
- **Q-04:** Draft→Open auto-assigns the acting user as handler.
- **Q-09/10/11:** reserve semantics as in §4; tiers use \|delta\|; balance = Σ approved deltas.
- **Q-20:** the SLA job writes audit entries only, and `isSlaBreached` is computed, not stored.
- **Q-28:** Closed/Withdrawn claims accept document uploads only.
- **Q-33:** mock-login behind a config flag, with real JWT validation.
- **Q-36:** .NET 9 as mandated (it reached end of support on 2026-11-10).
- **Q-38:** no further requirement sections.
- AutoMapper 15.1.4 with a licence key.

**Open, with the default the design uses:**

| Id | Question | Current default |
|---|---|---|
| R-01 | Adjust/Reverse while another transaction on the same component is pending. | Delta fixed at submission (append-only). The alternative is one pending transaction per component. |
| R-02 | Previous/NewBalance of pending transactions. | Set when the transaction becomes effective; null while pending. |
| R-03 | Meaning of SubrogationRecoverable Adjust amount. | Magnitude of the target: `Adjust 8000` sets the balance to −8,000. |
| Q-02/03 | Do warnings block Open? Waiving Critical issues? | Warnings never block; no waiving. |
| Q-05 | Who performs transitions? | All roles, except Reopen (Supervisor+). |
| Q-07/08 | Reason codes; CC-04 confirmation. | Required free-text reason; explicit `acknowledgeOpenReserves` flag. |
| Q-13/14/15 | $10M aggregate basis; override lifetime; transactions > $10M. | Net sum of effective transactions; permanent override; nobody can approve more than $10M per transaction. |
| Q-16/29 | Reserve activity by status; withdrawal with pending reserves. | Draft…PendingPayment only; withdrawal blocked while approvals are pending. |
| Q-21 | Which activity counts as "updated" for the SLA. | Any claim, reserve or document change. |
| Q-31 | Blob name collisions. | Document id included in the path. |
| Q-40 | Rejection authority. | Same as approval; submitters retract instead of rejecting. |

The remaining low-impact items (Q-22…Q-46) and their evidence are in [docs/domain-analysis.md](docs/domain-analysis.md) §5.

**Assumptions**

- **A-01:** validation issues must be persisted even though [S] §9 has no table for them.
- **A-02:** single currency (USD).
- **A-03:** one seeded organisation, with its id taken from configuration and JWT claims.
- **A-04:** Manager inherits every Supervisor capability.
- **A-05:** reopening clears `ClosedAt` and `ClosureReason`; history stays in the audit log.
- **A-06:** cause-of-loss codes are global and policies are tenant-scoped.

**Risks**

- **GL posting can be lost (dual write).** If the process stops between commit and enqueue, a posting stays `Pending`. Mitigated in Phase 3 by the recovery sweep (§7), with a 5–20 minute delay.
- **Claim rows are hot spots.** `RecordActivity` serialises all reserve and document work per claim on the claim row; contention is acceptable at the expected volume.
- **Unsupported runtime.** .NET 9 is out of support. Moving to .NET 10 LTS is a target-framework bump.
