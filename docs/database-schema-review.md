# Database Schema Review (Phase 2, pre-implementation)

> This review compares `database_tables_and_relationships.txt` (the **diagram**) with:
> - the specification **[S]** (§9 entities, §15 conventions);
> - [ARCHITECTURE.md](../ARCHITECTURE.md);
> - the Domain layer.
>
> **Status: resolved (2026-11-24).** The implementation is described in [DATABASE_DESIGN.md](../DATABASE_DESIGN.md).
> The analysis below is kept as the decision record.

## Resolutions

| Id | Decision |
|---|---|
| Q1 | `OrganisationId NOT NULL` on every business table (recommended). |
| Q2 | Naming fixes applied (recommended). |
| Q3 | Counter table per organisation and year (recommended). |
| Q4 | JSON column on `Claims` (recommended). |
| Q5 | All four columns added (recommended). |
| Q6 | **String FK by code**, `LossEvents.CauseOfLossCode → CauseOfLossCodes.Code`, as in spec §9.2. No domain change. |
| Q7 | Spec/domain value sets, no CHECK constraints (recommended). |
| Q8 | Recommended nullability set; `CorrelationId` stays NOT NULL. |
| Q9 | `UpdatedAt`/`UserModified` dropped; EF guard plus `INSTEAD OF UPDATE, DELETE` trigger (recommended). |
| Q10 | **Persist `RequiredAuthority`** (column added). `RequestedAmount` and `SubmittedAt` removed from the domain. |
| Q11 | Minimal HTTP implementations, **plus:** writes fail without an org claim (no empty `OrganisationId`, no unfiltered reads); the default organisation is honoured only in Development; job-context implementations of `ICurrentUser`/`ICorrelationContext` (system actor; organisation and correlation id passed as job arguments). |
| Q12 | LocalDB integration tests, **plus:** reflection builders are temporary (switch to domain factories later); the throwaway DB is dropped after each run; CI on GitHub Actions (Ubuntu) against a SQL Server 2022 service container via `ConnectionStrings__ClaimsDb`. |

## 1. Summary

The diagram covers every aggregate and entity from Phase 1. Its relationships match the aggregate boundaries: every
child row points to its root, and there are no many-to-many relationships. Three kinds of gap need decisions:

1. **Spec conventions the diagram omits.** Tenant id on every business table, `DeletedAt`, a claim-number counter.
2. **Columns the domain needs that the diagram lacks.** Reserve-limit override, blob path, police report number,
   validation issues.
3. **Naming, enum and nullability slips.** `CossOfLossCodes`, `CloseAt`, `Canceled`, an incomplete `AssetType`,
   NOT NULL audit/approval columns that can't hold a value at insert time.

| Area | Blocking | Non-blocking (documented, will proceed) |
|---|---|---|
| Conventions and naming | Q1 tenant id, Q2 naming fixes | `BaseTable` as a convention, table/PK names as in diagram |
| Missing structures | Q3 claim-number counter, Q4 validation issues, Q5 missing columns | `DeletedAt` (spec §15.1) |
| Relationships | Q6 loss event → cause of loss by id or code | 1:1 claim–loss event, delete behaviour |
| Enumerations | Q7 `AssetType`, `PostingStatus` value sets | string storage, lengths |
| Nullability | Q8 reserve history and other columns | defaults listed in §4 |
| Audit log | Q9 `UpdatedAt`/`UserModified`, DB-level append-only guard | indexes |
| Domain ↔ schema | Q10 reserve-transaction fields with no column | value-object mappings |
| Integration and tests | Q11 runtime `ICurrentUser`/`ICorrelationContext`, Q12 test strategy | LocalDB for dev verification |

---

## 2. Blocking questions

### Q1 — Tenant id: only on `Claims`, or on every business table? *(all tables)*

- **Specified.** The diagram has `Claims.OrganizationId` only (US spelling). [S] §15.1 requires
  `OrganisationId UNIQUEIDENTIFIER NOT NULL` on **every business table**. The domain carries `OrganisationId` on every
  aggregate and entity except `CauseOfLossCode`.
