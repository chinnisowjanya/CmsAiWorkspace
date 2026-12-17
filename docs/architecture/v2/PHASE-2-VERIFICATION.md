# Phase 2 verification — requirement statement status

Date: 16 December 2026.
Command after the change: `.\scripts\build.ps1`.
SDK: .NET 10.0.401.
Pre-change baseline: [BASELINE-VERIFICATION.md](BASELINE-VERIFICATION.md), section "Phase 2 pre-implementation baseline". That run was 23 passed, 0 failed, 0 warnings. The Phase 1 historical baseline was not replaced.

## Differences found before the change

- `RequirementRecord` had no status. `Classification` was one string. `Ambiguous` and `GapReason` were separate.
- Requirements are columns on the EF `Requirements` table. `EnsureCreated` does not alter an existing file. `001_factory.sql` creates only `knowledge_chunks`.
- The extractor kept numbered lines and shall, must, should, or will. It did not keep a recommendation that lacked those verbs.
- Agent narration does not create requirement rows. Prompt markdown files are not loaded. The live text is `agents.json` and the narration system prompt.
- `requirement-to-project` has one approval. The sample SRS includes "Fees should be reasonable etc.", and the pilot still generates after approval.
- ADR-012 differed from the phase instructions on null-as-Explicit, universal kind, the first inference rule, and rewriting an accepted inference to `Explicit`. Those differences are [ADR-015](decisions/ADR-015-requirement-statement-status.md).

## Files created

- `execution-plane/shared/EodbFactory.Domain/StatementStatus.cs`
- `execution-plane/shared/EodbFactory.Domain/StatementAssessor.cs`
- `execution-plane/infrastructure/RequirementStatementSchema.cs`
- `infrastructure/database/002_requirement_statement_status.sql`
- `execution-plane/tests/StatementStatusTests.cs`
- `docs/architecture/v2/decisions/ADR-015-requirement-statement-status.md`
- `docs/architecture/v2/PHASE-2-VERIFICATION.md`

## Files modified

- `execution-plane/shared/EodbFactory.Domain/Entities.cs`
- `execution-plane/shared/EodbFactory.Domain/Contracts.cs`
- `execution-plane/document-intelligence/RequirementTextExtractor.cs`
- `execution-plane/requirement-engine/RequirementPipeline.cs`
- `execution-plane/infrastructure/FactoryDbContext.cs`
- `execution-plane/infrastructure/FactoryStore.cs`
- `execution-plane/platform-api/Program.cs`
- `execution-plane/platform-api/Controllers/FactoryControllers.cs`
- `execution-plane/agents/AgentRuntime.cs`
- `execution-plane/agents/definitions/agents.json`
- `execution-plane/tests/FactoryTests.cs`
- `execution-plane/tests/DomainPackTests.cs`
- `execution-plane/tests/EodbFactory.Tests.csproj`
- Architecture notes: `IMPLEMENTATION-STATUS.md`, `BASELINE-VERIFICATION.md`, `README.md`, `06`, `10`, `12`, `14`, `15`, and ADR-012.

`ProjectGenerator` was not edited. The workflow catalog was not edited. The agent count was not edited.

## Data contract

`StatementStatus` is `Explicit`, `Inferred`, `Suggested`, or `Unresolved`. `StatementReviewState` is `Accepted` or `Rejected`. Both are nullable. JSON and the database store the names, not numbers. `Gold`, `explicit`, `Approved`, and a JSON number are rejected. A payload without `statementStatus` deserializes as null and does not become `Explicit`.

The same record keeps `Id`, `RequirementKey`, `Text`, `Classification`, `SourceDocument`, and `SourceLocator`. Evidence for a stated sentence is that sentence. The locator is the one the document extractor already produced (`line`, `row`, `paragraph`, sheet row, or `page`). A missing locator stays empty.

## Status assignment

