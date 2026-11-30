# Claims Module — Architecture

Modular monolith: one ASP.NET Core 9 API (with an in-process Hangfire server), one SQL Server database and an
Angular 22 SPA. Business logic lives in a rich domain model; use cases follow CQRS through MediatR.

## 1. Solution structure

```mermaid
flowchart TD
    WEB["ClaimsModule.Web<br/>Angular SPA"] -. HTTP/JSON .-> API
    API["ClaimsModule.API<br/>controllers, auth, middleware, DI root"] --> APP
    API --> INF
    API --> PER
    INF["ClaimsModule.Infrastructure<br/>Hangfire jobs, storage, simulated GL"] --> APP
    PER["ClaimsModule.Persistence<br/>EF Core, migrations, repositories, queries"] --> APP
    APP["ClaimsModule.Application<br/>commands, queries, validators, DTOs, ports"] --> DOM
    DOM["ClaimsModule.Domain<br/>aggregates, value objects, events, rules"]
```

| Project | Responsibility |
|---|---|
| `Domain` | Aggregates, value objects, domain events, domain services (`ClaimValidator`, `ReservingService`), repository interfaces. No package references. |
| `Application` | Vertical slices `<Feature>/Commands|Queries/<UseCase>/` (request + validator + handler), DTOs, AutoMapper profiles, MediatR behaviours, ports (`IUnitOfWork`, `ICurrentUser`, `IStorageService`, `IGlPostingScheduler`, …). |
| `Persistence` | `ClaimsDbContext` (also the Unit of Work), Fluent API configurations, migrations, seed data, repositories (write side), query services (read side), audit log, idempotency store. |
| `Infrastructure` | Hangfire jobs and scheduler, Azure Blob / local file storage, simulated General Ledger. |
| `API` | Controllers, JWT + mock login, role policies, `Idempotency-Key` filter, correlation id, error mapping (RFC 7807), Swagger, Hangfire dashboard. |
| `Web` | Angular SPA: claims list, FNOL wizard, claim detail (overview, parties, reserves, documents, audit). |
| `tests/*` | Domain unit tests, architecture tests (layer rules via NetArchTest), persistence and API integration tests on a real SQL Server. |

Dependencies point inward only; the architecture tests fail the build if a layer references an outer one.

## 2. Data model

### Aggregates

| Aggregate root | Contains | Key invariants |
|---|---|---|
| **Claim** | `LossEvent` (1:1), `ClaimParty`*, `ClaimRiskObject`*, `ValidationIssue`* | Status state machine; ≥ 1 active Claimant to open; closure conditions; Reopen needs Supervisor+; Closed/Withdrawn claims accept documents only. |
| **ReserveComponent** | `ReserveTransaction`* (append-only history) | One per (claim, type); balance = Σ effective deltas; approval authority by \|delta\|; no self-approval; $10M aggregate limit per claim (Manager override). |
| **ClaimDocument** | — | MIME allowlist, ≤ 50 MB, sanitised name, records which storage holds the file. |
| **Policy**, **CauseOfLossCode** | — | Read-only reference data (simulated policy system, seeded). |
| **AuditLogEntry** | — | Immutable; written only through `IAuditLogService`. |

Aggregates reference each other **by id only** (no navigation properties). Rules spanning several aggregates are in
domain services and saved in one transaction.

### Tables and relationships

```mermaid
erDiagram
    Policies ||--o{ Claims : "PolicyId (nullable)"
    Claims ||--|| LossEvents : ClaimId
    CauseOfLossCodes ||--o{ LossEvents : Code
    Claims ||--o{ ClaimParties : ClaimId
    Claims ||--o{ ClaimRiskObjects : ClaimId
    Claims ||--o{ ClaimReserveComponents : ClaimId
    ClaimReserveComponents ||--o{ ReserveHistory : ReserveComponentId
    Claims ||--o{ ClaimDocuments : ClaimId
    Claims ||--o{ ClaimAuditLogs : ClaimId
```

