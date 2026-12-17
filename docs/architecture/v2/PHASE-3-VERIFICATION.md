# Phase 3 verification — universal kind and domain classification

Date: 16 December 2026.
Command after the change: `.\scripts\build.ps1`.
SDK: .NET 10.0.401.
Pre-change baseline: [BASELINE-VERIFICATION.md](BASELINE-VERIFICATION.md), section "Phase 3 pre-implementation baseline". That run was 32 passed, 0 failed, 0 warnings. Phase 1 and Phase 2 records were not replaced.

## Differences found before the change

- ADR-012 names `UniversalKind` and `DomainClassification` and does not list kind values. Document 06 lists eight kinds.
- `RequirementPipeline.Classify` mixed universal labels and EODB labels. `EodbDomainPack.Classify` returned that string, so a domain result could be `integration` or `non-functional`.
- `RequirementRecord` had statement status and one `Classification` string. It had no kind and no pack identity.
- The pilot workflow does not select a pack. Startup already requires `eodb` `1.0.0` for the host. `Find` already returns null for an unknown id.
- Document 06's phrase "shall/must that constrains a decision" would assign `BusinessRule` to ordinary obligations and leave `Functional` unused. The smaller rule is in [ADR-016](decisions/ADR-016-universal-kind-and-domain-classification.md).
- Priority and an implementation-state field are not on the record. They were not added.

## Files created

- `execution-plane/shared/EodbFactory.Domain/UniversalKind.cs`
- `execution-plane/infrastructure/RequirementClassificationSchema.cs`
- `infrastructure/database/003_requirement_kind_and_domain.sql`
- `execution-plane/tests/UniversalClassificationTests.cs`
- `docs/architecture/v2/decisions/ADR-016-universal-kind-and-domain-classification.md`
- `docs/architecture/v2/PHASE-3-VERIFICATION.md`

## Files modified

- `execution-plane/shared/EodbFactory.Domain/Entities.cs`
- `execution-plane/shared/EodbFactory.Domain/Contracts.cs`
- `execution-plane/document-intelligence/RequirementTextExtractor.cs`
- `execution-plane/requirement-engine/RequirementPipeline.cs`
- `execution-plane/domain-packs/DomainPackLoader.cs`
- `execution-plane/infrastructure/FactoryDbContext.cs`
- `execution-plane/infrastructure/RequirementStatementSchema.cs`
- `execution-plane/platform-api/Program.cs`
- `execution-plane/agents/AgentRuntime.cs`
- `execution-plane/agents/definitions/agents.json`
- `execution-plane/mcp-servers/McpHost.cs`
- `execution-plane/tests/FactoryTests.cs`
- `execution-plane/tests/StatementStatusTests.cs`
- Architecture notes: `IMPLEMENTATION-STATUS.md`, `BASELINE-VERIFICATION.md`, `README.md`, `03`, `04`, `06`, `10`, `12`, `13`, `14`, `15`, and ADR-012.

`ProjectGenerator`, `InvestorGenerationAdmission`, `WorkflowCatalog`, and the catalogue file were not edited. The agent count was not edited.

## UniversalKind

The stored names are `NonFunctional`, `Integration`, `Security`, `Data`, `Workflow`, `BusinessRule`, `Functional`, and `Unknown`.

`UniversalKindAssessor` checks, in that order: non-functional wording or an `NFR` marker; `integrat` or "external system"; authentication, authorization, audit, encryption, or personally identifiable; field, record, or report; approval, routing, or "status change"; a `BR` marker or the phrase "business rule"; shall or must; otherwise `Unknown`.

A recommendation without shall or must is `Unknown`. An unresolved vague sentence stays `Unresolved` and can be `Unknown`. Those two fields are written by different methods.

## DomainClassification

The universal record does not contain an EODB module enum. Domain classification is:

- `DomainPackId`
- `DomainPackVersion`
- `DomainLabel`

For the pilot, the pack is `eodb` `1.0.0`. Labels written by the pack are `common-eodb`, `state-specific`, or `department-specific`. The 13 catalogue keys are unchanged and still come from `knowledge-base/eodb-module-catalog.json`. `department-specific` still does not fire because those two keys are absent.

`DomainPackLookup.Classify` uses `Find`. A healthcare id returns null. It does not call the EODB pack.

## Responsibility split

