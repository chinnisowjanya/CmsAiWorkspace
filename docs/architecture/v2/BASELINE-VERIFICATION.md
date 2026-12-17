# Baseline verification

Date: 16 December 2026.
Command: `.\scripts\build.ps1` from `D:\EODBDomainSpecific-AISoftware Factory`.
SDK: .NET `10.0.401`.
This run is the execution proof for Phase 1. The 11 December 2026 ledger is history, not this baseline.

The baseline passed. Phase 1 implementation was allowed to start after this run. No application code had been changed when the command ran.

## Restore

Succeeded. Eight projects restored:

- `EodbFactory.Domain`
- `EodbFactory.Knowledge`
- `EodbFactory.Application`
- `EodbFactory.DocumentIntelligence`
- `EodbFactory.Infrastructure`
- `EodbFactory.SourceIntelligence`
- `EodbFactory.Api`
- `EodbFactory.Tests`

## Build

Succeeded. 0 warnings, 0 errors. Elapsed time about 18.6 seconds after restore.

## Test

`dotnet test execution-plane/EodbFactory.slnx --no-build`

| Result | Count |
|---|---|
| Passed | 10 |
| Failed | 0 |
| Skipped | 0 |
| Duration | 21 seconds |

The ten tests in `execution-plane/tests/FactoryTests.cs` all passed, including `Requirement_run_waits_for_approval_then_generates_a_project`. That test is the investor application intake workflow: upload the sample SRS, stop at `WaitingForApproval`, write nothing, approve as `Reviewer`, then generate `PILOT-EODB` and `dotnet test` that solution.

No existing failure was present.

## Investor workflow confirmed

`WorkflowCatalog` registers only `requirement-to-project`. The passing pilot test shows the solution-architect gate, the investor API project, the README statement that the solution does not reference TG-iPASS, and classifications `state-specific`, ambiguous, and `integration`.

## Source repositories

Inspected with `git status --porcelain=v1 -b` and `git rev-parse --short HEAD` before implementation. This factory run did not modify them.

| Manifest key | Path | Manifest commit | HEAD at baseline | Working tree |
|---|---|---|---|---|
| TGIPASS | `D:\TGIPASSV1` | `37d55f5` | `f216886` | Clean. Branch `Development/modern-dev` |
| NIVESH_MITRA_WEB | `D:\TGIPASS\UPSWS3.0` | `23e82e050` | `23e82e050` | One pre-existing modification: `UPSWSEAPPLICATION/Properties/launchSettings.json`. Branch `Development` is behind its remote by 262 commits |
| NIVESH_MITRA | `D:\UPSWSAPI` | `09b41dd4` | `09b41dd4` | Clean. Branch `Sai_Krishna` |
| MEGHALAYA | `D:\MIPA` | `89e29a54` | `89e29a54` | Clean. Branch `master`, behind its remote by 8 commits |
| TTAP | `D:\TTAPV1` | `45d456f` | `45d456f` | Clean. Branch `main`, behind its remote by 1 commit |
| TGINDUSTRIES | `D:\TGIndustries` | `39d0865` | `39d0865` | Clean. Branch `Development`, behind its remote by 1 commit |

`TG-iPASS` HEAD is not the commit recorded in `source-applications/manifest.json`. The worktree was already clean at that newer commit. The manifest was not rewritten. The pre-existing Nivesh Mitra web modification was left untouched.

## Database and schema limits

These limits are unchanged by the baseline, and Phase 1 does not migrate them.

