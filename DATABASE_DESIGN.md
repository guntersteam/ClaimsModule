# Claims Management System — Database Design

> **Phase 2: schema and persistence layer.**
> - **Built from:** `database_tables_and_relationships.txt` (the *diagram*), the specification **[S]**,
>   [ARCHITECTURE.md](ARCHITECTURE.md), and the decisions recorded in
>   [docs/database-schema-review.md](docs/database-schema-review.md) (Q1–Q12).
> - **Code locations:** `src/ClaimsModule.Persistence`, with migrations under `Migrations/`.

## 1. Database Overview

- **Engine:** SQL Server 2022 / Azure SQL. Development uses SQL Server LocalDB and CI uses a SQL Server 2022 container.
- **Access:** EF Core 9 (code-first, Fluent API only) through `ClaimsDbContext`, which is also the Unit of Work.
- **Tables:** 12 application tables plus `__EFMigrationsHistory`, in schema `dbo` (`IdempotencyRecords` added in
  Phase 3). Hangfire creates and owns its tables in schema `HangFire` in the same database; they are not part of the
  EF migrations (P3-6).
- **Conventions applied to every table** ([S] §15):

| Convention | Implementation |
|---|---|
| Primary keys | `uniqueidentifier`, `DEFAULT NEWSEQUENTIALID()`. The domain assigns SQL-Server-ordered sequential GUIDs before insert; EF maps the key as `ValueGeneratedNever` (Phase 3 fix), so a new child added to a loaded aggregate is inserted, not updated. The DB default only serves ad-hoc inserts. |
| Money | `decimal(19,4)` (`Money` value object) |
| Timestamps | `datetimeoffset(7)`, UTC |
| Enumerations | Name stored in `nvarchar(50)` (`DocumentType` 100). No CHECK constraints (Q7). |
| Tenancy | `OrganisationId uniqueidentifier NOT NULL` on every business table (Q1) |
| Soft delete | `IsDeleted bit NOT NULL DEFAULT 0`, `DeletedAt datetimeoffset NULL` (Q5) |
| Audit columns | `CreatedAt NOT NULL`, `UpdatedAt`, `UserCreated`, `UserModified` |
| Concurrency | `RowVer rowversion NOT NULL` on `Claims` and `ClaimReserveComponents` |

The diagram's `BaseTable` is this shared column set, applied as an EF convention, not a physical table.

## 2. Tables and Responsibilities

| Table | Aggregate / role | Responsibility |
|---|---|---|
| `Claims` | **Claim** (root) | Claim header, status, policy snapshot (`PolicyId`, `PolicyNumber`, `ClientName`), handler (`AssignedHandlerId` + denormalised `AssignedHandlerName`, P3-7), closure, `ReserveLimitOverride`, validation issues (JSON column, including issue id, acknowledgement and input fingerprint), `RowVer`. |
| `LossEvents` | Claim (child, 1:1) | Loss date, description, location, cause-of-loss code, estimated amount, report date, police report number. |
| `ClaimParties` | Claim (child) | Parties by role; `PartyName` and `ContactDetails` value objects; `IsActive` = removed from the claim (business) vs `IsDeleted` = record soft delete. |
| `ClaimRiskObjects` | Claim (child) | Damaged assets; at most one primary per claim. |
| `ClaimReserveComponents` | **ReserveComponent** (root) | One row per claim and component type; `CurrentAmount` = Σ effective deltas; `RowVer`. |
| `ReserveHistory` | ReserveComponent (child) | Append-only reserve transactions: signed delta, balances once effective, `RequiredAuthority`, approval and GL-posting workflow, idempotency key. |
| `ClaimDocuments` | **ClaimDocument** (root) | Document metadata, `BlobPath` and `StorageProvider` (which storage holds the bytes). |
| `ClaimAuditLogs` | **AuditLogEntry** (Audit Trail) | Immutable business event log per claim, with a correlation id. |
| `Policies` | **Policy** (Policy Administration, simulated) | Seeded policies: period, status, coverage types (JSON array). |
| `CauseOfLossCodes` | **CauseOfLossCode** (Reference Data) | Seeded peril codes. Global, not tenant-scoped. |
| `ClaimNumberSequences` | Persistence only | Gap-free claim-number counter per `(OrganisationId, Year)` (Q3). |
| `IdempotencyRecords` | Persistence only (P3-3) | Stored responses for `Idempotency-Key` writes: PK `(OrganisationId, Key)`, `RequestHash nchar(64)` (SHA-256 of method + route + body), status code, content type, body, `CreatedAt`. Index `(OrganisationId, CreatedAt)` for the purge job. No audit, soft-delete or tenant query filter columns beyond `OrganisationId`; rows are purged after 24 h. |

## 3. Relationships

