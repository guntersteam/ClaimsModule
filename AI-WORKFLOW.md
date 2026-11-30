# AI Workflow

How AI was used to build the Claims Module, what it produced, where it went wrong and how that was fixed.

## 1. Tools

| Tool | Used for |
|---|---|
| **Claude Code** (desktop app, Code tab) | Main tool for the whole project: spec analysis, architecture, backend, database, frontend, tests, documentation. It works as an agent in the repository: reads files, runs `dotnet`/`npm`/tests, edits code. |

## 2. Workflow structure

### Phased development instead of one big prompt

The first attempt was a single prompt covering analysis, architecture and implementation. The AI produced far more
than the foundation stage needed (DbContext, use cases, query services), so the work was restarted as **four strictly
scoped phases**, each started by its own detailed prompt:

| Phase | Prompt goal | Output |
|---|---|---|
| 1. Domain & architecture | Analyse the spec, design the DDD model and Clean Architecture, clean the repo of out-of-scope code | `ARCHITECTURE.md`, `docs/domain-analysis.md`, domain skeletons, architecture tests |
| 2. Database & persistence | Validate the provided DB diagram against the domain, then implement it | EF Core configurations, migrations, seed data, repositories, persistence tests |
| 3. Backend application | Handlers, business rules, Hangfire jobs, API | Commands/queries, jobs, controllers, auth, idempotency, API integration tests |
| 4. Angular frontend | SPA on top of the existing API | Angular app, Vitest and Playwright tests |

### Fixed structure of each phase

1. **Review first, no code.** Every prompt listed exactly what to read before writing anything.
2. **Analysis and plan** as a document in `docs/` (`*-implementation-plan.md`, `database-schema-review.md`).
3. **Clarifying questions.** The AI had to ask instead of assuming. Questions came as multiple choice with a
   recommended option; I either picked one or wrote my own decision.
4. **Implementation**, then **verification**: build, tests, starting the real host. The prompts said not to claim
   anything was verified without running it.
