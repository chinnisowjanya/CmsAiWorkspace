# Phase 6 verification — technology pack framework and capability registry

Date: 17 December 2026.
Command: `.\scripts\build.ps1` from the factory root.
Decision: [ADR-019](decisions/ADR-019-technology-pack-framework.md).
This file does not replace [PHASE-5-VERIFICATION.md](PHASE-5-VERIFICATION.md) or earlier phase verification files.

## Baseline

Recorded before the code change. Restore succeeded (7 of 8 projects up to date; tests project restored). Build succeeded with 0 warnings and 0 errors in about 34 seconds. Tests: **51 passed, 0 failed, 0 skipped**, about 70 seconds.

## Final result

| Step | Result |
|---|---|
| Restore | Succeeded. All projects up to date |
| Build | Succeeded. 0 warnings, 0 errors. About 10.0 seconds |
| Test | **59 passed, 0 failed, 0 skipped**. About 51 seconds |

## Files created

- `execution-plane/shared/EodbFactory.Domain/TechnologyPackContracts.cs`
- `execution-plane/technology-packs/TechnologyPackLoader.cs`
- `execution-plane/technology-packs/TechnologyCompatibilityService.cs`
- `technology-packs/dotnet/pack.json`
- `execution-plane/platform-api/Controllers/TechnologyPackController.cs`
- `execution-plane/tests/TechnologyPackTests.cs`
- `docs/architecture/v2/decisions/ADR-019-technology-pack-framework.md`
- `docs/architecture/v2/PHASE-6-VERIFICATION.md`

## Files modified

- `execution-plane/shared/EodbFactory.Application/EodbFactory.Application.csproj`
- `execution-plane/platform-api/Program.cs`
- `execution-plane/platform-api/appsettings.json`
- `execution-plane/platform-api/Controllers/KnowledgeContextController.cs`
- `execution-plane/context-assembly/KnowledgeIngestionService.cs`
- `execution-plane/context-assembly/ContextAssembler.cs`
- `execution-plane/shared/EodbFactory.Domain/KnowledgeContext.cs`
- `execution-plane/agents/AgentRuntime.cs`
- `execution-plane/agents/definitions/agents.json`
- `execution-plane/tests/KnowledgeArchitectureTests.cs`
- `docs/architecture/v2/IMPLEMENTATION-STATUS.md`

`ProjectGenerator` was not modified. Domain pack loader behaviour was not rewritten. `requirement-to-project` workflow steps were not changed.

## Technology pack contract

| Concept | Values / fields |
|---|---|
| Maturity | `Draft`, `Pilot`, `Established`, `Deprecated` |
| Capability status | `Implemented`, `Planned`, `Unimplemented`, `Deprecated` |
| Compatibility status | `Compatible`, `Incompatible`, `Unsupported`, `RequiresConfirmation` |
| Manifest | Id, name, version, description, maturity, runtimes, frameworks, databases, architecture patterns, capabilities, manifest location, validation status, guidance paths, validation rules, allowed domain ids |

## Registry implementation

`TechnologyPackLoader` loads `pack.json` under `Factory:TechnologyPackPath` (default `technology-packs`). It rejects duplicate id/version pairs, invalid semantic versions, invalid maturity or capability status, malformed JSON, unsupported technology ids other than `dotnet`, missing guidance files, and paths that escape the factory root. `Implemented` capabilities must name a known implementation component. The only known component in this phase is `ProjectGenerator`.

## Initial .NET pack

| Field | Value |
|---|---|
| Technology id | `dotnet` |
| Version | `1.0.0` |
| Maturity | `Pilot` |
| Runtime | `.NET 10` |
| Frameworks | `ASP.NET Core`, `net10.0` |
| Database | `sqlite` |
| Architecture pattern | `modular-monolith` |
| Allowed domain | `eodb` |
| Manifest | `technology-packs/dotnet/pack.json` |

## Capability implementation status

| Capability | Status | Notes |
|---|---|---|
| `investor-application` | Implemented | Backed by existing `ProjectGenerator` via admission |
| `project-scaffolding` | Planned | Not a standalone generator |
| `api-generation` | Planned | Not a standalone generator |
| `razor-ui-generation` | Planned | Not a standalone generator |
| `database-integration` | Planned | Not a standalone generator |
| `unit-test-generation` | Planned | Not a standalone generator |
| `build-validation` | Planned | Host can run `dotnet test`; not a pack-owned generator |
| `authentication-authorization` | Unimplemented | Pilot emits no auth scheme |
| `integration-test-generation` | Unimplemented | |
| `deployment-configuration` | Unimplemented | |
| `modular-monolith-scaffold` | Unimplemented | |

## Compatibility / admission behaviour

`TechnologyCompatibilityService` requires a confirmed domain pack, a registered technology pack, and an implemented capability. Compatible EODB + .NET + `investor-application` still sets `HumanApprovalRequired` true. `InvestorGenerationAdmission` remains the generation write gate used by the pilot runtime. Model narration cannot mark a planned capability as implemented.

## API / MCP changes

| Call | Behaviour |
|---|---|
| `GET /api/technology-packs` | Lists registered packs |
| `GET /api/technology-packs/{id}` | One pack, or 404 |
| `GET /api/technology-packs/{id}/capabilities` | Capability list with status |
| `POST /api/technology-packs/compatibility` | Structured compatibility result |

No new MCP tools. No SQL, shell, or filesystem tools were added.

## Agent and context permission changes

Agent knowledge class permissions are unchanged. `domain-discovery` remains document-only. `solution-architect` may inspect domain and technology metadata in its output and may receive selected technology knowledge. `platform.project-generator` receives document and selected technology classes only. Pilot context assembly defaults technology to `dotnet` `1.0.0` when `UsePilotEodbScope` is true. Public context assembly still requires an explicit technology id. Technology knowledge registration now requires a registered pack version.

## Database / migration changes

None. No technology-pack table was added. Patches 002–005 are unchanged.

## Security verification

- Pack guidance paths must stay under the factory root.
- Secrets are still rejected at knowledge registration and redacted in context bundles.
- Reference repositories were not modified by this phase. On this machine the configured reference roots were not present; the factory did not create or write them.
- `generated-projects` still contains only `.gitkeep`.
- Generation still requires named human approval at `solution-architect`.

## Investor pilot regression

`Requirement_run_waits_for_approval_then_generates_a_project` remains in the suite. The workflow still stops at `WaitingForApproval`, then generates after approval. `PILOT-EODB` is written under the test temporary directory and its `dotnet test` is asserted by that test.

## Deviations from existing ADRs

See [ADR-019](decisions/ADR-019-technology-pack-framework.md). Main points: maturity vocabulary differs from the earlier `supported` / `specified-not-implemented` labels; pack interface does not own `GenerateAsync` yet; technology knowledge registration requires a registered pack.

## Known limitations

- Only `dotnet` `1.0.0` is registered.
- Only `investor-application` is implemented.
- Technology selection does not start generation.
- `FactoryProject` still has no technology column.
- No universal workflow.
- No second domain pack.
- Phase 7 was not started.

## Final run

`.\scripts\build.ps1` after Phase 6: restore up to date, build 0 warnings and 0 errors in about 10.0 seconds, tests **59 passed, 0 failed, 0 skipped**, about 51 seconds. The 59 tests include the previous 51 and 8 new technology-pack tests. `Requirement_run_waits_for_approval_then_generates_a_project` passed, including `dotnet test` on the generated `PILOT-EODB` solution in the test output directory.
