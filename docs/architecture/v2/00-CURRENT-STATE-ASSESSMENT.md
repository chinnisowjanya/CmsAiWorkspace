# 00 — Current-state assessment

Status: baseline finding from the repository **before** the Phase 1 domain-pack loader. For what the code does after that change, read [IMPLEMENTATION-STATUS.md](IMPLEMENTATION-STATUS.md).
Date: 16 December 2026.
Evidence date for the last test run: 11 December 2026, recorded in `docs/implementation/IMPLEMENTATION_LEDGER.md`. `docs/CURRENT_STATUS.md` (14 December 2026) says no later code change was made and that run was not repeated. This assessment did not re-run `dotnet test`.

The factory root is `D:\EODBDomainSpecific-AISoftware Factory`. It is not a Git repository. Source applications are not inside this tree. `source-applications/manifest.json` points at six read-only roots.

## 1. What the system is today

The running system is a local EODB factory. One ASP.NET Core host reads requirement files, classifies sentences against an EODB module catalogue, searches an optional source index, stops for a named person at the solution architect, and then writes a new .NET 10 solution whose implemented behaviour is investor application intake.

Adopted description: `docs/architecture/SYSTEM_ARCHITECTURE.md`.
Accepted decisions: `docs/decisions/ADR-001` through `ADR-005`.

`execution-plane/EodbFactory.slnx` contains seven projects:

| Project | Path | Responsibility in code |
|---|---|---|
| `EodbFactory.Domain` | `execution-plane/shared/EodbFactory.Domain` | Entities, `TaskStateMachine`, `Contracts.cs` interfaces, `DeterministicEmbedding` |
| `EodbFactory.SourceIntelligence` | `execution-plane/source-intelligence` | `CSharpSyntaxIndexer`, `SourceCorpusIndexer`, `SecretRedactor`, SQL and Web Forms scanners, `PathGuard` |
| `EodbFactory.DocumentIntelligence` | `execution-plane/document-intelligence` | `DocumentExtractor`, `RequirementTextExtractor` |
| `EodbFactory.Knowledge` | `execution-plane/knowledge-engine` | `ModuleCatalog`, `HybridKnowledgeSearch`, `FileSourceManifest` |
| `EodbFactory.Application` | `execution-plane/shared/EodbFactory.Application` | Compiles agents, orchestration, requirements, generation, validation, and MCP by `Compile Include` |
| `EodbFactory.Infrastructure` | `execution-plane/infrastructure` | `FactoryDbContext`, `FactoryStore`, `AiProviders` |
| `EodbFactory.Api` | `execution-plane/platform-api` | `Program.cs` composition root, controllers, Swagger, health |

There is no `domain-discovery` project, no `architecture-engine` project, and no technology-pack project. Those names in a future tree are design targets, not current folders.

## 2. Control plane

The control plane is Markdown plus two JSON files. It does not serve HTTP.

| Path | What it is | Loaded by the process? |
|---|---|---|
| `AGENTS.md` | Factory rules for people and agents editing this repo | No |
| `control-plane/**` | Standards, workflows, governance, EODB domain notes, prompts | Prompts are not loaded. `IMPLEMENTATION_LEDGER.md` states the runtime narration prompt is the short string in `AgentRuntime` |
| `knowledge-base/eodb-module-catalog.json` | 13 EODB modules | Yes. `ModuleCatalog.Load` from `Program.cs` |
| `source-applications/manifest.json` | Six reference repositories | Yes. `FileSourceManifest.Load` |
| `execution-plane/agents/definitions/agents.json` | 15 agent definitions | Yes. `AgentCatalogLoader.Load` |

`control-plane/architecture/system-architecture.md` defers to `docs/architecture/SYSTEM_ARCHITECTURE.md`. It is not a second runtime.

EODB domain notes that must be preserved:

- `control-plane/domain/eodb-domain-model.md`
- `control-plane/domain/sws-domain-glossary.md`
- `control-plane/domain/common-business-processes.md`
- `control-plane/domain/domain-relationships.md`
- `control-plane/domain/state-specific-variation.md`
- `docs/investigation/WORKSPACE_DISCOVERY_REPORT.md`
- `docs/investigation/EODB_COMMON_DOMAIN_ANALYSIS.md`

`eodb-domain-model.md` limits what the generator may persist: investor name, email, mobile, optional unit name, status, and state code. Other modules may be named on the blueprint and are not generated.