| Example | Status | Why |
|---|---|---|
| "The investor shall register with name, email and mobile before applying." | `Explicit` | The sentence is in the document at a recorded line. The quote equals the text |
| "The document names the actor \"investor\" for REQ-…-0001." | `Inferred` | Rule `actor-named-in-statement`. Evidence is the explicit sentence and its key |
| "It is recommended that the office keep a paper copy of the submitted application." | `Suggested` | Recommendation wording, no shall or must. Review starts empty |
| "Fees should be reasonable etc." | `Unresolved` | Vague wording and should without shall or must. `clarificationNeeded` asks the stakeholder. Classification is still set |

A model claim of `Explicit` whose quote is not in the document becomes `Unresolved` with rule `rejected-model-claim`. The pipeline does not ask a model for status. `AI:AllowExternalSourceTransmission` was not changed.

## Persistence

New databases get the columns from `EnsureCreated`. Existing databases get eight nullable text columns from `RequirementStatementSchema.ApplyAsync`, which `Program.cs` runs after `EnsureCreated`. The same statements are in `002_requirement_statement_status.sql`.

Tests covered a fresh SQLite file, an SQLite file created with the previous `Requirements` columns and one legacy row, and a stored value `Gold`. The legacy row kept its id, key, text, module, document, and `line 4`, and its status stayed null. `Gold` failed to read. The tests used temp files. They did not delete `data/factory.db`. `generated-projects` still contains only the `.gitkeep` from 11 December 2026.

PostgreSQL uses `ADD COLUMN IF NOT EXISTS ... text NULL` when the provider name contains `Npgsql`. No PostgreSQL server is configured in the test host, so that statement was checked as SQL text and was not executed.

## Approval behaviour

`requirement-to-project` still stops only at `solution-architect`. That approval does not set `StatementReview`. A rejected suggestion stayed `Suggested` and `Rejected` after approval. An inferred row stayed `Inferred` until a separate review call set `Accepted`, and the status remained `Inferred`. Accepting an explicit or unresolved row returns HTTP 400.

Unaccepted suggestions and inferences are omitted from the blueprint module list. `Explicit` and `Unresolved` rows remain, so the investor slice still receives the sentences it received before.

## Test results

| Step | Result |
|---|---|
| Restore | Succeeded. Projects were up to date |
| Build | Succeeded. 0 warnings, 0 errors. About 4.2 seconds |
| Test | 32 passed, 0 failed, 0 skipped. About 24 seconds |

`Requirement_run_waits_for_approval_then_generates_a_project` passed, including `dotnet test` of `PILOT-EODB`. The new tests cover serialization, legacy JSON, assignment, model claims, human review, recommendation extraction, fresh SQLite, legacy SQLite, invalid stored status, and the review route beside the architect approval.

## Source isolation

The factory did not write to the six reference repositories. After the suite:

| Path | HEAD | Worktree |
|---|---|---|
| `D:\TGIPASSV1` | `f216886` | Clean. Same as the Phase 1 baseline |
| `D:\UPSWSAPI` | `09b41dd4` | Clean |
| `D:\MIPA` | `89e29a54` | Clean |
| `D:\TTAPV1` | `45d456f` | Clean |
| `D:\TGIndustries` | `39d0865` | Clean |
| `D:\TGIPASS\UPSWS3.0` | `620ab448e` | Clean |

`D:\TGIPASS\UPSWS3.0` is not the Phase 1 fingerprint. Its reflog shows `pull` at 16:43 on 16 December 2026, fast-forward from `23e82e050` to merge `620ab448e` by Sangem1985. The factory commands were `git status` and `git rev-parse` only. The previous dirty `launchSettings.json` is no longer in that worktree. This increment did not edit that file.

## Known limitations

- The pilot gate does not refuse generation because an unresolved row exists.
- Catalogue miss and state-specific cite gaps still use `GapReason`. They do not by themselves set `Unresolved`.
- `department-specific` still does not fire.
- Re-analysis keeps a review only when the text, document, locator, status, and evidence key match. It does not version the requirement set or invalidate the architect approval.
- Universal kind is not implemented.

## Deviations

Recorded in [ADR-015](decisions/ADR-015-requirement-statement-status.md).