- The host calls `Database.EnsureCreatedAsync` in `Program.cs`. There is no EF migration history.
- Default store is SQLite at `data/factory.db` unless `ConnectionStrings:Factory` contains `Host=`, in which case Npgsql is used (ADR-002).
- `FactoryDbContext` maps projects, documents, requirements, trace links, chunks, symbols, runs, tasks, approvals, audits, AI usage, artifacts, and blueprints. There is no domain-pack, technology-pack, tenant, statement-status, or validation-result table.
- `infrastructure/database/001_factory.sql` creates only `knowledge_chunks` and an optional `vector(64)` column. It does not create the other EF tables. It is not applied by the test run.
- `EnsureCreated` does not alter an existing SQLite file when entities change later.
- Chunk text is capped at 4,000 characters. Embeddings are JSON from the 64-dimension local hash, not pgvector, in the running host.
- Requirements are replaced in full by `SaveRequirementsAsync`. Approvals are not versioned.

## Decision

Baseline is green. Phase 1 may change the factory. It must not change the six source repositories, and it must keep `Requirement_run_waits_for_approval_then_generates_a_project` passing.

## Recheck after Phase 1

The same six commands were run again after the domain-pack change. HEAD values match the table above. The only dirty source file is still `D:\TGIPASS\UPSWS3.0\UPSWSEAPPLICATION\Properties\launchSettings.json`. The factory did not edit it.

The schema limits in this file are still true. Phase 1 did not add a table or an EF migration. The post-change build and the 23 passing tests are recorded in [IMPLEMENTATION-STATUS.md](IMPLEMENTATION-STATUS.md).

## Phase 2 pre-implementation baseline

Recorded on 16 December 2026 before the statement-status change. Command: `.\scripts\build.ps1`. SDK 10.0.401.

| Step | Result |
|---|---|
| Restore | Succeeded. Projects were up to date |
| Build | Succeeded. 0 warnings, 0 errors. About 2.4 seconds |
| Test | 23 passed, 0 failed, 0 skipped. About 13 seconds |

The Phase 1 baseline above is unchanged history. This run is the gate for the statement-status increment. It passed, so that increment was allowed to start. The result after the change is in [PHASE-2-VERIFICATION.md](PHASE-2-VERIFICATION.md).

## Phase 3 pre-implementation baseline

Recorded on 16 December 2026 before the universal-kind change. Command: `.\scripts\build.ps1`. SDK 10.0.401.

| Step | Result |
|---|---|
| Restore | Succeeded. Projects were up to date |
| Build | Succeeded. 0 warnings, 0 errors. About 3.5 seconds |
| Test | 32 passed, 0 failed, 0 skipped. About 26 seconds |

The Phase 1 and Phase 2 sections above are unchanged history. This run is the gate for the kind and domain-classification increment. It passed, so that increment was allowed to start. The result after the change is in [PHASE-3-VERIFICATION.md](PHASE-3-VERIFICATION.md).

## Phase 4 pre-implementation baseline

Recorded on 16 December 2026 before the domain-discovery change. Command: `.\scripts\build.ps1`. SDK 10.0.401.

| Step | Result |
|---|---|
| Restore | Succeeded. Projects were up to date |
| Build | Succeeded. 0 warnings, 0 errors. About 8.7 seconds |
| Test | 37 passed, 0 failed, 0 skipped. About 32 seconds |

The Phase 1, Phase 2, and Phase 3 sections above are unchanged history. This run is the gate for domain discovery. It passed, so that increment was allowed to start. The result after the change is in [PHASE-4-VERIFICATION.md](PHASE-4-VERIFICATION.md).

## Phase 5 pre-implementation baseline

Recorded on 16 December 2026 before the knowledge and context change. Command: `.\scripts\build.ps1`. SDK 10.0.401.

| Step | Result |
|---|---|
| Restore | Succeeded. Projects were up to date |
| Build | Succeeded. 0 warnings, 0 errors. About 7.0 seconds |
| Test | 44 passed, 0 failed, 0 skipped. About 37 seconds |

The Phase 1 through Phase 4 sections above are unchanged history. This run is the gate for knowledge classes, retrieval, and context assembly. It passed, so that increment was allowed to start. The result after the change is in [PHASE-5-VERIFICATION.md](PHASE-5-VERIFICATION.md).
