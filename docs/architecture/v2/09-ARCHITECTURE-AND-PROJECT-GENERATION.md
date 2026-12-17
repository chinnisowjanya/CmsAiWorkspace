# 09 — Architecture and project generation

Status: proposed planner and validation report. The implemented generator is the investor-application slice in `ProjectGenerator`.
Date: 16 December 2026.

## Architecture planning

`IArchitecturePlanner` runs inside `solution-architect` on the universal workflow. It reads the context bundle. It writes `ArchitectureBlueprint`. It does not write files.

Inputs the planner must look for, and what it does when they are absent:

| Input | If absent |
|---|---|
| Approved explicit requirements | Refuse to mark the blueprint ready |
| Universal kinds and gaps | Copy gaps onto the blueprint |
| Confirmed domain or provisional model | Refuse to mark the blueprint ready |
| Technology pack id | Record the default `dotnet` as an assumption |
| Expected volume, concurrency, data volume, availability, recovery | Record `Unresolved`. Do not invent a number |
| Security and integration statements | List them. Do not add a gateway or an identity product that was not named |
| Deployment environment | Default to local process and local SQLite, which is what the pilot already emits |

Outputs:

| Section | Content |
|---|---|
| System context | Actors from accepted annotations, external systems from integration statements |
| Component architecture | One modular host unless a requirement names a boundary that forces a split |
| Application architecture | Projects the selected slice can emit |
| Database architecture | Tables justified by accepted data statements. Pilot slice: `investor_application` only |
| Integration architecture | Named external systems only. No client is generated for NSWS, payment, or DigiLocker in the pilot |
| Security architecture | The requirements that are kind `Security`, plus the factory rule that secrets are not copied |
| Deployment architecture | Local `dotnet run`. No IIS, cluster, or government target |
| Decisions | One record per choice, with the requirement ids that support it |
| Technology rationale | Pack id, version, maturity, and slice id |

The planner must not prescribe microservices, Kubernetes, or a message bus. Nivesh Mitra's Redis and microservice layout are implementation evidence inside that repository. They are not a template. The current factory is a modular monolith by ADR-001, and the generated pilot is a modular monolith by `ProjectGenerator`. The default for a new blueprint is the same shape: one deployable API, one database, one UI project, shared domain library.

When the requirements justify a split (an explicit statement that two parts must deploy or scale independently), the decision record quotes that statement. If the technology pack cannot emit that split, the decision is recorded and generation of the split is `Unimplemented`.

Assumptions are stored as statement status `Suggested` on the blueprint, not as requirements. Architecture approval accepts the blueprint including its assumptions. It does not turn assumptions into requirements.

### Current blueprint

`SolutionBlueprint` remains the pilot document: `StateCode`, `StateName`, `TargetFramework` default `net10.0`, `Database` default `sqlite`, module keys, gaps, statuses, investor SQL, two endpoints, provenance hits, `Approved`, and `ImplementedSlice` default `investor-application`. `ArchitectAsync` fills it with a fixed query and `DatabaseScript.InvestorApplication()`. That method stays on `requirement-to-project`.

`ArchitectureBlueprint` is the universal document. It contains the sections above plus `domainId`, `packVersion`, `technologyPackId`, `sliceId`, `assumptions`, and `notGenerated`. The pilot generator is invoked only when `domainId` is `eodb` and `sliceId` is `investor-application`. In that case the orchestrator may adapt the universal blueprint into a `SolutionBlueprint`.

## Technology selection

The planner selects a pack id. It does not copy a reference application's framework into the output. Selection rules are in [05-TECHNOLOGY-PACK-ARCHITECTURE.md](05-TECHNOLOGY-PACK-ARCHITECTURE.md). A stack with maturity `specified-not-implemented` can be written on the blueprint as a constraint and cannot be generated.

## Generation sequence

```mermaid
sequenceDiagram
  participant Arch as solution-architect
  participant User
  participant Gate as generation-approval
  participant Gen as project-generator
  participant Val as validation
  Arch->>Arch: Write blueprint Approved false
  Arch-->>User: WaitingForApproval
  User->>Arch: Architecture approver
  Gate-->>User: WaitingForApproval
  User->>Gate: Write approver
  Gate->>Gen: WriteApproved true
  Gen->>Gen: Refuse if the directory exists
  Gen->>Val: Secret scan and pack commands
  Val-->>User: Stage report then acceptance
```

