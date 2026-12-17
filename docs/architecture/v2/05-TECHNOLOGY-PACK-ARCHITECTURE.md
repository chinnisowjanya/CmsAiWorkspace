# 05 — Technology pack architecture

Status: proposed. Only the .NET investor slice exists, and it is not yet wrapped in a pack manifest.
Date: 16 December 2026.

A technology pack is independent of business domain. The `dotnet` pack is the stack an EODB project and a later non-EODB project can both select. Its only implemented slice is `investor-application`, and that slice is allowed only when the confirmed domain is `eodb`. A shared `dotnet` scaffold for other domains is specified and not built.

## Support maturity

| Pack id | Maturity | What exists in the repository |
|---|---|---|
| `dotnet` | `pilot` | `ProjectGenerator` writes `net10.0` projects, SQLite, Razor Pages, one xUnit test, investor types only |
| `java` | `specified-not-implemented` | No templates, no compiler invocation |
| `python` | `specified-not-implemented` | No templates |
| `angular` | `specified-not-implemented` | No templates. The pilot UI is Razor, not Angular |
| `react` | `specified-not-implemented` | No templates |

Maturity values:

| Value | Meaning |
|---|---|
| `pilot` | One reviewed slice generates, builds, and its unit test has passed in the recorded factory run |
| `supported` | The pack can emit a domain model, API, persistence, tests, and README from an approved blueprint without a hardcoded industry entity. Not reached |
| `specified-not-implemented` | The contract below is the specification. Calling `GenerateAsync` throws a clear "pack is not implemented" error. It does not pretend to emit a project |
| `refused` | The factory will not generate this stack. Unused today |

Acceptance for moving `dotnet` from `pilot` to `supported` is in [14-IMPLEMENTATION-ROADMAP.md](14-IMPLEMENTATION-ROADMAP.md) Phase 7. This document does not mark it supported.

## Manifest contract

A future `technology-packs/dotnet/pack.json`:

| Field | Pilot value |
|---|---|
| `packId` | `dotnet` |
| `version` | `1.0.0` when the file is added |
| `maturity` | `pilot` |
| `language` | `csharp` |
| `framework` | `net10.0` |
| `database` | `sqlite` for the pilot slice. The blueprint may name another database; the pack must not emit a connection to a government database |
| `ui` | `aspnetcore-razor` for the pilot slice |
| `slices` | `investor-application` (implemented), `modular-monolith-scaffold` (not implemented) |
| `validation` | `dotnet test` on the generated solution, secret scan, SQL create-only check |
| `outputName` | `{StateCode}-EODB` for slice `investor-application`. Other slices use the project slug and must not append `-EODB` |

Java, Python, Angular, and React manifests, if written later, use `maturity: specified-not-implemented` and an empty `slices` array. Writing those files is deferred so the tree does not look complete. The registry's `List()` returns `dotnet` once that manifest exists, and returns nothing for the others until their manifests exist. The architecture still names them so a project cannot silently map an unknown stack onto `dotnet`.

If the user selects an unknown or unimplemented pack, generation does not run. The architecture blueprint may still record the preference as a constraint. The validation stage "code generation" is `Unimplemented`.

## Generation contract

```csharp
public sealed class GenerationRequest
{
    public required Guid ProjectId { get; init; }
    public required string OutputSlug { get; init; }
    public required string TechnologyPackId { get; init; }
    public required string TechnologyPackVersion { get; init; }
    public required string SliceId { get; init; }
    public required ArchitectureBlueprint Blueprint { get; init; }
    public required bool ArchitectureApproved { get; init; }
    public required bool WriteApproved { get; init; }
}

public sealed class GenerationResult
{
    public required string OutputPath { get; init; }
    public required string ImplementedSlice { get; init; }
    public required IReadOnlyList<string> NotGenerated { get; init; }
}
```

`GenerateAsync` throws before creating a directory when:

- `WriteApproved` is false.
- `ArchitectureApproved` is false.
- `SliceId` is not in the pack manifest.
- The output directory exists.
- The blueprint domain is not allowed to use that slice. Slice `investor-application` requires domain `eodb`.
- SQL, when present, fails `SqlSafety.EnsureCreateOnly`.

