# Phase 8 verification — generic .NET scaffold generator

Date: 17 December 2026.
Command: `.\scripts\build.ps1` from the factory root.
Decision: [ADR-021](decisions/ADR-021-generic-dotnet-scaffold-generator.md).
This file does not replace earlier phase verification files.

## Baseline

Recorded before the Phase 8 code change (Phase 7 final). Restore succeeded. Build succeeded with 0 warnings and 0 errors. Tests: **63 passed, 0 failed, 0 skipped**.

## Final result

| Step | Result |
|---|---|
| Restore | Succeeded. All projects up to date |
| Build | Succeeded. 0 warnings, 0 errors. About 3.8 seconds |
| Test | **74 passed, 0 failed, 0 skipped**. About 46 seconds |

The 74 tests include the previous 63 and 11 new Phase 8 scaffold/admission/scenario tests (scenarios A–J plus eodb-scaffold rejection and investor pilot regression).

## Discrepancy note (docs vs code at start of Phase 8)

ADR-020 and Phase 7 status described `modular-monolith-scaffold` as unimplemented. That matched `technology-packs/dotnet/pack.json` before this phase. Phase 8 implements the generator and marks the capability `implemented` only after build/test evidence.

## Generator architecture

| Piece | Location |
|---|---|
| Contracts | `ScaffoldGeneration.cs` (`IGenericApplicationScaffoldGenerator`, request/result/manifest/trace) |
| Admission | `ScaffoldGenerationAdmission.cs` |
| Generator | `GenericDotNetScaffoldGenerator.cs` |
| Runtime branch | `AgentRuntime.GenerateAsync` → scaffold when slice is `modular-monolith-scaffold`; investor path unchanged |
| DI | `Program.cs` registers admission + scaffold generator |

The investor `ProjectGenerator` is not replaced. EODB `investor-application` continues to use it.

## Input / output contracts

**Request** includes factory project id, confirmed domain pack, technology pack, approved blueprint, requirements, capability id, architecture/write approvals, destination root, output slug, correlation id.

**Result** includes generation id, status (`Succeeded` / `Failed` / `Blocked` / `Unsupported` / `Partial`), output path, files, components, requirement traceability, warnings, unsupported requirements, conflicts, admission failures, `FilesWritten`.

## Technology capability registration

| Capability | Status | Component |
|---|---|---|
| `investor-application` | Implemented | `ProjectGenerator` |
| `modular-monolith-scaffold` | Implemented | `GenericScaffoldGenerator` |
| Other listed capabilities | Planned / Unimplemented | none |

`AllowedDomainIds` still lists only `eodb` for the investor slice. Compatibility skips that allow-list for `modular-monolith-scaffold` and instead requires the **domain pack** to declare the scaffold slice as implemented. Production `domains/eodb/pack.json` does **not** declare that slice, so eodb cannot use the generic scaffold.

## Supported scaffold components

Deterministic templates emit:

- Solution + Domain / Application / Infrastructure / Api / UnitTests
- Entities and domain validation from structured accepted requirements (`Entity X shall have …` or `manage/register … records`)
- Application service + DTO
- EF Core SQLite context + repository
- Minimal API health + create endpoint
- Domain/application unit tests that assert real validation behavior
- `generation-manifest.json` with requirement-to-component traceability

SQLite is the only database used; unsupported databases are rejected by technology compatibility.

## Requirement-to-code traceability

Every generated entity/endpoint records requirement key, text, statement status, evidence reference, component kind/name, relative path, and generation status. Suggested / inferred (unless accepted) / unresolved rows are excluded with an exclusion reason. Conflicts are listed and not resolved into definitive dual behavior.

## Architecture blueprint consumption

`ArchitecturePlanner` selects `modular-monolith-scaffold` for non-eodb confirmed domains. Generation readiness requires a registered domain pack that declares the scaffold slice. Healthcare without a pack remains `Ready = false` with `NotGenerated` including the scaffold and investor slices. The generator does not redesign an approved blueprint.

## Approval and admission checks

Before writes: domain confirmed, domain/technology packs present, capability implemented, domain/tech compatibility, domain slice declaration, architecture approved, write approved, accepted requirements present, destination safe (no traversal, no absolute slug, no overwrite). Architecture approval alone never writes. Write approval does not bypass capability admission. Investor `requirement-to-project` still uses a single approval at `solution-architect`.

## Validation reporter integration

Existing eleven stages reused. Artifact validation now runs when an output path is present, scans source/config (skips `docs/` provenance citations and `bin`/`obj`), and treats README exclusion phrasing as non-violations. Unit-test stage executes `dotnet test` when requested.

## Generated solution structure

```text
{OutputSlug}/
  {Id}.sln
  generation-manifest.json
  README.md
  src/{Id}.Domain|Application|Infrastructure|Api/
  tests/{Id}.UnitTests/
```

## Acceptance scenarios

| Id | Scenario | Result |
|---|---|---|
| A | Generic scaffold with synthetic fixture; build + tests + validation | Passed |
| B | Investor `requirement-to-project` regression; `ProjectGenerator`; build + tests | Passed |
| C | Healthcare unsupported; no investor/scaffold write | Passed |
| D | Unconfirmed domain blocked | Passed |
| E | Architecture without write approval blocked | Passed |
| F | Write approval + unimplemented capability rejected | Passed |
| G | Suggested / inferred / unresolved excluded with trace | Passed |
| H | Conflicting requirements recorded | Passed |
| I | Path traversal / absolute / overwrite rejected | Passed |
| J | Partial failure leaves sibling projects untouched | Passed |

Synthetic fixture domain id: `scaffold-fixture` (test-only `IDomainPack`, not under `domains/`).

## API / MCP changes

- `GET /api/projects/{projectId}/generation` — generation artifact path + optional `generation-manifest.json`
- No new MCP tools

## Database / migrations

No new migration. Patches 002–006 preserved. No `data/factory.db` created by these tests beyond existing factory host behavior.

## Security verification

Path guards, no overwrite, SecretScan on scaffold output, no reference-repo writes, no deployment, no secrets in templates.

## Reference repository status

Reference trees were not mutated in this phase (no pull/checkout/reset/clean/commit against them). Manifest paths that are absent on this machine remain absent; this phase does not create them.

## Investor pilot regression

`ScenarioB_investor_pilot_still_uses_project_generator` and existing `Requirement_run_waits_for_approval_then_generates_a_project` passed. Generated investor solutions have no `generation-manifest.json` (scaffold-only artifact).

## Known limitations

- Generic scaffold requires a domain pack that declares `modular-monolith-scaffold`; no production non-eodb pack exists yet.
- Entity extraction needs structured requirement phrasing; free-form text does not invent properties.
- CQRS, auth, integration tests, and non-SQLite databases remain unimplemented.
- Synthetic fixtures must not be treated as production domain packs.
- The factory is not universally production-ready across domains.

## Deviations from ADRs

- ADR-020 said scaffold was unimplemented; ADR-021 supersedes that capability status for `modular-monolith-scaffold` only.
- Artifact validation now inspects generated source when an output path is available (Phase 7 often left that stage `Unimplemented` because `run.OutputPath` was unset at persist time). Provenance JSON under `docs/` is excluded from forbidden-name scanning.

## Phase 9

Not started.