| Table | Purpose |
|---|---|
| `Claims` | Header, status, policy snapshot (number, client), handler, closure data; validation issues as a JSON column. |
| `LossEvents` | Loss date, description, location, cause-of-loss code, estimated amount. |
| `ClaimParties`, `ClaimRiskObjects` | Parties by role; damaged assets (max one primary — filtered unique index). |
| `ClaimReserveComponents` | Indemnity / Expense / ALAE / SubrogationRecoverable balance per claim. |
| `ReserveHistory` | Reserve transactions: signed delta, approval status, GL posting status, unique GL idempotency key. |
| `ClaimDocuments` | File metadata, blob path, storage provider. |
| `ClaimAuditLogs` | Append-only event log with correlation id (protected by an `INSTEAD OF UPDATE, DELETE` trigger). |
| `Policies`, `CauseOfLossCodes` | Seeded reference data. |
| `ClaimNumberSequences` | Gap-free claim-number counter per organisation and year. |
| `IdempotencyRecords` | Stored responses for `Idempotency-Key` requests (purged after 24 h). |

Conventions on every business table: sequential GUID keys assigned by the domain, `decimal(19,4)` money,
`datetimeoffset` UTC timestamps, enums stored as strings, `OrganisationId` (tenant), soft delete, audit columns as EF
shadow properties, `rowversion` on `Claims` and `ClaimReserveComponents`. A global query filter applies
`IsDeleted = 0 AND OrganisationId = @currentOrg` to every query.

## 3. CQRS execution flow

```mermaid
sequenceDiagram
    participant C as Controller
    participant P as MediatR pipeline
    participant H as Command handler
    participant D as Domain
    participant U as ClaimsDbContext (UoW)
    participant J as Hangfire
    C->>P: Send(command)
    P->>P: LoggingBehavior → ValidationBehavior (422) → UnitOfWorkBehavior (BEGIN TRAN)
    P->>H: Handle
    H->>U: load aggregate(s) via repository
    H->>D: call domain method / domain service
    D-->>D: enforce rules, raise domain events
    H->>U: SaveChangesAsync
    U->>U: dispatch domain events (audit entries), stamp audit columns, save
    P->>U: COMMIT
    U->>J: publish committed events (enqueue GL job)
    P-->>C: result → HTTP response
```

1. **API.** Correlation-id middleware → JWT auth / role policy → idempotency filter → controller maps the request to a
   command and sends it through MediatR.
2. **Pipeline.** `LoggingBehavior` → `ValidationBehavior` (FluentValidation, 422) → `UnitOfWorkBehavior`, which wraps
   every `ICommand` in one DB transaction (queries skip it).
3. **Handler.** Loads aggregates through repositories, calls one domain operation, calls `SaveChangesAsync`. Handlers
   contain no business rules.
4. **Persistence.** `SaveChangesAsync` dispatches domain events to in-transaction handlers (audit), applies audit
   columns, tenancy checks and soft delete, then saves. A `rowversion` conflict becomes 409.
5. **After commit.** Events are published again as "committed" notifications; this is where Hangfire jobs are enqueued.
6. **Errors.** One exception handler maps exceptions to problem details: validation/domain rule → 422, not found → 404,
   forbidden → 403, concurrency → 409.

**Queries** bypass repositories: query services project directly from EF to DTOs (`AsNoTracking`, AutoMapper
`ProjectTo`), still under the tenant filter.

## 4. Domain events

Events are immutable records raised by aggregates and dispatched in two phases:

| Phase | Notification | Handlers | Why |
|---|---|---|---|
| Before commit (inside the transaction) | `DomainEventNotification<T>` | `AuditTrailHandler` → one audit entry per event | Audit commits atomically with the change it describes. |
| After commit | `CommittedDomainEventNotification<T>` | `GlPostingTrigger` → enqueue `PostGlReserveChangeJob` | Jobs never see uncommitted data; a failing side effect doesn't roll back the business change. |