The current `IProjectGenerator.GenerateAsync(SolutionBlueprint)` remains the body of slice `investor-application`. The universal orchestrator adapts `SolutionBlueprint` from the approved investor blueprint only on that slice. Other slices must not call `DatabaseScript.InvestorApplication()`.

## What the dotnet pilot slice emits

From `ProjectGenerator` and `DatabaseScript`, the slice writes:

- `README.md`, `AGENTS.md`, `.gitignore`
- `docs/blueprint.json`, `docs/provenance.json`, `docs/requirements-note.md`
- `database/001_investor_application.sql`
- Domain, application, infrastructure, API, Razor web, and test projects
- A solution file `{Id}.Eodb.sln`
- `git init` without a commit

It does not emit department forms, CAF, fees, payments, NSWS, or approval routers. Those names may appear in `blueprint.Modules` and in `NotGenerated`.

## Coding and architecture constraints for dotnet

Taken from the current generator and from `control-plane/standards/dotnet.md` where that file matches the generator. The generator is the behaviour. The standard is guidance until the pack loads it.

- Target framework `net10.0`.
- Nullable and implicit usings, as the generated csproj files set them.
- SQLite for the pilot so the project builds without a state database.
- No `ProjectReference` to TG-iPASS, Nivesh Mitra, Meghalaya, TTAP, or TG Industries.
- State code and display name in configuration (`StateProfile`), not as C# branches inside the factory.
- Authentication in the generated pilot is the absence of an auth scheme. A later slice adds auth only when an explicit security requirement was approved. The pack must not add a default identity provider that the requirements did not name.

## Selection

Project configuration holds `technologyPackId` and `technologyPackVersion`. The universal default, when a person does not choose, is `dotnet` at the current pack version, because it is the only pilot pack. The planner records that default as an assumption.

Selection does not follow the reference repository's language. A .NET Framework reference can still produce a `net10.0` project. The source index is evidence. The technology pack is the output stack. ADR-003 stays: the reference is not a runtime dependency.

If the requirements explicitly demand a stack whose pack is `specified-not-implemented`, the planner records the demand and stops before generation. It does not substitute `dotnet` without a human choice recorded on the architecture approval.

## Validation requirements

Every pack lists commands. The host runs them. The pack does not receive a shell.

For `dotnet` pilot, the host already knows how to start `dotnet test` with an argument list (`FactoryTests` and `McpHost.Dotnet`). The universal reporter uses that mechanism and stores exit code, and it does not store a claim of production readiness.

| Check | Pilot behaviour |
|---|---|
| Solution builds and unit tests pass | `dotnet test` on the generated solution. The factory test asserts exit code 0. The QA agent does not run this today |
| Secret scan | `SecretScan.ScanDirectory` |
| SQL shape | `SqlSafety.EnsureCreateOnly` |
| Forbidden product names | README assertion in the pilot test. The reporter must scan generated source for those names on every domain |
| Integration tests | `Unimplemented` |
| Dependency audit | `Unimplemented` |
| Container or cloud deploy | `Skipped`. No deploy tool |

A pack with maturity `specified-not-implemented` contributes a validation row `Unimplemented` and no command is started.

## Database and UI adapters

The pilot adapter is EF Core SQLite in the generated infrastructure project (`Microsoft.EntityFrameworkCore.Sqlite` version `10.0.0` in the generated csproj). PostgreSQL in the **factory** is ADR-002 and is not the generated application's database. The generated README tells the reader not to point the application at a government database.

A future `dotnet` slice may emit a different provider when the approved blueprint names it. That slice does not exist. The architecture planner must not promise it.

Frontend adapters inside `dotnet`:

| Adapter id | Status |
|---|---|
| `aspnetcore-razor` | Used by the pilot slice |
| `angular` | Separate pack, not implemented. Not a hidden `dotnet` option |
| `react` | Separate pack, not implemented |

## Independence rule

Domain packs do not include csproj templates. Technology packs do not include EODB keywords. The generation orchestrator passes the approved blueprint into the technology pack. The blueprint's entity list is the domain input. For the pilot slice the entity list is fixed in `ProjectGenerator` and is allowed only for EODB investor intake.