```mermaid
erDiagram
    Policies ||--o{ Claims : "PolicyId (nullable)"
    Claims ||--|| LossEvents : "ClaimId (unique)"
    CauseOfLossCodes ||--o{ LossEvents : "Code → CauseOfLossCode"
    Claims ||--o{ ClaimParties : ClaimId
    Claims ||--o{ ClaimRiskObjects : ClaimId
    Claims ||--o{ ClaimReserveComponents : ClaimId
    ClaimReserveComponents ||--o{ ReserveHistory : ReserveComponentId
    Claims ||--o{ ReserveHistory : "ClaimId (denormalised)"
    Claims ||--o{ ClaimDocuments : ClaimId
    Claims ||--o{ ClaimAuditLogs : ClaimId
```

| FK | Cardinality | On delete | Why |
|---|---|---|---|
| `Claims.PolicyId → Policies` | 0..1 : N | NO ACTION | Cross-context reference. Unknown-policy intake is allowed. |
| `LossEvents.ClaimId → Claims` | 1 : 1 (unique index) | NO ACTION | Inside the Claim aggregate. Was CASCADE in `InitialSchema`; the entity configuration was changed to NO ACTION before Phase 3 and the `BackendApplication` migration applies it. Rows are soft-deleted, so there is no behavioural difference. |
| `LossEvents.CauseOfLossCode → CauseOfLossCodes.Code` | N : 1 | NO ACTION | Referenced by code, as in [S] §9.2 (decision Q6). The FK targets the unique alternate key `AK_CauseOfLossCodes_Code`. |
| `ClaimParties.ClaimId`, `ClaimRiskObjects.ClaimId → Claims` | 1 : N | CASCADE | Inside the Claim aggregate. |
| `ReserveHistory.ReserveComponentId → ClaimReserveComponents` | 1 : N | CASCADE | Inside the ReserveComponent aggregate. |
| `ClaimReserveComponents.ClaimId`, `ReserveHistory.ClaimId`, `ClaimDocuments.ClaimId`, `ClaimAuditLogs.ClaimId → Claims` | 1 : N | NO ACTION | Between aggregates. It also avoids SQL Server's multiple-cascade-path error. |

Rows are only ever soft-deleted, so the cascades exist for completeness rather than everyday use.

## 4. Aggregate Persistence

| Aggregate | Tables | Loaded by |
|---|---|---|
| Claim | `Claims` + `LossEvents` + `ClaimParties` + `ClaimRiskObjects` (+ JSON `ValidationIssues`) | `IClaimRepository.GetByIdAsync` loads the full aggregate (split query). |
| ReserveComponent | `ClaimReserveComponents` + `ReserveHistory` | `IReserveComponentRepository.ListByClaimAsync` / `GetByTransactionIdAsync`. |
| ClaimDocument | `ClaimDocuments` | `IClaimDocumentRepository.GetByIdAsync`. |
| Policy, CauseOfLossCode | `Policies`, `CauseOfLossCodes` | Read-only repositories. |
| AuditLogEntry | `ClaimAuditLogs` | Written only through `IAuditLogService` (no repository). |

- There are no navigation properties between aggregates; they reference each other by id only.
- Repositories add and load roots. Persistence happens through `IUnitOfWork.SaveChangesAsync` or
  `ExecuteInTransactionAsync`.

**Value-object mappings**

| Value object | Mapping |
|---|---|
| `PolicyReference` | Optional owned type → `Claims.PolicyId` (FK), `PolicyNumber`, `ClientName` |
| `PartyName` | Required owned type → `PartyType`, `FirstName`, `LastName`, `CompanyName` |
| `ContactDetails` | Required owned type → `Email`, `Phone` |
| `PolicyPeriod` | Required owned type → `EffectiveDate`, `ExpirationDate` (`date`) |
| `ValidationIssue` collection | Owned collection mapped to JSON column `Claims.ValidationIssues` (Q4) |
| `Money` | Value converter → `decimal(19,4)` |
| `ClaimNumber`, `GlIdempotencyKey` | Value converters → `nvarchar(50)` / `nvarchar(200)` |

## 5. Entity Configurations

- There is one `IEntityTypeConfiguration<T>` per entity, under `Configurations/`. The domain classes carry no EF
  attributes.
- `ModelConventions` applies the cross-cutting rules after the configurations:
  - shadow audit and soft-delete columns, with `UserCreated` required on `Claims` (Q8);
  - `NEWSEQUENTIALID()` defaults;
  - row versions;
  - enum-to-string storage;
  - `OrganisationId` indexes;
  - one combined global query filter per entity: `IsDeleted = 0 AND OrganisationId = @currentOrganisation`.
- Persistence-only columns are EF shadow properties, so the domain stays free of them: `CreatedAt`, `UpdatedAt`,
  `UserCreated`, `UserModified`, `IsDeleted`, `DeletedAt`, `RowVer`.
