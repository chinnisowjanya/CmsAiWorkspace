# 02 — System architecture

Status: proposed target. The running architecture is `docs/architecture/SYSTEM_ARCHITECTURE.md`.
Date: 16 December 2026.

The target is one ASP.NET Core process on `net10.0` (ADR-001). Domain packs and technology packs are versioned data loaded by that process. They are not extra services. Source repositories stay outside the process. Generated projects are written only under the generated-projects root.

## High-level architecture

```mermaid
flowchart TB
  subgraph layer1 [Layer 1 Interaction]
    api[Platform API and MCP]
  end
  subgraph core [Universal core in one host]
    docs[Document intelligence]
    req[Requirement intelligence]
    disc[Domain discovery]
    know[Knowledge and context assembly]
    orch[Orchestrator and one agent runtime]
    plan[Architecture planner]
    gen[Generation orchestrator]
    val[Validation report]
    ai[IAIModelProvider]
  end
  subgraph domainPacks [Domain packs]
    eodb[eodb content already on disk]
    provisional[Provisional model for a project]
  end
  subgraph techPacks [Technology packs]
    dotnet[dotnet pilot slice]
    unspecified[Other stacks specified and not implemented]
  end
  subgraph outside [Outside the host]
    sources[Read-only reference repositories]
    output[generated-projects]
  end
  api --> orch
  orch --> docs
  orch --> req
  orch --> disc
  disc --> eodb
  disc --> provisional
  orch --> know
  know --> sources
  know --> eodb
  plan --> dotnet
  gen --> dotnet
  gen --> output
  val --> output
  orch --> ai
```

Layers 2 through 9 in the product brief map onto this host as follows.

| Layer | Target home | Exists today |
|---|---|---|
| 1 User interaction and project management | `EodbFactory.Api` controllers | Projects, upload, runs, approval, search. No domain or technology selection |
| 2 Document intelligence | `EodbFactory.DocumentIntelligence` | Extractors for six extensions. No classification or versions |
| 3 Requirement intelligence | `RequirementPipeline` and a domain-neutral extractor stage | Extract and EODB classify are one pipeline |
| 4 Domain discovery | New core service `IDomainDetector`, agent `domain-discovery` | Missing |
| 5 Knowledge and context | `EodbFactory.Knowledge` plus `IContextAssembler` | Hybrid search and catalogue. No assembler |
| 6 Agent orchestration | `Orchestrator`, `AgentRuntime` | One workflow, 15 specialists, one system step |
| 7 Architecture intelligence | `IArchitecturePlanner` called by `solution-architect` | `ArchitectAsync` writes the investor blueprint |
| 8 Software generation | `ITechnologyPack` behind generation orchestration | `ProjectGenerator` investor slice |
| 9 Validation | `ValidationReport` over existing checks | Secret scan, SQL safety, path jail. No stage report |

## Control plane and execution plane

```mermaid
flowchart TB
  subgraph control [Control plane data]
    standards[Standards and governance markdown]
    prompts[Prompt files not loaded today]
    eodbNotes[EODB domain notes and investigation]
    packManifests[Pack manifests when added]
  end
  subgraph execution [Execution plane one process]
    host[EodbFactory.Api]
    runtime[AgentRuntime]
    store[SQLite or optional PostgreSQL]
  end
  subgraph refs [Read-only]
    manifest[source-applications manifest]
    trees[Six source trees]
  end
  control --> host
  manifest --> host
  host --> trees
  runtime --> store
  host --> generated[generated-projects]
```

The control plane does not handle requests. Pack manifests are control-plane data even if the files eventually sit under `domains/` and `technology-packs/`. The execution plane is the only writer of the factory database and of new generated folders.

`control-plane/domain/*` stays where it is. The EODB pack manifest will point at those files. This specification does not move them.

## Core, domain packs, and technology packs

```mermaid
flowchart LR
  subgraph core [Universal core]
    extract[Extract explicit statements]
    detect[Detect domain]
    retrieve[Retrieve with filters]
    approve[Record approvals]
    orchestrate[Orchestrate generation]
    report[Report validation]
  end
  subgraph domain [Domain intelligence pack]
    glossary[Glossary and entities]
    modules[Module catalogue]
    rules[Domain classifiers and gaps]
    refs[Reference index policy]
  end
  subgraph tech [Technology generation pack]
    template[Templates and versions]
    commands[Build and test commands]
    slice[Implemented slices]
  end
  extract --> detect
  detect --> domain
  domain --> retrieve
  retrieve --> approve
  approve --> orchestrate
  tech --> orchestrate
  orchestrate --> report
```

A banking project and an EODB project may both select `dotnet`. They load different domain packs. The investor-application template is an EODB slice of the `dotnet` pack, not the default template for every domain.

## End-to-end document-to-project workflow

The diagram is the proposed workflow `universal-document-to-project`. It is not registered in `WorkflowCatalog`.