## 3. Execution plane, component by component

### 3.1 Platform API

Implemented in `execution-plane/platform-api/Controllers/FactoryControllers.cs` and `Program.cs`.

- Projects require `name`, `stateCode`, and `stateName` (`CreateProjectRequest`). There is no domain id, technology id, tenant id, or operating mode.
- Document upload accepts `.txt`, `.md`, `.csv`, `.docx`, `.xlsx`, `.pdf`, up to 20 MB, stored under `data/uploads/{projectId}/{guid}{extension}`.
- One workflow query parameter defaults to `requirement-to-project`.
- Approval body is `approver` and optional `comment`.
- Knowledge search and source indexing are exposed.
- `POST /mcp` implements `initialize`, `tools/list`, `tools/call`, and `ping`. Server name is `eodb-factory`, version `0.1.0`.
- Swagger title is `EODB Software Factory`.
- Health checks: database connectivity, and agent catalog size equals 15 (`AgentCatalogHealthCheck`).
- No authentication middleware and no `[Authorize]` on factory controllers. The only `Authorization` header in the solution is the OpenAI client in `AiProviders.cs`.
- Errors from `InvalidOperationException`, `ArgumentException`, and `FileNotFoundException` return HTTP 400.

`OpenTelemetry` ASP.NET Core tracing is registered. Agent spans are not defined in `Program.cs`.

### 3.2 Orchestration

Implemented in `execution-plane/orchestration/Orchestrator.cs`.

- `WorkflowCatalog` registers one workflow, `requirement-to-project`. Any other name throws `Workflow '{name}' is not registered.`
- Tasks move through `TaskStateMachine`: Created, Queued, Assigned, Running, WaitingForApproval, Completed, Failed, Cancelled. Illegal transitions throw. Test: `State_machine_rejects_a_skip_from_created_to_running`.
- `TaskBatches.TakeCompatible` takes at most two ready tasks whose `OwnershipPrefix` values do not overlap. The orchestrator then runs that batch one task after another. It does not use `Task.WhenAll`. Test: `Overlapping_ownership_is_not_batched_together`.
- A failed task is queued once (`Attempt < 2` after increment) and then Failed.
- The only static approval gate is `solution-architect` (`ApprovalAfter = true`). `AgentRuntime` also sets `RequiresApproval` for that agent.
- `ApproveAsync` requires a non-empty approver. For `solution-architect` it sets `SolutionBlueprint.Approved` and `BlueprintRecord.ApprovedBy`.
- `platform.project-generator` is `SystemStep = true`. It is not in `agents.json`.
- Approving the architect unblocks the rest of the same run, including file generation. There is no second gate before the write, and no final acceptance gate.
- `SaveRequirementsAsync` deletes and reinserts requirements and trace links. It does not invalidate approvals or blueprints.

### 3.3 Agent runtime

`AgentCatalogLoader` throws unless the file contains exactly 15 definitions. `AgentRuntime.HealthCheckAsync` returns healthy only when those 15 ids are unique.

`allowedTools` and `knowledgeScopes` are stored on `AgentDefinition`. `ExecuteAsync` does not filter tools by `allowedTools`. The ledger records this: the list is policy text, not a sandbox.

`ExecuteAsync` is a switch on `task.AgentId`. After the tool JSON is validated, `NarrateAsync` calls `IAIModelProvider.GenerateAsync` with `ContainsSourceCode = false` and a fixed EODB system prompt. The narrative is added after schema validation, so it is not part of the output schema.

Handlers that are domain-specific today:

| Agent id | Handler behaviour |
|---|---|
| `requirement-extraction` | Calls `IRequirementPipeline.AnalyzeProjectAsync` |
| `business-analyst` | Counts requirements by `Classification` |
| `domain-intelligence` | Loads `EodbModule` rows for matched module keys |
| `source-discovery` | Searches up to 12 requirements, 4 hits each, returns 20 distinct hits |
| `reusable-module` | Maps module key to `cite` when classification is `state-specific`, otherwise `pattern` or `none` |
| `solution-architect` | Builds `SolutionBlueprint` with a fixed search string `department approval investor registration common application form`, fixed investor endpoints, and `DatabaseScript.InvestorApplication()` |
| `database-architect` | Returns that same SQL script |
| `backend-developer` | Returns the service name `InvestorApplicationRules` |
| `frontend-developer` | Returns Razor pages `Index` and `Apply` |
| `api-integration` | Returns the two investor endpoints |
| `workflow-developer` | Statuses Draft, Submitted, UnderReview, plus Rejected if any requirement text contains `reject` |
| `documentation` | Section names only |
| `platform.project-generator` | Refuses when the blueprint is not approved, then calls `IProjectGenerator` |
| `qa-testing` | Lists trace-link test ids, or `TC-investor-name-required`. It does not start `dotnet test` |
| `security-review` | `SecretScan.ScanDirectory` on the generated path. Its `allowedTools` entry is `run_build`, which this handler does not call |
| `devops` | Static sentence: no deployment was performed. `allowedTools` is empty |

There is no document-analysis agent. Document extraction is a service used inside the requirement pipeline. There is no domain-discovery agent. `domain-intelligence` assumes the EODB catalogue already matched.

### 3.4 Document intelligence

`DocumentExtractor.ExtractAsync` supports:

| Extension | Locator |
|---|---|
| `.txt`, `.md` | `line {n}` |
| `.csv` | `row {n}` |
| `.docx` | `paragraph {n}` via Open XML |
| `.xlsx` | `{sheet}!row {n}` via Open XML shared strings |
| `.pdf` | `page {n}` via PdfPig (`UglyToad.PdfPig`) |

Unsupported extensions throw. There is no format sniffing beyond the extension, no document-type classifier, no heading tree, and no document version or content hash on `RequirementDocument`.

`RequirementTextExtractor` keeps a line when it matches `^(?:FR|BR|NFR|REQ)?[- ]?\d+[.\):\-]\s*(.+)$` or contains shall, must, should, or will, and the text is at least 20 characters. Duplicates are dropped case-insensitively. Vague wording (`etc`, `tbd`, `as applicable`, `reasonable`, `and so on`, `to be decided`, or `should` without shall or must) sets `Ambiguous` and caps confidence at 0.5. Test: `Extractor_keeps_normative_lines_and_marks_vague_text`.

The ledger says the automated test uploaded Markdown. PDF, DOCX, and XLSX compile and were not the file used in that test.

### 3.5 Requirement pipeline

`RequirementPipeline.AnalyzeProjectAsync`:

- Fails if the project has no documents.
- Fails if extraction returns nothing: `The factory will not invent them.`
- Assigns keys `REQ-{StateCode}-{sequence}`.
- Sets `ModuleKey` from `IModuleCatalog.Match` (best of three).
- Classifies with `RequirementPipeline.Classify`.
- Writes a `TraceLink` with `BR-{key}` and `TC-{key}` when the sentence contains shall or must.
- Copies catalogue source path and symbol onto further trace links. Those links are catalogue provenance, not indexed bodies.

`Classify` order, also documented in `control-plane/requirements/requirement-classification.md`:

1. `non-functional` for non-functional, response time, availability, an `nfr` prefix, or both "respond" and "second".
2. `integration` for payment gateway, `integrat`, nsws, digilocker, or sms.
3. `new-functionality` when no module scores at least 0.2.
4. `state-specific` when the module commonality is `state-specific`.
5. `department-specific` only when the text contains "department" and the module key is `department-service-catalogue` or `scrutiny-query`. Those keys are not in `eodb-module-catalog.json`, so this branch does not fire.
6. Otherwise `common-eodb`.

The catalogue modules present are: `investor-registration`, `caf`, `cfe-cfo`, `approval-routing`, `payments`, `documents`, `incentives`, `grievance-helpdesk`, `inspection`, `nsws`, `road-cutting`, `notifications`, `mis-reporting`. `road-cutting` is `state-specific`.

There is no stored distinction for explicit, inferred, suggested, and unresolved. Every saved row is an extracted sentence. Ambiguity and `GapReason` are the only gap signals. Conflicts and duplicates across different wording are not detected. `should`/`will` lines can be stored even when they are marked ambiguous.

`GapReason` is set for ambiguous text, for `new-functionality`, and for state-specific matches ("Cite it, and do not copy its procedure or department flow.").

### 3.6 Knowledge and source intelligence