| Aggregate | Events | Audit event | After commit |
|---|---|---|---|
| Claim | `ClaimCreated`, `ClaimStatusChanged`, `ClaimClosed`, `ClaimReopened` | `CLAIM_CREATED`, `STATUS_CHANGED`, `CLAIM_CLOSED`, `CLAIM_REOPENED` | — |
| Claim | `ClaimPartyAdded`, `ClaimPartyRemoved`, `ClaimHandlerAssigned`, `ClaimPolicyLinked`, `ClaimNotesUpdated` | `PARTY_ADDED`, `PARTY_REMOVED`, `HANDLER_ASSIGNED`, `POLICY_LINKED`, `NOTES_UPDATED` | — |
| Claim | `ValidationIssueRaised`, `ValidationIssueAcknowledged`, `ReserveLimitOverrideGranted` | `VALIDATION_ISSUE_ADDED`, `VALIDATION_ISSUE_ACKNOWLEDGED`, `RESERVE_LIMIT_OVERRIDE_GRANTED` | — |
| ReserveComponent | `ReserveTransactionSubmitted`, `…Rejected`, `…Retracted` | `RESERVE_CREATED`, `RESERVE_REJECTED`, `RESERVE_RETRACTED` | — |
| ReserveComponent | `ReserveTransactionAutoApproved`, `…Approved` | `RESERVE_AUTO_APPROVED`, `RESERVE_APPROVED` | **GL posting job** |
| ReserveComponent | `ReserveTransactionPostingRetried` | `GL_POSTING_RETRIED` | **GL posting job** |
| ReserveComponent | `ReserveTransactionPosted`, `…PostingFailed` | `GL_POSTING_SIMULATED`, `GL_POSTING_FAILED` | — |
| ClaimDocument | `ClaimDocumentUploaded` | `DOCUMENT_UPLOADED` | — |

The Domain has no MediatR dependency: `DomainEventDispatcher` (Application) wraps events into MediatR notifications.
Dispatch repeats up to 10 rounds, so events raised by handlers are processed in the same transaction.

## 5. Hangfire

**Setup.** SQL Server storage in the same database (schema `HangFire`, created by Hangfire on start). The server runs
inside the API process (`BackgroundJobs:ServerEnabled`). Dashboard at `/hangfire` behind basic auth.

| Job | Trigger | Purpose | Retries |
|---|---|---|---|
| `PostGlReserveChangeJob` | Enqueued after commit when a reserve becomes effective or a failed posting is retried | Posts the journal entry to the simulated GL, marks the transaction Posted | 10; after the last one a separate transaction marks it Failed (`GL_POSTING_FAILED`), user can retry |
| `SlaMonitoringJob` | Recurring, every 15 min | Flags Draft/Open claims with no update for 48 h (`SLA_BREACH_DETECTED`) | 3 |
| `GlPostingRecoveryJob` | Recurring, every 15 min | Re-enqueues postings still Pending > 5 min (lost enqueue) | 3 |
| `IdempotencyPurgeJob` | Recurring, hourly | Deletes `IdempotencyRecords` older than 24 h | 3 |
| `TenantFanOutJob` | Entry point of every recurring schedule | Enqueues one of the jobs above per organisation | 3 |

- Recurring jobs are registered with `AddOrUpdate` under fixed ids at start-up, so restarts and multiple instances
  don't duplicate schedules. Cron expressions are configurable.
- Jobs hold no business logic: each sets the tenant/correlation context (`JobExecutionContext`), sends **one command**
  through the normal MediatR pipeline (validation + transaction) and logs. Arguments are ids only.

**Idempotency.** Hangfire job ids are not trusted for business idempotency; the database is.

| Case | Guarantee |
|---|---|
| GL posting run twice (Hangfire retry, recovery sweep, manual retry, two workers) | Each transaction has a unique `IdempotencyKey` (`Reserve:{componentId}:Change:{n}`). The command returns early if already Posted; the component `rowversion` makes a concurrent duplicate fail with a conflict, and its retry becomes a no-op. |
| Crash after the GL accepted, before commit | Re-run calls the GL with the same key; the GL must de-duplicate on it (the simulated GL does). |
| Overlapping SLA runs | `DisableConcurrentExecution` + transaction-scoped `sp_getapplock` per organisation; breaches are de-duplicated against audit entries of the last 24 h. |
| HTTP retries (`Idempotency-Key` header) | Key + SHA-256 of method/path/body stored in `IdempotencyRecords`; same request → stored response replayed, different body → 422, in-flight duplicate → 409. |

## 6. Azure architecture

```mermaid
flowchart LR
    U["Browser"] --> SWA["Static Web App<br/>claims-module-web"]
    U -- "HTTPS + JWT (CORS)" --> APP["App Service (Linux)<br/>claims-app-backend<br/>API + Hangfire server"]
    APP -- "Key Vault references" --> KV["Key Vault<br/>claims-module-kv"]
    APP -- "EF Core + Hangfire storage" --> SQL["Azure SQL<br/>claims-db-sql-server / free-sql-db-8750433"]
    APP -- "upload, SAS URLs" --> BLOB["Storage account<br/>claimsstorage / claim-documents"]
    U -- "download via SAS URL" --> BLOB
    GH["GitHub Actions"] -- "deploy API, run EF bundle" --> APP
    GH -- "upload SPA" --> SWA
```