- `AuditLogEntry.CreatedAt` / `CreatedByUserId` are domain properties. `CreatedByUserId` maps to column `UserCreated`.
- Value-object converters are registered model-wide in `ConfigureConventions`. A per-property conversion is not
  enough, because EF discovers record types as entities before that conversion applies.
- **Excluded from the soft-delete/audit convention:**
  - `ClaimAuditLogs`: append-only. It has no `UpdatedAt`, `UserModified` or `IsDeleted` (Q9).
  - `ClaimNumberSequences`: a technical counter with its own `CreatedAt`/`UpdatedAt`.
  - `CauseOfLossCodes` has no `OrganisationId` (global reference data).

## 6. Indexes and Constraints

| Constraint / index | Purpose |
|---|---|
| `UNIQUE Claims(OrganisationId, ClaimNumber)` | BR-C-04: claim number unique per organisation. Also serves tenant-scoped claim lookups. |
| `UNIQUE Policies(OrganisationId, PolicyNumber)` | Unique policy number per organisation. |
| `UNIQUE (AK) CauseOfLossCodes(Code)` | [S] §9.9; principal key of the loss-event FK. |
| `UNIQUE LossEvents(ClaimId)` | 1:1 claim ↔ loss event. |
| `UNIQUE ClaimReserveComponents(ClaimId, Component)` | One component per type per claim. |
| `UNIQUE ReserveHistory(IdempotencyKey)` | BR-R-06: GL posting idempotency. |
| `UNIQUE ReserveHistory(ReserveComponentId, ChangeSequence)` | Monotonic, gap-free change sequence per component. |
| `UNIQUE ClaimRiskObjects(ClaimId) WHERE IsPrimary = 1 AND IsDeleted = 0` | At most one primary risk object per claim (filtered index). |
| `CK_Policies_Period` (`ExpirationDate >= EffectiveDate`), `CK_ClaimDocuments_FileSizeBytes` (`> 0`), `CK_ReserveHistory_ChangeSequence` (`> 0`), `CK_ClaimNumberSequences_LastValue` (`> 0`) | Integrity of values that are never valid otherwise. |
| `Claims(OrganisationId, Status)`, `Claims(AssignedHandlerId)`, `LossEvents(LossDate)`, `Claims(PolicyId)` | Claim list filters ([S] §10.1). |
| `ClaimAuditLogs(ClaimId, CreatedAt)`, `ClaimAuditLogs(ClaimId, EventType, CreatedAt)` | Paged audit history; SLA breach de-duplication. |
| `ReserveHistory(ClaimId, ApprovalStatus)` | Pending approvals per claim. |
| `OrganisationId` index on each tenant table | Tenant filter. Omitted where a composite index already leads with `OrganisationId`. |
| `TR_ClaimAuditLogs_AppendOnly` (`INSTEAD OF UPDATE, DELETE` → `THROW 51000`) | BR-A-01 / §14.2: the audit log can't be modified even outside the application. |

## 7. Concurrency and Auditing

- **Optimistic concurrency.** `RowVer` on `Claims` and `ClaimReserveComponents`. A conflicting save raises
  `ConcurrencyConflictException` (HTTP 409 in Phase 3). An aggregate flagged `HasUnsavedChanges` gets its root row
  updated even when only children changed (D-07).
- **Audit columns.** `ClaimsDbContext.SaveChangesAsync` stamps `CreatedAt`/`UserCreated` on insert and
  `UpdatedAt`/`UserModified` on update, from `TimeProvider` and `ICurrentUser`. A delete becomes a soft delete
  (`IsDeleted = 1`, `DeletedAt`).
- **Tenancy (Q11).**
  - **Reads** are filtered to `ICurrentUser.OrganisationId`. Without one, tenant-owned tables return nothing; there
    is no bypass.
  - **Writes** to tenant-owned rows fail with `ForbiddenAccessException` when there is no organisation, or when the
    row belongs to another organisation.
  - **HTTP requests** take the organisation from the `org_id` claim. The configured default
    (`Tenancy:DefaultOrganisationId`) is used **only** in the Development environment.
  - **Background jobs** have no `HttpContext`. They start a `JobExecutionContext` with the organisation and
    correlation id passed as job arguments, and act as the system actor.
- **Audit log.**
  - `IAuditLogService` (`AuditLogService`) is the only writer. Entries join the current unit of work, so they commit
    atomically with the change.
  - Every entry gets `CorrelationId` (NOT NULL), taken from `X-Correlation-ID`, generated per request, or passed to
    the job.
  - Append-only is enforced twice: an EF save-time guard and the database trigger.
- **Domain events.** They are dispatched before commit inside the transaction (for audit handlers) and published
  after commit (for integrations such as GL jobs) (D-06).