`HybridKnowledgeSearch` loads chunks from the store and scores them as `0.6 * keyword + 0.4 * cosine`, plus 0.35 when the query contains the symbol. Hits below 0.15 are dropped. Origin is `index`. Catalogue matches are added with origin `catalog` and score `match.Score * 0.55`. Catalogue snippets are `EodbModuleSource.Note`, not file text.

`DeterministicEmbedding` is a 64-dimension stable hash. It does not call an embedding API.

`SourceCorpusIndexer`:

- Reads only manifest projects, and only paths inside the root (`PathGuard`). Test: `Path_guard_rejects_escape`.
- Extensions: `.cs`, `.cshtml`, `.aspx`, `.sql`, `.csproj`.
- Skips directories including `bin`, `obj`, `packages`, `node_modules`, `.git`, upload folders such as `IncentivesAttachmentsNew`, `GoCOIIncentiveAttachments`, `Uploaded`, and `App_Data`.
- Skips files larger than 8 MB.
- Files larger than 1 MB, including the TG-iPASS `General.cs` case described in the architecture doc, are signature-only. `CSharpSyntaxIndexer` also forces signatures when the string length exceeds 1,000,000.
- Roslyn walk is syntax only (`CSharpSyntaxTree.ParseText`). It is not a compilation. Methods are redacted by `SecretRedactor` and truncated at 2,500 characters. Chunk text stored by the indexer is capped at 4,000 characters. `FactoryDbContext` sets `KnowledgeChunk.Text` max length 4,000.
- SQL scanner reads `CREATE` procedure, table, view, and function names. Test: `Sql_scanner_reads_a_procedure_name` expects `USP_INSCFEDEPARTMENTAPPROVALS`.
- Web Forms scanner stores `Inherits` and `CodeBehind` only.
- Default file cap is 200 unless `MaxFiles` or an explicit file list is set.
- `ReplaceIndexedAsync` replaces chunks for the project key, limited by exact paths or a prefix.

`SecretRedactor` replaces lines matching password, pwd, secret, api key, connection string, account key, client secret, or jwt secret assignments with `[REDACTED]`. Test: `Parser_reads_a_method_and_redacts_a_secret_line`.

Index hits can carry `ProjectKey`, path, symbol, line range, and `GitCommit` from the manifest. Catalogue hits carry project, path, and symbol from the catalogue and do not carry a line range. The catalogue is not verified implementation evidence. Test: `Catalogue_matches_department_approval_without_inventing_a_body`.

`Real_reference_files_are_indexed_when_the_workspace_is_present` indexes three files when they exist: Meghalaya `InsertCFEDepartmentApprovals`, Nivesh Mitra `SaveDeptWiseWizardAsync`, and TG-iPASS `insertDepartmentProcess`. If a path is missing, the test returns without failing.

Chunks are keyed by source `ProjectKey` (TGIPASS, NIVESH_MITRA, and so on), not by factory project id and not by business domain. A search without `projectKey` scans every indexed chunk. Document text is not embedded.

There is no context assembler. Each handler calls search with its own query. Nothing stops an EODB catalogue match on a project that was not meant to be EODB, because every project uses the same `IModuleCatalog`.

### 3.7 Generation and validation

`ProjectGenerator.GenerateAsync`:

- Requires `blueprint.Approved`.
- Folder name is `{StateCode}-EODB` under the generated-projects root.
- Throws if that directory exists.
- Requires SQL to contain `CREATE TABLE` and rejects drop, alter, grant, revoke, exec, execute, xp_, truncate, insert, update, and delete (`SqlSafety`).
- Writes a six-project solution (`{Id}.Domain`, `.Application`, `.Infrastructure`, `.Api`, `.Web`, `.Tests`) plus `database/001_investor_application.sql`.
- The domain type is `InvestorApplication`. The rules check name, email, and mobile.
- README states the solution does not reference TG-iPASS, Nivesh Mitra, Meghalaya, TTAP, or TG Industries, and that only investor application intake is implemented.
- `ImplementedSlice` on `SolutionBlueprint` defaults to `investor-application`.
- Runs `SecretScan` for AccountKey, JwtSecret, `User ID=`, and `Password=`.
- Runs `git init` in the new folder and does not commit. `git` failure is swallowed.
- `StateIdentifier` rejects state codes that do not start with a letter.

`JsonSchemaValidator` checks that required properties exist and that their JSON types match. It is not a full JSON Schema validator. MCP input schemas are `{ "type": "object" }`. Tools check required fields in `McpHost`.