| Service | Role |
|---|---|
| Static Web Apps | Serves the compiled Angular SPA; deep links fall back to `index.html`. |
| App Service + plan (Linux) | Runs the self-contained .NET 9 API and the Hangfire server in one process. |
| Azure SQL | Application data and Hangfire storage in one database (free-offer tier). |
| Blob Storage | Claim documents in a private container; the API returns 1-hour read-only SAS URLs, so files bypass the API on download. |
| Key Vault | Secrets (connection strings, JWT signing key), referenced from App Service settings. |
| GitHub Actions | CI (build, tests on a SQL Server container, frontend lint/test/build) and CD (publish API, apply migrations with an EF bundle through a temporary firewall rule, deploy API and SPA). |

The SPA and API are on different origins, so the API enables CORS for the Static Web App URL only.

## 7. Key design decisions and trade-offs

| Decision | Why | Trade-off |
|---|---|---|
| Modular monolith, one deployable | Scope doesn't justify distribution; bounded contexts stay explicit as namespaces and aggregates. | Scaling is per whole app. |
| `ReserveComponent` is a separate aggregate, not part of `Claim` | Reserve history grows without bound; approvals and GL jobs write concurrently. | Cross-aggregate rules need domain services; every reserve change also "touches" the claim (`RecordActivity`) so claim `rowversion` catches races like closing while approving. Claim rows become a contention point. |
| Audit via pre-commit domain events, jobs via post-commit events | Audit can never diverge from state; jobs never read uncommitted data. | Dual write between commit and enqueue (see next row). |
| Recovery sweep instead of a transactional outbox | Avoids an extra table and dispatcher; the GL job is already idempotent. | A lost enqueue is repaired after 5–20 minutes, not immediately. |
| Gap-free claim numbers from a counter table (`MERGE … HOLDLOCK` in the FNOL transaction) | The spec forbids gaps; a SQL `SEQUENCE` doesn't roll back. | FNOL serialises on one row per organisation and year. |
| Sequential GUIDs assigned by the domain | Events and idempotency keys need ids before saving; ordering avoids index fragmentation. | — |
| Validation issues as a JSON column on `Claims` | They are a value-object set replaced on each re-evaluation, read only with the claim. | Not queryable relationally. |
| Repositories for writes only; query services + DTO projections for reads | Simple CQRS without leaking EF into Application. | Two access paths to maintain. |
| No generic repository, Result monad, strongly typed ids or specification pattern | Extra abstraction without matching value at this size. | Rule failures are exceptions (`DomainException` → 422). |
| Endpoint role checks → 403; amount authority and self-approval → 422 from the domain | Separates access control from business rules with spec-defined messages. | — |
| Multi-tenancy via `OrganisationId` + global query filter; the only unfiltered read returns organisation ids for job fan-out | Tenant isolation by default, with one auditable exception. | Every job must carry its organisation id. |
| Hangfire inside the API process, SQL storage in the same database | No extra services or cost. | Jobs compete with HTTP for resources; App Service must stay warm (Always On) for recurring jobs. |
| Mock login issuing real signed JWTs; users from configuration | Demonstrates role-based flows without an identity provider; real token validation stays in place. | Must be replaced by Entra ID or another IdP for production. |
| Storage provider recorded per document (`AzureBlob` / `LocalFileSystem`) | Local development without Azure; switching provider keeps old files readable. | Two storage implementations to maintain. |
| Simulated General Ledger behind `IGeneralLedger` | Real GL integration is out of scope. | A real GL must de-duplicate on the idempotency key. |
| MediatR 12.5 (last Apache-2.0 version), AutoMapper 15 with a license key | MediatR without a license; AutoMapper 15 fixes known vulnerabilities of 14. | AutoMapper needs a license key (free tier). |
| .NET 9 as required by the assessment | Mandated stack. | .NET 9 is out of support; moving to .NET 10 LTS is a target-framework change. |
