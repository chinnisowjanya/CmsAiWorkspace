# 13 — Migration plan from the EODB factory to the universal factory

Status: proposed sequence. No file in the running factory is moved or rewritten by this plan until a person accepts the ADRs and a phase starts.
Date: 16 December 2026.

The EODB factory remains the working reference implementation during the evolution. The investor pilot stays green. EODB knowledge stays in the files that already hold it.

## Migration diagram

```mermaid
flowchart LR
  subgraph retain [Retain on the pilot path]
    wf[requirement-to-project]
    gen[ProjectGenerator investor slice]
    cat[eodb-module-catalog.json]
    notes[control-plane domain notes]
  end
  subgraph add [Add beside the pilot]
    reg[Domain pack registry]
    det[Domain detector]
    uni[universal-document-to-project]
    rep[Validation report]
  end
  subgraph later [Later and only if tests pass]
    slice[dotnet scaffold slice]
    move[Optional physical move of catalogue]
  end
  cat --> reg
  notes --> reg
  wf --> uni
  gen --> slice
  reg --> move
```

The arrow from the catalogue to the registry is a reference, not a copy. The arrow to a physical move is optional and later.

## Disposition

### RETAIN

| Id | Item | Why it stays |
|---|---|---|
| R1 | ADR-001 single .NET 10 host and the seven projects | The workload is still one local operator |
| R2 | ADR-002 SQLite default, optional PostgreSQL, in-process embeddings | No new engine is required for packs |
| R3 | ADR-003 reference repositories read-only and not runtime dependencies | Still the isolation model |
| R4 | ADR-004 tools produce facts, mock provider default, transmission flag | Still the model policy |
| R5 | ADR-005 single named approval on `requirement-to-project` | The pilot test locks it |
| R6 | `TaskStateMachine`, `TaskBatches`, sequential execution | SQLite single writer |
| R7 | `DocumentExtractor`, `RequirementTextExtractor` | Domain-neutral |
| R8 | `DeterministicEmbedding` and the hybrid score | Works without an embedding API |
| R9 | `SourceCorpusIndexer`, `SecretRedactor`, `PathGuard` | Read-only indexing |
| R10 | `ResilientModelProvider`, Mock, OpenAI, Anthropic adapters | Provider abstraction already exists |
| R11 | `JsonSchemaValidator`, `SqlSafety`, `SecretScan`, MCP path jail | Validation primitives |
| R12 | Investor slice inside `ProjectGenerator` and `DatabaseScript` | The only implemented generation |
| R13 | Investigation reports, catalogue JSON, `control-plane/domain/*` | EODB evidence. Not rewritten |
| R14 | The ten tests in `FactoryTests` | Regression for the pilot |

### REFACTOR

| Id | Item | Change when the phase is approved |
|---|---|---|
| F1 | `FactoryProject` and `ProjectsController` | Optional mode, domain, and technology fields. State code still required on the pilot create path |
| F2 | `RequirementPipeline.Classify` | Remains the pilot `Classification` string. The EODB pack no longer calls it. Other domains are not loaded |
| F3 | `IModuleCatalog` injection | Universal path uses `IDomainPackRegistry` |
| F4 | `AgentRuntime` handlers | Branch on workflow. Pilot handlers stay |
| F5 | `ArchitectAsync` fixed search string | Remains on the pilot. Universal path uses `IArchitecturePlanner` |
| F6 | `WorkflowCatalog` | Add `universal-document-to-project` without editing the pilot step list |
| F7 | `AgentCatalogLoader` and health check | Drop the hardcoded 15 only in the change that adds `domain-discovery` |
| F8 | `HybridKnowledgeSearch` | Apply class, project, and repository filters |
| F9 | `ApproveAsync` | Extra gates for the universal workflow only |
| F10 | `McpHost` tools that always return investor SQL or `approval-routing` | Scope them by domain and slice |
| F11 | `allowedTools` | Enforce in the runtime |

### EXTRACT

| Id | Item | How |
|---|---|---|
| E1 | Module catalogue | `domains/eodb/pack.json` points at `knowledge-base/eodb-module-catalog.json` |
| E2 | Domain notes | Pack manifest paths point at `control-plane/domain` and `docs/investigation` |
| E3 | Domain labels `common-eodb`, `state-specific`, `department-specific`, `new-functionality` | Owned by the EODB pack |
| E4 | Keywords `nsws` and `digilocker` | EODB pack hints, not the universal integration rule |
| E5 | Investor template | Slice `investor-application` of pack `dotnet`, allowed only for domain `eodb` |
| E6 | Product-name ban | Stays a validation rule for every domain, and a statement in the EODB pack |

Physical relocation of E1 and E2 is deferred. Extraction here means the core stops treating those files as the global business model.

### EXTEND

