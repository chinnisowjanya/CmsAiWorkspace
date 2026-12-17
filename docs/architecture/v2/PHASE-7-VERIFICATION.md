# Phase 7 verification — universal generation pipeline

Date: 17 December 2026.
Command: `.\scripts\build.ps1` from the factory root.
Decision: [ADR-020](decisions/ADR-020-universal-generation-pipeline.md).
This file does not replace earlier phase verification files.

## Baseline

Recorded before the code change. Restore succeeded. Build succeeded with 0 warnings and 0 errors in about 6.1 seconds. Tests: **59 passed, 0 failed, 0 skipped**, about 59 seconds.

## Final result

| Step | Result |
|---|---|
| Restore | Succeeded. All projects up to date |
| Build | Succeeded. 0 warnings, 0 errors. About 2.7 seconds |
| Test | **63 passed, 0 failed, 0 skipped**. About 20 seconds |

The 63 tests include the previous 59 and 4 new universal-generation tests. `Requirement_run_waits_for_approval_then_generates_a_project` passed.

## Files created

- `execution-plane/shared/EodbFactory.Domain/ArchitectureBlueprint.cs`
- `execution-plane/shared/EodbFactory.Domain/ValidationReport.cs`
- `execution-plane/orchestration/ArchitecturePlanner.cs`
- `execution-plane/validation-engine/ValidationReporter.cs`
- `execution-plane/infrastructure/ValidationApprovalSchema.cs`
- `infrastructure/database/006_validation_and_approvals.sql`
- `execution-plane/platform-api/Controllers/ValidationController.cs`
- `execution-plane/tests/UniversalGenerationTests.cs`
- `docs/architecture/v2/decisions/ADR-020-universal-generation-pipeline.md`
- `docs/architecture/v2/PHASE-7-VERIFICATION.md`

## Files modified

- `Entities.cs`, `Contracts.cs`, `FactoryDbContext.cs`, `FactoryStore.cs`
- `Orchestrator.cs` / `WorkflowCatalog`
- `AgentRuntime.cs`, `Program.cs`
- `FactoryTests.cs`, knowledge/domain pack test store stubs
- ADR-009, ADR-013, `IMPLEMENTATION-STATUS.md`

`ProjectGenerator` output was not rewritten. The investor pilot workflow step list is unchanged.

## Architecture blueprint

`IArchitecturePlanner` writes `ArchitectureBlueprint` on the universal path. Fields include domain, pack version, technology pack, slice, assumptions, not-generated, decisions, endpoints, and SQL only when the domain is `eodb` and the slice is `investor-application`.

## Validation report

Eleven stages with statuses limited to `Passed`, `Failed`, `Skipped`, and `Unimplemented`. Stored in `ValidationResults` via patch `006`. Acceptance rejects `Failed` rows and requires an acknowledging comment for `Skipped` / `Unimplemented`.

## Universal workflow gates

| Gate | Task |
|---|---|
| Domain | `domain-discovery` when confirmation is pending |
| Requirements | `business-analyst` |
| Architecture | `solution-architect` (no files) |
| Write | `platform.generation-approval` |
| Acceptance | `platform.acceptance` |

## Generation behaviour

- Write approval required before files on the universal path.
- Existing output directories are still not overwritten (`ProjectGenerator` / admission).
- Non-EODB / unimplemented slices do not call the investor generator; stages report `Unimplemented`.
- Investor SQL is absent from non-EODB architecture blueprints.

## API

| Call | Behaviour |
|---|---|
| `POST .../runs?workflow=universal-document-to-project` | Starts the universal workflow |
| `GET /api/projects/{id}/validation` | Eleven-stage report |
| `GET /api/projects/{id}/blueprint` | Stored blueprint document |

No new MCP tools. No shell or SQL execution endpoints.

## Database

Patch `006_validation_and_approvals` adds `ValidationResults` and additive columns on `Approvals`, `Runs`, and `Blueprints`. Patches 002–005 remain. PostgreSQL SQL text uses `IF NOT EXISTS` in the C# apply path for additive columns; PostgreSQL execution was not claimed as tested on this machine.

## Security

- Reference repositories were not modified.
- `generated-projects` in the repository still contains only `.gitkeep`.
- Forbidden product-name scan runs in stage 11 when a tree exists.
- Acceptance does not claim production readiness.

## Deviations

- Modular-monolith scaffold was not built (optional in the roadmap). Non-EODB generation stays `Unimplemented`.
- System steps `platform.generation-approval` and `platform.acceptance` are not in `agents.json`; they are workflow system steps with handlers in `AgentRuntime`.
- Pilot path still uses `SolutionBlueprint` and a single approval.

## Known limitations

- No second domain pack.
- No Java/Python/React packs.
- Scaffold slice not implemented.
- Phase 8 scenario suite was not started.
- `FactoryProject` still has no dedicated mode/domain/technology columns.

## Final run

`.\scripts\build.ps1`: restore up to date, build 0 warnings and 0 errors, tests **63 passed, 0 failed, 0 skipped**.