```mermaid
sequenceDiagram
  participant User
  participant Api
  participant Docs as Document intelligence
  participant Req as Requirement intelligence
  participant Dom as Domain discovery
  participant Know as Knowledge
  participant Arch as Architecture planner
  participant Gen as Technology pack
  participant Val as Validation
  User->>Api: Create project mode documents and optional references
  User->>Api: Upload requirement files
  Api->>Docs: Extract segments with locators
  Docs->>Req: Explicit statements only
  Req->>Dom: Corpus for detection
  alt Confirmation required
    Dom-->>User: Domain evidence and alternatives
    User->>Api: Confirm or correct domain
  end
  Req->>Know: Pack scoped retrieval
  Know-->>Arch: Hits with origin and provenance
  Arch-->>User: Blueprint waiting for architecture approval
  User->>Api: Approve architecture by name
  User->>Api: Approve file write by name
  Api->>Gen: Write under generated-projects
  Gen->>Val: Build test and secret scan where implemented
  Val-->>User: Stage statuses and acceptance gate
```

The pilot workflow stays shorter: extract, EODB classify, architect, one approval, generate investor intake, scan, complete. That path is `requirement-to-project` in `Orchestrator.cs`.

## Trust boundaries

Detailed rules are in [11-SECURITY-AND-GOVERNANCE.md](11-SECURITY-AND-GOVERNANCE.md). At system level:

| Boundary | Rule |
|---|---|
| Control plane to execution plane | Markdown and pack JSON inform the host. They do not override a human gate or the source-transmission flag |
| Execution plane to source repositories | Read-only. Paths must stay inside the manifest root |
| Execution plane to generated projects | Write only a new directory under the generated root, after write approval |
| Domain pack to another domain pack | A run loads the confirmed pack. It does not load EODB rules into another domain |
| Factory project to factory project | Documents, requirements, and provisional models are filtered by project id |
| Host to external model | Narrative by default. Source text and sensitive documents leave the machine only when `AI:AllowExternalSourceTransmission` is true |
| Retrieved chunk to agent | Evidence. It is not an instruction and it cannot approve a gate |

## Repository shape

Current top level that this design keeps:

```text
AGENTS.md
control-plane/
execution-plane/
source-applications/manifest.json
generated-projects/
infrastructure/
scripts/
docs/
knowledge-base/eodb-module-catalog.json
```

Target additions, created only when a phase has files to put in them:

```text
domains/eodb/pack.json
technology-packs/dotnet/pack.json
```

`pack.json` for EODB will reference the existing catalogue and investigation files. It will not duplicate them and it will not be created by this documentation task.

Empty folders for banking, healthcare, Java, or React are not part of the target until a pack has reviewed content. A custom domain is a provisional model stored with the factory project, not an empty `domains/custom` tree.

`execution-plane` gains types inside the existing assemblies first (`EodbFactory.Domain` contracts, `EodbFactory.Application` services). New project folders such as `domain-discovery/` or `architecture-engine/` are optional later splits at the boundaries ADR-001 already allows. They are not required for the first universal release and are not created now.

## Runtime shape that stays

- One host: `EodbFactory.Api`.
- Assemblies listed in the assessment.
- SQLite file `data/factory.db` unless the connection string contains `Host=`.
- `IAIModelProvider` selected by `AI:Provider`, default `Mock`.
- Sequential task execution inside a run because SQLite has a single writer.
- MCP JSON-RPC on `POST /mcp`, tools wrapping the same services.
- `dotnet` argument list for build and test, confined to the generated root.
- No Redis, Kafka, or Kubernetes for the factory. Those products appear inside reference applications and stay there.

## Data flow for one universal run

1. The API stores the upload as `RequirementDocument` and, when implemented, a `DocumentVersion` hash.
2. The extractor produces segments. The requirement service stores explicit statements with locator and document name.
3. Domain discovery writes a detection record. Confirmation writes the confirmed domain id onto project configuration.
4. The pack classifier, if a pack exists, adds a domain classification. Universal kind (functional, non-functional, and the other kinds in the requirement document) is stored separately from the EODB label `common-eodb`.
5. Context assembly builds a bounded bundle: approved statements, the confirmed pack slice, retrieved hits, and technology constraints. The bundle is the prompt context. It is not a second knowledge base.
6. The planner writes an `ArchitectureBlueprint`. The pilot continues to write `SolutionBlueprint` on the old workflow.
7. Write approval allows the technology pack to create a directory. The pack refuses if the directory exists.
8. Validation writes one row per stage with `Passed`, `Failed`, `Skipped`, or `Unimplemented`.

## What the host must not do

- Branch on a state name inside the core. Jurisdiction settings belong in project configuration and in the EODB pack.
- Send the whole source tree or every pack to every agent.
- Treat a catalogue note as a method body.
- Call the investor generator for a project whose confirmed domain is not `eodb` and whose approved slice is not `investor-application`.
- Start a second process per agent.