On the pilot workflow the architecture approver and the write approver are the same action: `ApproveAsync` sets `Approved` and the generator runs in the same continuation. The diagram's two user steps apply to `universal-document-to-project` only.

`ProjectGenerator` checks:

- `blueprint.Approved`
- State name characters rejected by `StateIdentifier.EnsureSafeName`
- Output folder `{StateCode}-EODB` absent
- SQL passes `SqlSafety.EnsureCreateOnly`
- Secret scan of the written tree is empty

The universal generator adds:

- `WriteApproved`
- Slice allowed for the domain
- Output slug does not end in `-EODB` unless the slice is `investor-application`
- No project reference and no source string that names the six reference products

`git init` in the new folder stays optional and must not commit. Failure to find `git` stays non-fatal, as `TryGitInit` is today.

Overwrite remains forbidden. A second generation for the same slug fails. A person may choose a new slug. The factory does not delete the old folder.

## Artifact generation by slice

| Artifact | `investor-application` | Any other slice in v2.0 |
|---|---|---|
| Domain model | `InvestorApplication` | `Unimplemented` until Phase 7's scaffold exists |
| SQL | `001_investor_application.sql` | `Unimplemented` |
| API | POST and GET investor applications | `Unimplemented` |
| UI | Razor `Index` and `Apply` | `Unimplemented` |
| Workflow | Status constants in the domain project | `Unimplemented` beyond the pilot statuses |
| Integration adapters | Not generated | `Unimplemented` |
| Auth | Not generated | `Unimplemented` |
| Unit test | Investor name required | `Unimplemented` |
| README and provenance | Generated | A blueprint-only run writes docs when a docs-only slice is later defined. It is not defined now |
| Build instructions | `dotnet test` and `dotnet run` in the README | Present only when code is generated |

Phase 7 may add slice `modular-monolith-scaffold`: empty Domain, Application, Infrastructure, API, and test projects, plus entities taken only from accepted data statements. That slice is not in `ProjectGenerator`. Until it exists, a healthcare or ERP run stops at an approved blueprint and a validation report whose generation stages are `Unimplemented`. That outcome is a successful architecture run. It is not a generated hospital system.

## Validation stages

`IValidationReporter.EvaluateAsync` writes one `ValidationStageResult` per stage.

| Stage | First universal release | Evidence today |
|---|---|---|
| 1 Requirement completeness | `Passed` when every explicit statement has a kind and unresolved items are listed. `Failed` when extraction was empty | Empty extraction throws. Completeness is not a stored stage |
| 2 Architecture consistency | `Passed` when every generated module id is in the blueprint and every blueprint assumption is labelled | Not implemented |
| 3 Database consistency | `Passed` when SQL is create-only and table names match the blueprint | `SqlSafety` |
| 4 API contract | `Passed` when emitted routes match the blueprint endpoints | Not compared today. The pilot writes the same two routes in two places |
| 5 Code quality | `Unimplemented` | No analyzer run |
| 6 Unit tests | `Passed` or `Failed` from `dotnet test` when a solution exists. `Skipped` when no solution was written | Factory test runs `dotnet test`. The QA agent does not |
| 7 Integration tests | `Unimplemented` | No integration project in the generator |
| 8 Security checks | `Passed` when `SecretScan` is empty. `Failed` when it is not, and the security task already throws | `SecretScan` |
| 9 Dependency checks | `Unimplemented` | No audit of generated packages |
| 10 Build validation | Covered by `dotnet test` when that command builds. A separate `dotnet build` row is `Skipped` if test already ran | MCP `run_build` exists and is not called by the security agent |
| 11 Generated artifact validation | `Passed` when the directory is inside the generated root, did not previously exist, and the forbidden-name scan is empty | Overwrite guard and README check in the pilot test |

Statuses are only `Passed`, `Failed`, `Skipped`, and `Unimplemented`. A report with any `Failed` cannot be accepted. A report with `Unimplemented` or `Skipped` can be accepted only when the acceptance comment acknowledges those rows. Acceptance stores the approver and the report version. The generated README must repeat the implemented slice and must not say the application is production-ready.

The DevOps handler's sentence stays the deployment result: no deployment was performed.

## Quality rule

A module name on a blueprint is not an implementation. `ImplementedSlice` and `NotGenerated` are the implementation claim. The pilot README already says that other matched modules have no source code. Universal projects keep that sentence.
