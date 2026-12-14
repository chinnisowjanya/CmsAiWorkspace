# System architecture

Date: 11 December 2026  
Status: adopted for the first running factory  
Related decisions: `docs/decisions/`

## What this system is

The EODB Domain-Specific AI Software Factory is a local engineering platform. It reads requirement documents, cites the loaded state applications, runs a fixed set of agents, and, after a named human approval, writes a new .NET solution. The new solution does not reference TG-iPASS, Nivesh Mitra, Meghalaya, TTAP, or TG Industries.

The factory is not a chatbot and it does not deploy to a government environment.

## Planes

```mermaid
flowchart TB
  subgraph control [Control plane]
    domain[Domain notes and module catalogue]
    standards[Standards and prompts]
    governance[Approval, provenance, security]
  end
  subgraph execution [Execution plane]
    api[Platform API]
    orch[Orchestrator]
    agents[15 agent definitions plus one runtime]
    intel[Source, document, and knowledge engines]
    gen[Project generator]
  end
  subgraph outside [Read-only references]
    tg[TG-iPASS]
    up[Nivesh Mitra]
    mg[Meghalaya]
    tt[TTAP and TG Industries]
  end
  control --> execution
  intel --> outside
  gen --> output[generated-projects]
```

The control plane is Markdown and the module catalogue. It does not run requests. The execution plane is the .NET 10 process.

## Runtime shape

One ASP.NET Core host, `EodbFactory.Api`, composes:

| Assembly | Responsibility |
|---|---|
| `EodbFactory.Domain` | Entities, task states, blueprint, store and provider interfaces |
| `EodbFactory.SourceIntelligence` | Roslyn syntax walk, SQL and Web Forms scanners. Read-only |
| `EodbFactory.DocumentIntelligence` | TXT, MD, CSV, DOCX, XLSX, PDF extraction and requirement lines |
| `EodbFactory.Knowledge` | Module catalogue, deterministic embeddings, hybrid search |
| `EodbFactory.Application` | Agent runtime, orchestrator, requirement pipeline, generator, MCP tools. Source files live under `execution-plane/agents`, `orchestration`, `requirement-engine`, `project-generator`, `validation-engine`, and `mcp-servers`, and compile into this assembly |
| `EodbFactory.Infrastructure` | SQLite or PostgreSQL persistence, AI HTTP adapters, audit |
| `EodbFactory.Api` | HTTP, Swagger, health, composition root |

A second process was not introduced. Redis, Kafka, and Kubernetes are not required for this workload. Nivesh Mitra uses Redis for OTPs; that dependency stays inside Nivesh Mitra.

## Request flow

```mermaid
sequenceDiagram
  participant User
  participant Api
  participant Docs as Document engine
  participant Req as Requirement pipeline
  participant Know as Knowledge search
  participant Orch as Orchestrator
  participant Gen as Generator
  User->>Api: Create project and upload SRS text
  User->>Api: Start requirement-to-project
  Api->>Orch: Create tasks
  Orch->>Docs: Extract uploaded files
  Docs->>Req: Numbered and shall or must lines
  Req->>Know: Match module catalogue and index
  Know-->>Req: Hits with project, path, symbol
  Orch-->>User: Solution architect waiting for approval
  User->>Api: Approve with a person name
  Orch->>Gen: Write a new solution under generated-projects
  Gen-->>User: Path, provenance file, buildable projects
```

Agents do not invent requirements when extraction returns nothing. The run fails and says so.

## Task state machine

```mermaid
stateDiagram-v2
  [*] --> Created
  Created --> Queued
  Queued --> Assigned
  Assigned --> Running
  Running --> WaitingForApproval
  Running --> Completed
  Running --> Failed
  Running --> Queued: one retry
  WaitingForApproval --> Completed
  WaitingForApproval --> Cancelled
  Failed --> Queued: manual retry
  Completed --> [*]
  Cancelled --> [*]
```

Illegal transitions throw. Tasks with overlapping `OwnershipPrefix` values are not placed in the same batch. The project generator writes the new solution only after the solution-architect task has been approved. A batch may contain two non-overlapping tasks, and the orchestrator runs those two one after the other. SQLite has a single writer, so the factory does not start them with `Task.WhenAll`.

The fifteen specialist agents are data. `execution-plane/agents/definitions/agents.json` holds responsibility, schemas, tools, and limits. `AgentRuntime` executes them. A platform step, `platform.project-generator`, materialises files. It is not a sixteenth specialist and it is not an extra model.

## Knowledge flow