The factory test `Requirement_run_waits_for_approval_then_generates_a_project` is the pilot proof: a sample SRS reaches `WaitingForApproval`, writes nothing, and after approver `Reviewer` reaches `Completed`, with `Pilot.Api` present and `dotnet test` of `Pilot.Eodb.sln` passing. The test host writes under a temporary generated path (`FactoryTests` uses the app's `GeneratedPath`). `generated-projects/` in the repo contains `.gitkeep` only, per `CURRENT_STATUS.md`.

`McpHost` tools `generate_database_schema` and `generate_api_contract` return the investor script and the two investor routes with no project argument. `find_similar_workflow` returns sources of catalogue module `approval-routing`. `generate_project_structure` and `generate_module` call the generator only when the blueprint is approved.

`run_build` and `run_tests` start `dotnet` with an argument list and reject paths outside the generated root. There is no shell tool and no SQL execution tool. The DevOps agent has no deploy tool.

### 3.8 Persistence

`FactoryDbContext` entity sets: projects, documents, requirements, trace links, chunks, symbols, runs, tasks, approvals, audits, AI usage, artifacts, blueprints.

`Program.cs` calls `Database.EnsureCreatedAsync`. The default connection is SQLite at `data/factory.db`. If `ConnectionStrings:Factory` contains `Host=`, the host uses Npgsql. Otherwise a non-empty connection string uses SQLite.

`infrastructure/database/001_factory.sql` creates only `knowledge_chunks`, with an optional `vector(64)` column, and `CREATE EXTENSION vector`. It does not create the other EF entities. ADR-002 says this script is the later PostgreSQL contract and is not executed automatically. `infrastructure/docker-compose.yml` is a PostgreSQL 16 pgvector recipe. The ledger says Docker was not installed for the verified run, so Compose was not started.

`ApprovalRecord` stores task, project, approver, comment, and time. It does not store an artifact hash or a decision other than the act of approving. There is no reject API. `WaitingForApproval` can move to Cancelled or Failed by the state machine, but no controller exposes cancel.

`BlueprintRecord` is one row per project (`HasKey` on `ProjectId`).

No tenant column exists. List operations for projects and audits are global. Requirement and document reads filter by factory project id. Chunk reads filter only when a source project key is passed.

### 3.9 AI providers

`IAIModelProvider.GenerateAsync(AIRequest, CancellationToken)` is the only model method.

| Type | When |
|---|---|
| `MockAIModelProvider` | Default. Provider name `Mock`, model `mock-deterministic`. Fixed narrative. Token estimates are string length / 4. Cost 0 |
| `OpenAiChatProvider` | `AI:Provider` = `openai`. HTTP POST `{BaseUrl}/chat/completions`. Requires `AI:OpenAI:ApiKey`. Default model in appsettings: `gpt-4o-mini` |
| `AnthropicMessagesProvider` | `AI:Provider` = `anthropic`. HTTP POST `{BaseUrl}/messages` with header `anthropic-version: 2023-06-01`. Default model: `claude-3-5-haiku-latest` |
| `ResilientModelProvider` | The registered `IAIModelProvider`. Selects one primary from configuration |

`ResilientModelProvider` rejects calls with `ContainsSourceCode` when the provider is not Mock and `AllowExternalSourceTransmission` is false. It retries `HttpRequestException` and `TimeoutException` so that there are three attempts total (one try and two retries), with delays 200 ms and 400 ms. Other exceptions fail immediately. `AllowMockFallback` defaults to false; when true, a failed external call returns the mock narrative with `UsedFallback`. `AiGate` allows four concurrent model calls. Usage is stored in `AiUsageEntry`. Rates `InputUsdPerThousand` and `OutputUsdPerThousand` default to 0, so cost stays 0 until a rate is configured.

The process does not call a Cursor API. Cursor is the IDE.

Structured requirement, mapping, and blueprint JSON is produced by the C# handlers. The model only supplies `narrative`.

`.env.example` documents `AI__Provider`, `AI__AllowExternalSourceTransmission`, `AI__AllowMockFallback`, the two API key variables, and `ConnectionStrings__Factory`.

## 4. Tests that exist

`execution-plane/tests/FactoryTests.cs` contains 10 `[Fact]` methods:

| Test | What it locks |
|---|---|
| `State_machine_rejects_a_skip_from_created_to_running` | Task states |
| `Parser_reads_a_method_and_redacts_a_secret_line` | Indexer redaction |
| `Sql_scanner_reads_a_procedure_name` | SQL name scan |
| `Extractor_keeps_normative_lines_and_marks_vague_text` | Requirement extractor |
| `Catalogue_matches_department_approval_without_inventing_a_body` | Catalogue versus body |
| `Overlapping_ownership_is_not_batched_together` | Batch rule |
| `Path_guard_rejects_escape` | Path jail |
| `Health_lists_the_agent_catalog_and_search_returns_catalogue_provenance` | 15 agents, MCP `search_source_code`, catalogue origin |
| `Requirement_run_waits_for_approval_then_generates_a_project` | Pilot gate and generated `PILOT-EODB` |
| `Real_reference_files_are_indexed_when_the_workspace_is_present` | Optional real-file index |

Ledger result: 10 passed, 0 failed, about 17 seconds, SDK 10.0.401. That is the last recorded proof.

## 5. Domain-independent and EODB-specific

### Domain-independent enough to reuse

These parts do not encode a business rule of Ease of Doing Business, even when their types still use EODB names:

- Single host, modular projects, SQLite default, optional Npgsql (ADR-001, ADR-002).
- Task state machine, dependency unlock, sequential batches, audit rows, AI usage rows.
- Document extractors and the normative-line extractor.
- Hashing embedder, hybrid score, index versus catalogue origin.
- Syntax indexer, secret-line redaction, path jail, upload-folder skip list.
- Provider interface, mock provider, HTTP adapters, source-transmission gate, retry rule.
- JSON required-field checks, SQL create-only check, secret scan, generated-path jail for `dotnet`.
- Approval record shape and the rule that generation checks `Approved` before writing.
- Refusal to invent requirements when extraction returns nothing.
- Refusal to overwrite an existing output directory.

### EODB-specific

- `FactoryProject.StateCode` and `StateName` are mandatory and become the output folder `{STATE}-EODB`.
- `SolutionBlueprint` is a state EODB blueprint with investor endpoints and `ImplementedSlice = investor-application`.
- `EodbModule`, `IModuleCatalog`, and `knowledge-base/eodb-module-catalog.json`.
- Classifications `common-eodb`, `state-specific`, `department-specific`, and the integration keywords `nsws` and `digilocker`.
- Agent display name `EODB Business Analyst Agent` and tool name `search_eodb_module`.
- `ArchitectAsync` search text and the investor SQL, services, pages, and routes returned by later agents.
- `ProjectGenerator` types `InvestorApplication` and `InvestorApplicationRules`.
- `control-plane/domain/*` and the investigation reports.
- The product-name ban (TG-iPASS, Nivesh Mitra, Meghalaya, TTAP, TG Industries) is an EODB provenance rule and a workspace safety rule, because those repositories are the reference corpus on this machine.

A hospital or inventory document run through the current pipeline would still be matched to this catalogue. Nothing in `RequirementPipeline` or `ModuleCatalog` selects a domain.

## 6. Status by capability

| Capability | Status | Evidence |
|---|---|---|
| Local project and document API | Implemented | `ProjectsController`, `DocumentsController` |
| TXT, MD, CSV, DOCX, XLSX, PDF text extraction | Implemented | `DocumentExtractor` |
| Document classification, versions, heading tree | Missing | No types for them |
| Normative requirement lines, ambiguity flag | Implemented | `RequirementTextExtractor` |
| EODB module classification and gaps | Implemented | `RequirementPipeline` |
| Explicit / inferred / suggested / unresolved | Missing | No field |
| Conflict and duplicate detection | Missing | Only exact line dedupe |
| Domain detection and confirmation | Missing | No agent or service |
| Provisional domain model | Missing | No entity |
| EODB module catalogue | Implemented as a file and `ModuleCatalog` | 13 modules |
| Domain pack loader and versioning | Missing at the time of this assessment. Implemented afterwards; see [IMPLEMENTATION-STATUS.md](IMPLEMENTATION-STATUS.md) | Catalogue path was a single setting |
| Source index with provenance | Implemented, opt-in, capped | `SourceCorpusIndexer` |
| Semantic compilation, Java, Python, JavaScript index | Missing | Allowed extensions are C-family, SQL, csproj |
| Hybrid search | Implemented | In-process cosine over SQLite JSON |
| pgvector search | Planned script only | `001_factory.sql` |
| Context assembly per task | Missing | Ad hoc queries in `AgentRuntime` |
| 15 specialist definitions and one runtime | Implemented | `agents.json`, `AgentRuntime` |
| Tool allow-list enforcement | Not implemented | Policy text only |
| Prompt files as model prompts | Not implemented | Ledger |
| Architecture planning from NFRs | Not implemented | Blueprint is the investor slice |
| Investor-application generation after approval | Implemented | `ProjectGenerator`, pilot test |
| Generation for any other module or domain | Not implemented | Named on the blueprint only |
| Technology pack selection | Missing | `TargetFramework` is fixed `net10.0` in `SolutionBlueprint` |
| Validation stage report | Missing | Individual checks exist; no status enum across stages |
| QA execution inside the run | Not implemented | QA agent lists ids; the factory test runs `dotnet test` |
| Security scan of generated files | Implemented | `SecretScan` |
| Dependency vulnerability scan of generated output | Not implemented | Factory pins are documented in the ledger, not applied to generated projects as a scan |
| Human approval before write | Implemented for one gate | ADR-005, pilot test |
| Approval invalidation | Missing | Replace-requirements does not touch approvals |
| Multi-tenancy | Missing | No tenant key |
| API authentication | Missing | No middleware |
| External model calls in the verified test run | Not exercised | Ledger |
| Government deployment | Out of scope | DevOps handler, ADR-005 |

## 7. Limitations for other domains

1. Every project is a state EODB project. Creating a project without a state code is rejected.
2. The only catalogue is EODB. Keyword match will attach EODB modules to unrelated sentences that share words such as "department", "payment", or "report".
3. The architect prompt and the generator ignore any domain other than investor intake. Approval writes an investor system even when the matched modules were only names.
4. Reference search is a global index of the six EODB repositories. It is not bound to a factory project.
5. Agent contracts, health, and the loader require exactly the current 15 ids. Adding a domain-discovery agent is a behaviour change and breaks `Health_lists_the_agent_catalog_and_search_returns_catalogue_provenance` until that test is updated in the same change.
6. One approval both accepts the architecture and authorises the write. A universal factory needs those as separate decisions on a new workflow. Changing the pilot workflow would break `Requirement_run_waits_for_approval_then_generates_a_project`.
7. Persistence can store the current pilot. It cannot store pack versions, statement status, validation results, or approval validity.
8. PostgreSQL is optional and its SQL script does not cover the EF model. A new database engine is not required to fix the domain coupling.
9. The control-plane prompt library and several MCP generation tools describe a broader factory than the handlers implement. The handlers are the behaviour.

## 8. Security controls that already exist

- Reference roots are read through the manifest. Index writes go to the factory database, not back to the source tree.
- Path escape is rejected.
- Secret-shaped source lines are redacted before chunk storage.
- Citizen-upload directory names used by the indexer skip list are not indexed.
- External source transmission defaults off.
- Generated output cannot overwrite a folder and is scanned for a few secret markers.
- Generated projects are not given `ProjectReference` entries to the six products (`ProjectGenerator` writes only its own projects).
- `dotnet build` and `dotnet test` from MCP cannot leave `generated-projects`.
- SQL emitted for the pilot is a create script, and `SqlSafety` refuses data-changing keywords.
- The factory does not connect to the state applications' SQL Server or PostgreSQL databases (`control-plane/governance/security-policy.md`).

Controls that are policy or partial:

- `allowedTools` is not enforced.
- API has no caller identity. The approver is a string the client sends.
- Catalogue text can still describe sensitive mechanisms ("MD5", "Redis OTP") as notes. Those notes are not secret values, and they must not be expanded into secret values.
- `SecretScan` looks for four markers. It is not a complete secret scanner.
- Compose contains a local database password. That file was not started in the verified run. It must not be copied into prompts, embeddings, or generated projects.

## 9. Consequence for v2

The universal factory is an evolution of this host. The pilot workflow, the investor generator, the catalogue file, and the investigation documents stay in place until a named person accepts a change. New domains are added by packs and a new workflow, not by branching `if (state == ...)` and not by rewriting `RequirementPipeline.Classify` into a larger keyword list.