5. **Final report and stop.** The AI had to stop after the phase; I reviewed the diff and committed myself
   ("Not yet" whenever I wasn't ready to commit).

### Context-loading strategy

- **Source documents attached directly**: `Claims_Module_Candidate_Specification.docx`, `Tech-assesment.docx`,
  `database_tables_and_relationships.txt`.
- **Decision registers.** Every answered question got an id (Q-01…Q-46, P3-1…P3-7, F-1…F-5) and was recorded in the
  docs, so later phases could refer to them instead of re-discussing.
- **Explicit constraints in every prompt**: don't invent requirements, don't redesign approved architecture, don't
  change backend contracts in the frontend phase without approval, keep the existing conventions.

### Iteration

Short follow-up prompts corrected the direction between phases, for example:
- *"Strip to skeletons"* — the AI kept a full domain model with behaviour in Phase 1 and asked whether that was OK;
  I had it cut back to types only, as the phase scope required.

## 3. Example prompts

**1. Phase 1 — domain analysis with scope control**

> "For this phase, your task is strictly limited to analyzing the business domain, reviewing the existing
> specifications, and designing the foundational backend architecture… Do not proceed with database implementation
> or actual business functionality."

*Purpose:* get a solid domain model and architecture before any code, and make the AI remove the out-of-scope code
from the first attempt ("If a file's purpose is unclear, preserve it and report it instead of deleting it").
*Result:* `ARCHITECTURE.md`, a register of 46 spec issues and a clean repository with layer-dependency tests.

**2. Phase 2 — validate the DB diagram instead of translating it**

> "Do not blindly translate the provided database diagram into database tables. First, verify that the proposed
> schema accurately represents the business domain and is consistent with the previously designed architecture."

*Purpose:* the provided diagram was a source of truth that could be wrong. *Result:* 12 schema questions, e.g. a
typo in a relationship (`CossOfLossCodes`), `OrganisationId` missing on most tables, no storage for gap-free claim
numbers or validation issues, an append-only audit table that had `UpdatedAt`/`UserModified` columns.

**3. Phase 3 — implement on top of existing code**

> "Do not assume that a feature is missing just because it is not immediately visible. Trace the existing
> implementation before deciding what needs to be added or changed."

*Purpose:* stop the AI from duplicating existing components. *Result:* a gap analysis first, then 7 decisions
(P3-1…P3-7) on the hard parts: tenant fan-out for jobs, lost GL enqueue (recovery sweep instead of an outbox),
`Idempotency-Key` storage, Hangfire storage.

**4. Answering a clarifying question with my own domain decision (reserve semantics, Q-09)**

> "In the API request, amount is always positive… Add: balance += amount. Adjust: amount is the new target balance;
> delta = target − current balance… Reverse: no amount; delta = −current balance… The authority threshold applies to
> |delta| of the transaction, not to the running total."

*Purpose:* the spec didn't define Add/Adjust/Reverse. None of the AI's options matched the business meaning, so I
wrote the rules myself; the AI then implemented and tested them.

**5. Phase 4 — frontend with verification rules**

> "Do not claim verification without running tests." / "GL 'Posted' must be awaited by polling the UI/API, not with
> fixed sleeps." / "Make the base URL configurable so the same suite can be run as a smoke test against the deployed
> Azure app."

*Purpose:* get end-to-end tests that are reliable and reusable against Azure, not just written.

## 4. AI-generated vs. manual work

| Generated by AI (reviewed by me) | Done or refined manually |
|---|---|
| Spec analysis and the issue register | All decisions on spec conflicts and gaps (Q/P3/F registers) |
| Domain model, aggregates, value objects, events | Phase boundaries, prompts and acceptance of each phase |
| EF Core configurations, migrations, seed data | Code review of every phase and all commits |
| Commands, queries, validators, Hangfire jobs, API, auth, idempotency | Restructuring into one type per file with folder-matching namespaces |
| Angular SPA (list, FNOL wizard, claim detail tabs) | Document storage fix (reads after a provider switch) |
| Unit, architecture, integration and Playwright tests | Phone number validation (backend + form) |
| CI workflow, design documents | Approver label fix on the reserves tab |
| | Azure resources and the deploy pipeline (and its hotfixes) |

## 5. Cases where AI output was wrong or suboptimal

### 5.1 Documents became unreadable after switching storage provider

- **Problem.** Documents could be stored locally or in Azure Blob (`Storage:Provider`). The AI-generated code
  resolved the storage service from the *current* setting for both writes and reads. After switching to `AzureBlob`
  for the Azure deployment, every document uploaded earlier with the local provider could no longer be opened.
- **Fix**. Added `ClaimDocuments.StorageProvider` (a migration sets existing rows to `LocalFileSystem`)
  and an `IStorageServiceResolver`: new files go to the configured provider, reads go to the provider recorded on the
  document. Documents whose storage isn't configured are listed without a download link instead of failing the
  whole request.

### 5.2 Project structure: several types per file

- **Problem.** To move fast, the AI grouped many types into large files: `Ports.cs` with all application interfaces,
  `ClaimLifecycle.cs` / `ClaimMaintenance.cs` with several commands and handlers each, `Authentication.cs` with
  options, token issuer and DI setup, combined controller files (`ReservesAndDocumentsControllers.cs`). Namespaces
  didn't match folders. Hard to navigate and review.
- **Fix**. Restructured into one top-level type per file, vertical slices
  `<Feature>/Commands|Queries/<UseCase>/` (command + validator + handler together), separate `Contracts/` for API
  requests, one controller per resource, namespaces matching folders.

### 5.3 Phone number was not validated

- **Problem.** Party phone numbers only had a length check in the domain, the FluentValidation rule and the Angular
  form, so any text (e.g. `"abc"`) was accepted as a phone number.
- **Fix** (`e9aec06`). Added a phone pattern (7–15 digits, optional `+`, spaces, dashes and brackets) as one regex in
  `ContactDetails`, reused by the domain check and the FluentValidation rule, and matching validation with an error
  message in the party form.

### 5.4 Smaller issues

- **Approver label.** The authority indicator said "Supervisor approval required" for amounts a Manager can also
  approve; changed to "Supervisor or Manager approval required" .
- **Library versions.** The AI first proposed AutoMapper 14 to avoid a license, although it has three known
  high-severity vulnerabilities. It noticed this itself during package restore and asked; I chose the patched 15.1.4
  with a (free-tier) license key.

## 6. Honest assessment

**Where AI helped most**

- **Spec analysis.** Reading two specs and a DB diagram side by side and finding conflicts (Draft vs 422 on intake,
  SLA status vs "don't change status", undefined reserve semantics, diagram typos). This would have taken much longer
  by hand, and the multiple-choice questions made decisions quick.
- **Volume of consistent code.** EF configurations, DTOs, validators, controllers, Angular forms and services —
  large amounts of code that follow one pattern.
- **Tests and verification.** Domain, architecture, persistence, API integration and Playwright tests, run after
  every change. Running them, and starting the real host, caught real bugs during development
- **Documentation.** Architecture and implementation docs kept up to date with the code.

**Where AI needed the most supervision**

- **Scope.** Without strict phase boundaries it built too much at once.
- **Edge cases outside the spec** and **code organisation conventions**.
- **Domain decisions.** The AI raised good questions, but answers like the reserve semantics had to come from me.

**Overall:** AI sped up the work several times over, mostly in analysis, boilerplate and tests. The quality came from
the process around it: phased prompts, mandatory questions instead of assumptions, running tests, and reviewing every
diff before committing.