- **Problem.** Without the column, child and other-aggregate tables (reserves, documents, audit, parties…) can only be
  tenant-filtered by joining to `Claims`. A global EF query filter on `Claims` does not protect a direct query on
  `ClaimReserveComponents` or `ClaimDocuments`. The spelling also differs from the spec and the domain.
- **Options.**
  - **(a)** Diagram as is: `Claims` only; remove `OrganisationId` from the other domain types. Fewer columns, but
    tenant isolation depends on every query joining `Claims`. That is error-prone, and repositories for
    `ReserveComponent`/`ClaimDocument` would need joins just for security.
  - **(b)** Spec: `OrganisationId NOT NULL` on every business table (Policies, Claims, LossEvents, ClaimParties,
    ClaimRiskObjects, ClaimReserveComponents, ReserveHistory, ClaimDocuments, ClaimAuditLogs). A uniform tenant filter
    on every entity; one denormalised GUID per row.
  - **(c)** Aggregate roots only (Claims, ClaimReserveComponents, ClaimDocuments, Policies, ClaimAuditLogs). Children are
    filtered through their root.
- **Recommendation: (b)**, spelled `OrganisationId` as in [S] and the domain. It is what the spec mandates and the
  domain already models. Cost: one column and index per table.

### Q2 — Naming inconsistencies *(several tables)*

