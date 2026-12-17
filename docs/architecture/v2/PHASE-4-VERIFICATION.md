# Phase 4 verification — domain discovery

Date: 16 December 2026.
Command after the change: `.\scripts\build.ps1`.
SDK: .NET 10.0.401.
Pre-change baseline: [BASELINE-VERIFICATION.md](BASELINE-VERIFICATION.md), section "Phase 4 pre-implementation baseline". That run was 37 passed, 0 failed, 0 warnings. Phase 1, Phase 2, and Phase 3 records were not replaced.

## Differences found before the change

- ADR-007 adds `domain-discovery` and says the pilot workflow does not include it. Health was hardcoded to 15 definitions.
- Document 07 loads a pack without confirmation when the score is high enough. That continuation is the universal workflow. This phase was told not to register that workflow, and to require a person even when confidence is high.
- Document 07 scores established packs. The only pack is `eodb`. A banking document would have no candidate unless the core can name a domain that has no pack.
- `FactoryProject` has no domain column. ADR-008, which would add one, was not in this phase.
- `ApproveAsync` is the architect gate. Using it for domain confirmation would couple the two decisions.

The smaller compatible reading is [ADR-017](decisions/ADR-017-domain-discovery.md).

## Files created

- `execution-plane/shared/EodbFactory.Domain/DomainDiscovery.cs`
- `execution-plane/domain-discovery/DomainSignalCatalog.cs`
- `execution-plane/domain-discovery/DomainDetector.cs`
- `execution-plane/domain-discovery/DomainDiscoveryService.cs`
- `execution-plane/infrastructure/DomainDiscoveryStore.cs`
- `execution-plane/infrastructure/DomainDiscoverySchema.cs`
- `infrastructure/database/004_domain_discovery.sql`
- `execution-plane/tests/DomainDiscoveryTests.cs`
- `docs/architecture/v2/decisions/ADR-017-domain-discovery.md`
- `docs/architecture/v2/PHASE-4-VERIFICATION.md`

## Files modified

- `execution-plane/shared/EodbFactory.Domain/Entities.cs` was not given new project columns. The discovery entity is in `DomainDiscovery.cs`.
- `execution-plane/infrastructure/FactoryDbContext.cs`
- `execution-plane/platform-api/Program.cs`
- `execution-plane/platform-api/Controllers/FactoryControllers.cs`
- `execution-plane/shared/EodbFactory.Application/EodbFactory.Application.csproj`
- `execution-plane/agents/AgentCatalogLoader.cs`
- `execution-plane/agents/AgentRuntime.cs`
- `execution-plane/agents/definitions/agents.json`
- `execution-plane/tests/FactoryTests.cs`
- Architecture notes: `IMPLEMENTATION-STATUS.md`, `BASELINE-VERIFICATION.md`, `README.md`, `03`, `07`, `08`, `12`, `14`, `15`, and ADR-007.

`WorkflowCatalog`, `ProjectGenerator`, `InvestorGenerationAdmission`, `RequirementPipeline.Classify`, and the EODB catalogue file were not edited.

## Discovery contract

`DiscoveryStatus`, `PackAvailability`, and `ConfirmationStatus` are separate enums. Evidence matches record the domain id, the matched term, strong or weak, the upload name, and the locator. They do not record a stored file path. `IdentityVerified` is false. `Generation` says discovery does not authorize code generation.

## Detection

`DomainSignalCatalog` holds strong phrases and weak words for `eodb`, `banking`, `healthcare`, `erp`, `education`, and `logistics`. The score uses distinct non-overlapping phrases. A single generic word such as application, account, patient, payment, or department does not identify a domain. The same phrase repeated does not increase the score. The model is not asked for a confidence number.

## Confidence and margin

Defaults remain `0.75` and `0.10` in `appsettings.json`. The detector reads `DomainDiscoveryOptions`. A value outside 0 to 1 fails `EnsureValid`. High confidence needs the threshold, the margin, and at least two distinct signals. Otherwise the leading identified domain is low confidence, or the result is ambiguous or inconclusive.

## Human confirmation

Routes:

| Method | Path |
|---|---|
| POST | `/api/projects/{projectId}/domain-discovery` |
| GET | `/api/projects/{projectId}/domain-discovery` |
| POST | `/api/projects/{projectId}/domain-discovery/{discoveryId}/confirm` |
| POST | `/api/projects/{projectId}/domain-discovery/{discoveryId}/reject` |
| POST | `/api/projects/{projectId}/domain-discovery/{discoveryId}/reassess` |

Confirm requires a non-empty actor label and an identified candidate whose pack `Find` returns. An unsupported id is rejected and does not call the generator. Repeating the same confirm or reject does not change the timestamp. Starting discovery again does not replace a confirmed or rejected row. Reassessment keeps that row and opens a new pending result. Confirming the old id returns HTTP 400.

## Pack resolution

`eodb` `1.0.0` is reported from the registry, with maturity `Established` and slice `investor-application` `Implemented`. Healthcare, banking, ERP, education, and logistics stay unsupported. An empty registry does not substitute `eodb`.

## Agent registration

`agents.json` has 16 definitions. The original 15 ids are still present. `domain-discovery` has no tools. Health no longer checks the number 15. It checks unique ids against the configured handler set. The agent is not a step of `requirement-to-project`.

## Database

Patch `004_domain_discovery` creates `DomainDiscoveries` when the table is missing. It does not alter requirement rows. A test dropped only that table from a current SQLite file, applied the patch, and read back an existing requirement's statement status, universal kind, domain label, and locator. PostgreSQL SQL uses `CREATE TABLE IF NOT EXISTS` and contains no `DROP`. It was not executed. `data/factory.db` was not present. `generated-projects` still contains only the `.gitkeep` from 11 December 2026.

## Regression

`Requirement_run_waits_for_approval_then_generates_a_project` passed, including `dotnet test` of `PILOT-EODB`. The workflow step list and the single `solution-architect` approval were not edited. Discovery tests asserted that no `DISC-EODB` directory was created.

## Test results

| Step | Result |
|---|---|
| Restore | Succeeded. Projects were up to date |
| Build | Succeeded. 0 warnings, 0 errors. About 23.9 seconds |
| Test | 44 passed, 0 failed, 0 skipped. About 36 seconds |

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

Those commands were status and rev-parse only.

## Known limitations

- The pilot does not read the discovery decision. Confirming `eodb` does not start investor generation.
- The signal lexicon is a fixed list. It is not learned and it is not a pack.
- A single strong phrase stays low confidence even when it is the only candidate.
- `department-specific` still does not fire.
- The supplied actor name is not an authenticated identity.
- Knowledge-class filters and context assembly were not added.

## Deviations

Recorded in [ADR-017](decisions/ADR-017-domain-discovery.md).

## Recommended next phase

Phase 5 in the roadmap: knowledge classes, retrieval filters, and a per-task context bundle. Do not start it until a person approves it. Do not register `universal-document-to-project`, a second domain pack, or a generator for healthcare, banking, ERP, education, or logistics as part of that approval unless the request says so.