```mermaid
flowchart LR
  files[Source files inside manifest roots]
  parse[Roslyn syntax, SQL regex, ASPX directives]
  redact[Drop lines that look like secrets]
  store[SQLite chunks and symbols]
  catalog[Module catalogue from the domain analysis]
  query[Query]
  hybrid[Keyword score plus stable local embedding]
  files --> parse --> redact --> store
  query --> hybrid
  store --> hybrid
  catalog --> hybrid
  hybrid --> hits[Hits tagged index or catalog]
```

Vector similarity is not the source of truth. A hit from the catalogue is labelled `catalog` and carries the path that was verified during discovery. A hit from the index is labelled `index` and carries a line range when the parser produced one. Catalogue text is a note, not a reconstructed method body.

Embeddings are a 64-dimension hashing trick with a stable hash. They exist so hybrid search runs without an external embedding API. When PostgreSQL with pgvector is provisioned, the same vectors can be copied into the `vector` column described in `infrastructure/database/001_factory.sql`. The running application does not require that column.

Large files, including TG-iPASS `General.cs` at about 100,164 lines, are not loaded into a Roslyn compilation. Over 1 MB, the indexer keeps method signatures and line numbers only.

## Generation flow

```mermaid
flowchart TD
  req[Classified requirements]
  map[Module mapping and gaps]
  bp[Blueprint]
  gate[Human approval]
  specs[SQL, API, workflow, docs artifacts]
  files[New solution]
  scan[Secret scan]
  req --> map --> bp --> gate --> specs --> files --> scan
```

Generated layout:

```text
generated-projects/{STATE}-EODB/
  AGENTS.md
  README.md
  docs/blueprint.json
  docs/provenance.json
  docs/requirements.json
  database/001_investor_application.sql
  src/{Id}.Domain
  src/{Id}.Application
  src/{Id}.Infrastructure
  src/{Id}.Api
  src/{Id}.Web
  tests/{Id}.Tests
```

The implemented slice is investor application intake: validate name, email, and mobile, persist through the API, and reject an incomplete application in a unit test. Other modules named in the blueprint are listed, not generated. State rules belong in `appsettings.json` `StateProfile` and in the requirement JSON. They are not `if (state == "Telangana")` branches inside the factory.

## Data architecture

Factory database tables: projects, documents, requirements, trace links, chunks, symbols, runs, tasks, approvals, audits, AI usage, artifacts, blueprints.

Default connection: SQLite file `data/factory.db`.  
Optional connection: if `ConnectionStrings:Factory` contains `Host=`, the host uses Npgsql. Docker Compose in `infrastructure/docker-compose.yml` is the recipe for PostgreSQL 16 with pgvector. Docker is not installed on the development machine used for this build, so Compose is not part of the default start path.

## AI providers

`IAIModelProvider.GenerateAsync` is the only model call. Adapters:

- `Mock` — default, deterministic narrative, no network.
- `OpenAI` — HTTP `POST {BaseUrl}/chat/completions` when `AI:OpenAI:ApiKey` is set.
- `Anthropic` — HTTP `POST {BaseUrl}/messages` with `anthropic-version: 2023-06-01` when `AI:Anthropic:ApiKey` is set.

Structured requirement, mapping, and blueprint JSON is produced by factory tools. The model may add a narrative field. It is not allowed to be the only source of a business rule. Source text is not sent to an external provider unless `AI:AllowExternalSourceTransmission` is true. Calls retry transient HTTP failures twice, then fail unless `AI:AllowMockFallback` is true. Tokens are counted and stored. Dollar cost stays zero until a rate is configured, so the factory does not invent a price.

Cursor is the IDE. This process does not call a Cursor API.

## MCP

`POST /mcp` speaks a small JSON-RPC surface: `initialize`, `tools/list`, `tools/call`. Tools wrap the same services as the API. They can read manifest roots and write only under `generated-projects`. `run_build` and `run_tests` invoke `dotnet` with an argument list on a generated solution. There is no shell tool and no arbitrary SQL tool.

## Deployment of the factory

Local:

```powershell
.\scripts\build.ps1
.\scripts\run-platform.ps1
```

Health: `GET /health`. OpenAPI: `/swagger`.  
CI: `.github/workflows/factory-ci.yml` restores, builds, and tests on .NET 10.

The factory's deployment scripts do not target IIS, a state data centre, or a production database. The DevOps agent writes that limitation into the run output.

## Boundaries that stay in force

- Do not modify, move, or commit the six source repositories from this factory.
- Do not store secret-shaped lines in the knowledge index.
- Do not generate another state's fee schedule, procedure body, or gateway keys.
- Do not treat a catalogue note as source code.
- Do not mark a module implemented because its name appeared in a blueprint.