## 8. Migrations

| Migration | Purpose |
|---|---|
| `20261124165137_InitialSchema` | All 11 tables, keys, FKs, indexes and check constraints; the audit-log trigger; seed data ([S] §5.5–5.6: 5 policies for the seeded organisation, 10 cause-of-loss codes). |
| `20261126184321_BackendApplication` | Phase 3, approved schema changes: `Claims.AssignedHandlerName nvarchar(255) NULL` (P3-7); table `IdempotencyRecords` (P3-3); `FK_LossEvents_Claims_ClaimId` CASCADE → NO ACTION (catches up with the configuration). |
| `20261129002256_DocumentStorageProvider` | `ClaimDocuments.StorageProvider nvarchar(50) NOT NULL`: the storage each document was written to, so reads keep working after `Storage:Provider` changes. Existing rows get `LocalFileSystem`; rows already uploaded to Azure Blob must be set to `AzureBlob` by hand. |

```bash
dotnet tool restore
dotnet ef database update --project src/ClaimsModule.Persistence --startup-project src/ClaimsModule.Persistence
```

- **Target database.** The design-time factory uses `ConnectionStrings__ClaimsDb`, falling back to LocalDB database
  `ClaimsModule`. The API reads `ConnectionStrings:ClaimsDb`, which is set in `appsettings.Development.json`.
- **Deployment.** `dotnet ef migrations script --idempotent` produces a re-runnable script. The trigger is created
  through `EXEC(...)` so the script stays valid.
- **sqlcmd users.** When running a script with sqlcmd, pass `-I` (`QUOTED_IDENTIFIER ON`), which the filtered index
  requires.
- **Generated code.** Migration files are excluded from code analysis (`Migrations/.editorconfig`).

## 9. Architectural Decisions (deviations from the diagram)

| Area | Diagram | Implemented | Decision |
|---|---|---|---|
| Tenancy | `OrganizationId` on `Claims` only | `OrganisationId` on every business table | Q1 |
| Names | `CossOfLossCodes`, `CloseAt`, `CloseReason`, `RejectedReason`, `Canceled` | `CauseOfLossCodes`, `ClosedAt`, `ClosureReason`, `RejectionReason`, `Cancelled` | Q2 |
| Claim numbers | not covered | `ClaimNumberSequences` + `MERGE … HOLDLOCK … OUTPUT` | Q3 |
| Validation issues | not covered | JSON column `Claims.ValidationIssues` | Q4 |
| Missing columns | — | `Claims.ReserveLimitOverride`, `ClaimDocuments.BlobPath`, `LossEvents.PoliceReportNumber`, `DeletedAt` | Q5 |
| Cause of loss FK | `CauseOfLossCodeId` (GUID) | `CauseOfLossCode` → `Code` (alternate key) | Q6 |
| Enum value sets | `AssetType` 3 values, `PostingStatus` 3 values | 5 and 4 values (spec/domain) | Q7 |
| Nullability | `PreviousBalance`, `NewBalance`, `ApprovedAt`, `RejectedByUserId`, `Email`, `AssetReference` NOT NULL | NULL | Q8 |
| Audit log | `UpdatedAt`, `UserModified` | omitted; trigger added | Q9 |
| `ReserveHistory` | — | `RequiredAuthority` added. `RequestedAmount` and `SubmittedAt` removed from the domain (`CreatedAt` is the submission time). | Q10 |
| `BaseTable` | separate table | convention only | non-blocking |

**Small domain adjustments needed to integrate persistence**

- `AuditLogEntry.Create` and `ClaimNumber.Create` factories.
- `ClaimDocument.UploadedByUserId` and `AuditLogEntry.CorrelationId` became non-nullable.
- `ICorrelationContext.CorrelationId` became non-nullable.

## 10. Known Limitations

- **Test builders.** Since Phase 3 the persistence tests build aggregates through the domain factories (Q12). A
  small `DomainBypass` helper remains only for tests that must put invalid data in front of a DB constraint.
- **Read-side query services** were added in Phase 3 (`ClaimQueries`, `ReferenceDataQueries`, `OrganisationQueries`);
  see [BACKEND_IMPLEMENTATION.md](BACKEND_IMPLEMENTATION.md).
- **CI not yet run.** The workflow (`.github/workflows/ci.yml`, SQL Server 2022 service container) hasn't run,
  because the repository hasn't been pushed. All tests ran locally on SQL Server LocalDB.
- **Cross-context FK.** `Claims.PolicyId` has a foreign key across contexts (simulated policy system). It would be
  removed when integrating a real external policy service.
- **CI password.** The CI container's SA password is a throwaway value committed in the workflow. It protects
  nothing real, but move it to a repository secret if the policy requires.