| Diagram | Spec / Domain | Recommendation |
|---|---|---|
| `CossOfLossCodes`, `CossOfLossCodeId` (relationship 4 only) | Table `CauseOfLossCodes`, PK `CauseOfLossCodeId` (diagram's own table definition) | Typo: reference `CauseOfLossCodes.CauseOfLossCodeId`. |
| `Claims.CloseAt`, `Claims.CloseReason` | `ClosedAt`, `ClosureReason` ([S] §9.1, domain) | Use `ClosedAt`, `ClosureReason`. |
| `ReserveHistory.RejectedReason` | `RejectionReason` ([S] §9.6, domain) | Use `RejectionReason`. |
| `Policies.Status` value `Canceled` | `Cancelled` ([S] §9.10, domain; diagram's own `ApprovalStatus` uses `Cancelled`) | Use `Cancelled`. |
| `Claims.OrganizationId` | `OrganisationId` | See Q1. |
| `ClaimAuditLogs` / `ClaimAuditLogId`, `UserCreated` | [S]: `ClaimAuditLog` / `AuditLogId`, `CreatedByUserId` | **Keep the diagram**: plural table names match every other table, and `UserCreated` matches the audit-column convention. The domain property `CreatedByUserId` maps to column `UserCreated`. |

- **Consequence of keeping the diagram's spellings.** Column names diverge from the domain, the API and the spec
  language. The second-to-last row would be the only place the domain needed a column-name override for no reason.

### Q3 — Claim number generation has no storage *(new table)*

- **Specified.** [S] §5.3 / BR-C-04: numbers are unique per organisation, generated atomically, **no gaps**, never
  reused. It allows "a database SEQUENCE object or a dedicated sequence table". The diagram has neither.
- **Options.**
  - **(a)** SQL `SEQUENCE`. Atomic, but values are not rolled back when the transaction fails, so it **violates "no
    gaps"**. It also can't be per organisation without dynamic DDL.
  - **(b)** Counter table `ClaimNumberSequences(OrganisationId, Year, LastValue)`, incremented with
    `MERGE … WITH (HOLDLOCK) … OUTPUT INSERTED.LastValue` inside the FNOL transaction. A rollback also rolls back the
    increment (gap-free); concurrent FNOLs serialise on one row.
  - **(c)** `MAX(sequence)+1` from `Claims` under a serializable range lock. No new table, but fragile and slower.
- **Recommendation: (b)**, as already decided in ARCHITECTURE.md D-08. This phase adds the table and the
  `IClaimNumberGenerator` implementation (a persistence port that already exists).
- **Open sub-question.** Does the sequence restart every year? The `YYYY` in the format suggests yes. If not, the key
  is `OrganisationId` only.

### Q4 — Validation issues have no storage *(Claims)*

- **Specified.** CC-02 requires checking "unresolved Critical validation issues **recorded** against the claim", and
  the audit type `VALIDATION_ISSUE_ADDED` exists. The domain has `Claim.ValidationIssues` (a value-object
  collection). Neither [S] §9 nor the diagram defines storage.
- **Options.**
  - **(a)** JSON column `Claims.ValidationIssues nvarchar(max)` (EF owned collection `ToJson`). The issues stay inside
    the aggregate row, with no extra table, tenancy or audit columns; they can't be filtered by SQL index (no screen
    needs that).
  - **(b)** Child table `ClaimValidationIssues(ClaimId, RuleCode, Severity, Field, Message)`. Queryable, but it needs
    every table convention (tenant, soft delete, audit) for a value object that is replaced on each evaluation.
  - **(c)** Don't persist; recompute on demand. Contradicts "recorded" and makes "issue added" detection depend on the
    audit log.
- **Recommendation: (a).**

### Q5 — Columns the domain or spec need but the diagram lacks *(4 tables)*

| Table.Column | Why it is needed | Recommendation |
|---|---|---|
| `Claims.ReserveLimitOverride bit NOT NULL DEFAULT 0` | BR-R-05: a Manager sets an override flag **on the claim**; the domain has it. | Add. |
| `ClaimDocuments.BlobPath nvarchar(500) NOT NULL` | [S] §9.7; needed to issue SAS URLs and to delete or move blobs. Deriving it from a naming convention breaks once the path scheme or provider changes. | Add. |
| `LossEvents.PoliceReportNumber nvarchar(100) NULL` | [S] §9.2; in the domain. | Add. |
| `DeletedAt datetimeoffset(7) NULL` on all soft-deletable tables | [S] §15.1 pairs `IsDeleted` with `DeletedAt`. | Add (non-blocking unless you object). |

- **Consequence of not adding them.** The override flag can't be persisted (BR-R-05 is unenforceable), and documents
  can't be retrieved reliably.

### Q6 — `LossEvents` → cause of loss: by id or by code? *(LossEvents, CauseOfLossCodes)*

- **Specified.** Diagram: `LossEvents.CauseOfLossCodeId` (GUID FK to the PK). [S] §9.2:
  `CauseOfLossCode NVARCHAR(50)` FK to `CauseOfLossCodes.Code`. The domain currently has
  `LossEvent.CauseOfLossCode` (string).
- **Options.**
  - **(a)** Diagram: GUID FK to `CauseOfLossCodeId`. This matches "reference other aggregates by identity" and the
    FK style of every other table. It survives renaming a code. Displaying or filtering by code needs a join to a
    10-row reference table, which is cheap. **Domain change:** `LossEvent.CauseOfLossCode` (string) becomes
    `CauseOfLossCodeId` (Guid).
  - **(b)** Spec: string FK to `Code` (an alternate key). Readable without a join and no domain change, but it couples
    rows to the code text and uses an alternate key as the FK target.
- **Recommendation: (a).** The diagram is the newer artefact and the change is small; the domain field is renamed
  with that justification.

### Q7 — Enumeration value sets *(ClaimRiskObjects, ReserveHistory)*

- `ClaimRiskObjects.AssetType`: the diagram lists `Vehicle, Property, Person`. [S] §5.2 and §9.4 and the domain also
  have `Equipment, Other`. **Recommendation:** all five. Dropping two would make spec-valid intake data unstorable.
- `ReserveHistory.PostingStatus`: the diagram lists `Pending, Posted, Failed`. [S] §9.6 and the domain also have
  `Cancelled`, used when a pending transaction is rejected or retracted and will never be posted.
  **Recommendation:** include `Cancelled`. The alternative is leaving rejected rows "Pending" forever, which the GL
  job would have to special-case.
- **Storage.** All enums are stored as their name in `nvarchar(50)` (`DocumentType` 100, as in the diagram), as
  [S] §15.1 requires. I recommend **no** SQL `CHECK` constraints on enum columns: the domain is the only writer, and
  every enum change would otherwise need a migration. Say so if you want them.

### Q8 — Nullability that contradicts the lifecycle *(ReserveHistory and others)*

In the diagram a missing "nullable" marker means NOT NULL. These columns can't hold a value when the row is inserted:

| Column | Diagram | Problem | Recommendation |
|---|---|---|---|
| `ReserveHistory.PreviousBalance`, `NewBalance` | NOT NULL | Pending transactions get their balances only when they become effective (R-02); writing 0 would be false data. | NULL |
| `ReserveHistory.ApprovedAt` | NOT NULL | Pending, rejected and cancelled rows have no approval time. | NULL |
| `ReserveHistory.RejectedByUserId` | NOT NULL | Only rejected rows have a rejecter. | NULL |
| `ClaimParties.Email` | NOT NULL | [S] §9.3 nullable; the intake form treats contact details as optional (witnesses often have none). | NULL |
| `ClaimRiskObjects.AssetReference` | NOT NULL | [S] §9.4 and §11.2: an optional reference number. | NULL |
| `ClaimAuditLogs.CorrelationId` | NOT NULL | Background jobs (GL posting, SLA) have no HTTP request. | Keep NOT NULL; jobs generate one correlation id per run. Alternative: NULL, as in [S] §9.8. |
| `Claims.UserCreated` | NOT NULL (other tables NULL) | Every claim is created by a user through FNOL. | Keep NOT NULL as in the diagram. |
| `ClaimDocuments.UploadedByUserId` | NOT NULL ([S]: nullable) | Uploads are always made by an authenticated user. | Keep NOT NULL; domain property becomes non-nullable. |

Columns whose nullability the diagram leaves unstated are taken from [S] §9 (see §4).

### Q9 — Audit log columns and enforcement *(ClaimAuditLogs)*

- **Specified.** The diagram gives `ClaimAuditLogs` `UpdatedAt` and `UserModified`. BR-A-01 and §14.2 say the table
  is append-only: rows are never updated.
- **Options.**
  - **(a)** Keep both columns, always NULL. Matches the diagram but is misleading.
  - **(b)** Omit them. The schema then expresses append-only.
- **Recommendation: (b).**
- **DB-level enforcement.** §14.2 says "no UPDATE or DELETE permissions granted". `DENY` requires a dedicated database
  user, which is environment-specific. I recommend, in addition to an EF save-time guard, an `INSTEAD OF UPDATE,
  DELETE` trigger created in the migration. It raises an error for any update or delete and works in every
  environment.

### Q10 — Domain fields with no column *(ReserveHistory)*

The Phase 1 domain skeleton has three `ReserveTransaction` properties that [S] §9.6 and the diagram don't have:

| Domain property | Recommendation |
|---|---|
| `RequestedAmount` (original Add amount / Adjust target) | **Remove from the domain.** Not in the spec; the delta (`Amount`) plus the balances fully describe the change. |
| `RequiredAuthority` | **Remove from the domain.** It is fully derivable from \|`Amount`\| and the thresholds (BR-R-02); storing it duplicates a rule. |
| `SubmittedAt` | **Remove from the domain**; the `CreatedAt` audit column is the submission time ([S] §9.6 "CreatedAt — Timestamp"). |

- **Alternative.** Add three columns. That extends the schema beyond spec and diagram for no rule that needs them.

### Q11 — Runtime dependencies of the persistence layer *(API composition)*

- **Problem.** The DbContext and audit service need `ICurrentUser` (audit columns, tenant filter) and
  `ICorrelationContext`. Both ports exist, but nothing implements them; that was planned for the auth/API phase. In
  Development, ASP.NET validates the DI graph at startup, so registering persistence without them stops the API from
  starting.
- **Options.**
  - **(a)** Minimal `HttpContext`-based implementations in the API: read the user, role and organisation claims if
    present (no authentication scheme configured yet), and read `X-Correlation-ID` or generate one.
  - **(b)** Don't register persistence in the API yet; use it only from tests. Nothing is integrated at runtime.
- **Recommendation: (a).** These are the "adjustments strictly necessary to integrate the persistence layer". JWT
  validation, mock-login and endpoints stay in Phase 3.

### Q12 — Persistence test strategy

- **Problem.** The domain has no factories or behaviour (Phase 1 skeletons), so tests can't create aggregates through
  the domain API. Docker isn't available here; SQL Server **LocalDB 2019** is.
- **Recommendation.** A new `tests/ClaimsModule.Persistence.IntegrationTests` project. Each run creates a uniquely
  named database (default LocalDB, overridable through `ConnectionStrings__ClaimsDb`), applies the migrations, runs,
  then drops the database. Test data comes from a **test-only builder** that sets private state by reflection, so no
  production code is added for tests. Tests cover:
  - migration applies from scratch, and the seeds are present;
  - repositories load whole aggregates and respect the soft-delete and tenant filters;
  - unique constraints and FKs;
  - row-version conflicts;
  - the claim-number counter is gap-free and concurrency-safe;
  - the audit append-only trigger;
  - audit columns are stamped.
- **Alternative.** EF InMemory/SQLite. Faster, but they can't verify `rowversion`, filtered indexes, `MERGE`, triggers
  or SQL Server types.

---

## 3. Architecture review (Phase 1 vs. this schema)

| Finding | Impact | Handling |
|---|---|---|
| `Policy` belongs to the simulated Policy Administration context, yet `Claims.PolicyId` is a DB foreign key across contexts. | Acceptable while policies are simulated in the same database. With a real external policy system the FK disappears and `PolicyReference` stays the snapshot. | Keep the FK (diagram); document it. |
| `Claims.PolicyNumber` and `ClientName` duplicate `Policies` data. | Intended by [S] §9.1 ("denormalised for display") and modelled by the `PolicyReference` snapshot. | Keep; map `PolicyReference` as an owned value. |
| `ReserveHistory.ClaimId` duplicates `ClaimReserveComponents.ClaimId`. | Intended by [S] §9.6 (query convenience). The aggregate guarantees consistency. A composite FK could enforce it in the DB, but it adds an alternate key for an invariant the aggregate already owns. | Keep two simple FKs as in the diagram. |
| `ClaimReserveComponents.CurrentAmount` duplicates Σ history. | Intended by [S] §9.5; maintained only by the aggregate. A SQL computed column can't aggregate another table. | Keep as a stored column. |
| `ClaimParties` has both `IsActive` and `IsDeleted`. | Different lifecycles: `IsActive` is removal from the claim (business, audited as `PARTY_REMOVED`); `IsDeleted` is record soft delete. | Keep both. |
| `ReserveHistory` has `IsDeleted` although history is append-only. | Harmless; [S] §15.1 applies soft delete to all transaction tables. The domain never deletes history. | Keep. |
| Phase 1 D-13 left the validation-issue storage open. | — | Resolved by Q4. |
| Phase 1 D-08 (counter table) isn't in the diagram. | — | Resolved by Q3. |

No issues were found with the repository abstractions. They exist only for aggregate roots, and the diagram's FKs
follow aggregate boundaries (children → root, cross-aggregate → root id).

## 4. Non-blocking decisions (I'll proceed with these unless you object)

- **`BaseTable`** is the diagram's notation for shared columns (PK `_SequentialGuid` is a placeholder name). It is
  implemented as a convention applied to every entity, **not** as a physical table.
- **Keys.** `uniqueidentifier`, `DEFAULT NEWSEQUENTIALID()`. The domain assigns SQL-Server-ordered sequential GUIDs
  before saving (D-05).
- **Relationships and delete behaviour.**
  - All relationships are one-to-many, except `Claims` 1 : 1 `LossEvents` (enforced by a unique index on
    `LossEvents.ClaimId`; [S] §1.2).
  - FKs inside an aggregate (`Claims` → Parties / RiskObjects / LossEvents, `ClaimReserveComponents` →
    `ReserveHistory`) **cascade**.
  - FKs between aggregates (→ `Claims`, → `Policies`, → `CauseOfLossCodes`) are **NO ACTION**. Rows are only
    soft-deleted, and this also avoids SQL Server's multiple-cascade-path error (`ReserveHistory` has two paths to
    `Claims`).