| Id | Capability |
|---|---|
| X1 | `IDomainDetector` and agent `domain-discovery` |
| X2 | Statement status and universal kind |
| X3 | `IContextAssembler` |
| X4 | `IArchitecturePlanner` and `ArchitectureBlueprint` |
| X5 | `ValidationResult` stages |
| X6 | Universal gates: domain, requirements, write, acceptance |
| X7 | `ProjectConfiguration`, document versions, pack rows |
| X8 | Provisional domain model |
| X9 | Operating modes A, B, and C |
| X10 | Per-project repository registration |

### REPLACE

No assembly is replaced.

The part that is unsuitable as universal behaviour is the assumption that every approved run is an EODB investor system. That assumption stays inside the pilot workflow and inside slice `investor-application`. The universal workflow does not call `DatabaseScript.InvestorApplication`, does not name `InvestorApplicationRules`, and does not create `{StateCode}-EODB` unless that slice was approved for domain `eodb`.

### DEFER

| Id | Item | Why it waits |
|---|---|---|
| D1 | Java, Python, Angular, React generators | No templates. Contract-only until a project needs them |
| D2 | Established packs other than `eodb` | No reviewed content in this repository |
| D3 | pgvector as the live search path | SQL script only. Docker was not part of the verified run |
| D4 | API authentication and a second tenant | Local single operator. Column reserved, behaviour not built |
| D5 | Per-task model routing | One `AI:Provider` is enough while tools create the facts |
| D6 | Semantic Roslyn compilation of .NET Framework sites | Syntax indexing is the current evidence |
| D7 | Loading full `control-plane/prompts` into the model | Files are not runtime today. A short pack prompt may be added later if it stays non-sensitive |
| D8 | Kubernetes, extra services, government deployment | ADR-001 and ADR-005 |
| D9 | Moving catalogue and domain markdown | Only after all readers use the registry |
| D10 | Generic scaffold slice | Phase 7, after the planner exists |

## Sequence

The sequence matches [14-IMPLEMENTATION-ROADMAP.md](14-IMPLEMENTATION-ROADMAP.md). Each step ends with `dotnet test` green, including the pilot.

1. **Assess.** This v2 folder. No code change.
2. **Core seams.** Add interfaces and adapters that delegate to current types. Pilot behaviour unchanged.
3. **EODB pack registry.** Manifest references existing files. Pilot classification goes through the pack adapter. A non-EODB test double must not see EODB modules.
4. **Statement status.** New fields populated on the universal path. Pilot still writes `Classification`.
5. **Discovery.** Agent and confirmation gate on the new workflow only.
6. **Retrieval filters and context bundle.** Pilot search tests still see catalogue origin.
7. **dotnet pack manifest.** Wraps the current generator as the investor slice. No other slice yet.
8. **Planner, universal gates, validation report.** Healthcare and ERP fixtures stop at the blueprint with generation `Unimplemented`.
9. **Optional scaffold.** Only after Phase 7 acceptance. Still no claim of a full industry application.
10. **Cross-domain pilots.** Scenarios in the roadmap. EODB pilot still builds.

## Backward compatibility

| Surface | Compatibility |
|---|---|
| `POST /api/projects` with name and state | Unchanged |
| Workflow `requirement-to-project` | Unchanged step list and single approval |
| `agents.json` 15 entries | Unchanged until the discovery agent is added with its test update |
| MCP `search_source_code` | Unchanged |
| Output `{STATE}-EODB` for the pilot | Unchanged |
| Catalogue path setting | Unchanged. Pack manifest points at it |
| `generated-projects` existing directories | Still not overwritten |
| Source manifest paths | Still read-only |

A caller that starts `universal-document-to-project` opts into the new gates. Nothing starts that workflow by default.

## Risks

| Risk | Mitigation |
|---|---|
| Pilot test breaks because agent count or approval count changed | Keep the pilot workflow and update the health test only in the same change as the catalog |
| EODB modules attach to other industries | Universal path does not call `ModuleCatalog` |
| Catalogue file edited during extraction | Do not move or rewrite it. Reference it |
| Two blueprints diverge | Pilot keeps `SolutionBlueprint`. Adapter builds one only for the investor slice |
| Schema change strands `data/factory.db` | Document the local reset. Do not point at a shared database |
| Generation for healthcare is assumed | Validation status `Unimplemented` is the honest result until a slice exists |
| Tool allow-list stays documentary | Universal workflow is not complete until enforcement is tested |

## What must not happen during migration

- Editing the six source repositories.
- Deleting `docs/architecture/SYSTEM_ARCHITECTURE.md` or ADR-001 through ADR-005.
- Overwriting `generated-projects`.
- Replacing the investor generator before the slice adapter has passed the pilot test.
- Marking another industry's pack established.
- Turning on external source transmission.