| Step | Owner | Writes |
|---|---|---|
| Pilot string | `RequirementPipeline.Classify` | `Classification` |
| Universal kind | `UniversalKindAssessor` | `UniversalKind` |
| Domain label | `EodbDomainPack.Classify` after `Require("eodb", "1.0.0")` | `DomainPackId`, `DomainPackVersion`, `DomainLabel` |
| Statement status | `StatementAssessor` | status, evidence, review |
| Module key | Catalogue match already used by the pilot | `ModuleKey` |

Changing kind does not change status, label, or module. Changing the label does not change kind.

## Persistence

`Program.cs` runs `RequirementStatementSchema` and then `RequirementClassificationSchema` after `EnsureCreated`. Patch id `003_requirement_kind_and_domain` adds four nullable text columns. The same statements are in `003_requirement_kind_and_domain.sql`. The patch does not update rows and does not convert a null statement status.

Tests covered a fresh SQLite file, a Phase 2-shaped SQLite file whose row kept `Explicit`, `Rejected`, `common-eodb`, `investor-registration`, and `line 4` while kind and domain label stayed null, and a stored kind `InvestorRegistration`, which failed to read. PostgreSQL SQL text uses `ADD COLUMN IF NOT EXISTS ... text NULL` and contains no `DROP`. No PostgreSQL server was executed.

`data/factory.db` was not present and was not created by the tests. `generated-projects` still contains only the `.gitkeep` from 11 December 2026.

## API and agents

`RequirementRecord` is the API body. `universalKind` uses the same string converter as statement status. Extract, summarise, map, and architect review output include the kind and the pack fields beside status. Blueprint module selection still uses `ModuleKey` of generation-input rows.

`classify_requirements` still returns `classification`, `module`, and `confidence`. It also returns `universalKind`, `domainPackId`, and `domainLabel`.

Agent definitions remain 15. The extraction description and the narration system prompt say a universal kind is not a module. No agent was added. The model still does not write requirement rows.

## EODB regression

`Requirement_run_waits_for_approval_then_generates_a_project` passed. The investor sentence is `Explicit`, `Functional`, pack `eodb` `1.0.0`, label `common-eodb`, module `investor-registration`. The vague fee sentence is `Unresolved` and `Unknown`. The inferred actor row is `Unknown` with no domain label and is not accepted. The generated `PILOT-EODB` solution still passed `dotnet test` inside that test. Workflow steps and the single `solution-architect` approval were not edited. Suggested and inferred acceptance rules were not edited.

## Test results

| Step | Result |
|---|---|
| Restore | Succeeded. Projects were up to date |
| Build | Succeeded. 0 warnings, 0 errors. About 4.1 seconds |
| Test | 37 passed, 0 failed, 0 skipped. About 18 seconds |

The first post-change run failed one existing persistence test: the Phase 2 fixture applied only patch `002`, then EF selected `DomainLabel`. The fixture now applies patch `003` before that read, which is the startup order. The legacy assertions stayed: null status is not `Explicit`, and the original key, module, and locator remain. The second run is the result above.

## Source isolation

The factory did not write to the six reference repositories. After the suite, `git status --porcelain` was empty and `git rev-parse --short HEAD` was:

| Path | HEAD |
|---|---|
| `D:\TGIPASSV1` | `f216886` |
| `D:\UPSWSAPI` | `09b41dd4` |
| `D:\MIPA` | `89e29a54` |
| `D:\TTAPV1` | `45d456f` |
| `D:\TGIndustries` | `39d0865` |
| `D:\TGIPASS\UPSWS3.0` | `620ab448e` |

Those commands were status and rev-parse only. `D:\TGIPASS\UPSWS3.0` remains the external pull recorded in the Phase 2 verification. This increment did not edit it.

## Known limitations

- The pilot still requires `eodb` `1.0.0`. It does not discover a domain.
- `DomainLabel` null and `Classification` `new-functionality` can appear on the same row.
- `department-specific` still does not fire.
- Priority and implementation state are not stored.
- The pilot gate still allows generation when an unresolved row is present.
- Inferred actor rows are `Unknown` and have no domain label.
- Re-analysis still replaces requirement rows. Review carry-forward is unchanged and does not key on kind.

## Deviations

Recorded in [ADR-016](decisions/ADR-016-universal-kind-and-domain-classification.md).

## Recommended next phase

Domain discovery, as Phase 4 in the roadmap: a detector, confirmation, and the `domain-discovery` agent. Do not start it until a person approves it. Do not register a second pack or `universal-document-to-project` as part of that approval unless the request says so.