- **Nullability** not stated in the diagram follows [S] §9. Nullable: `Claims.Severity` (no use case sets it yet),
  `LossEvents.LossLocation`, `ClaimDocuments.Notes`, `ReserveHistory.PostingJobId`.
- **Lengths.** Where the diagram is wider than [S] it wins (`FirstName`/`LastName` 255, `PartyType` 50,
  `RelatedEntityType` 255, `RejectionReason`/`ClosureReason` max). Money is `decimal(19,4)` and timestamps
  `datetimeoffset(7)` in UTC.
- **`Policies.CoverageTypes`** is a JSON array (the diagram allows JSON or a list; JSON maps to an EF primitive
  collection).
- **Value objects:**
  - `Money` → `decimal(19,4)`; `ClaimNumber` and `GlIdempotencyKey` → `nvarchar`;
  - `PolicyReference` → `Claims.PolicyId`/`PolicyNumber`/`ClientName`; `PolicyPeriod` →
    `EffectiveDate`/`ExpirationDate`;
  - `PartyName` → `PartyType`/`FirstName`/`LastName`/`CompanyName`; `ContactDetails` → `Email`/`Phone`.
- **Audit and soft-delete columns** are EF shadow properties stamped by the DbContext (the domain stays free of them).
  A global filter covers `IsDeleted = 0` and the current tenant.
- **Concurrency.** `RowVer rowversion` on `Claims` and `ClaimReserveComponents` (as in the diagram). A change to a
  child bumps the root's version (D-07).
- **Unique constraints:**
  - `Claims(OrganisationId, ClaimNumber)`; `Policies(OrganisationId, PolicyNumber)`; `CauseOfLossCodes(Code)`;
  - `ClaimReserveComponents(ClaimId, Component)`;
  - `ReserveHistory(IdempotencyKey)` and `ReserveHistory(ReserveComponentId, ChangeSequence)`;
  - `LossEvents(ClaimId)`;
  - one primary risk object per claim: a filtered unique index `ClaimRiskObjects(ClaimId) WHERE IsPrimary = 1 AND
    IsDeleted = 0`.
- **Check constraints, for integrity only, not business workflow:** `Policies.ExpirationDate >= EffectiveDate`,
  `ClaimDocuments.FileSizeBytes > 0`, `ReserveHistory.ChangeSequence > 0`.
- **Supporting indexes:**
  - claim-list filters: `Claims(OrganisationId, Status)`, `Claims(AssignedHandlerId)`, `LossEvents(LossDate)`;
  - audit paging and SLA de-duplication: `ClaimAuditLogs(ClaimId, CreatedAt)`,
    `ClaimAuditLogs(ClaimId, EventType, CreatedAt)`;
  - pending approvals: `ReserveHistory(ClaimId, ApprovalStatus)`.
- **Seed data** ([S] §5.5–5.6) through `HasData` for the five policies and ten cause-of-loss codes, using the seeded
  organisation id. Policy status: `POL-2023-000099` is `Expired` ([S] §5.5); `POL-2024-001002` (ended 2026-05-31) is
  also `Expired`; the rest are `Active`.
- **Out of this schema:** Hangfire's tables are created by Hangfire in its own schema in a later phase.
