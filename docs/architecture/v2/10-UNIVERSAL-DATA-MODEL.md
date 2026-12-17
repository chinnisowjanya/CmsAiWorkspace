# 10 — Universal data model

Status: statement-status, universal-kind, and domain-classification columns are on `RequirementRecord`. Knowledge chunks have nullable class and provenance columns from patch `005_knowledge_classes`. Context bundles are not stored. SQLite remains the default store. See [ADR-018](decisions/ADR-018-knowledge-and-context.md).
Date: 16 December 2026.

## Persistence decision

ADR-002 stands. The running store is SQLite at `data/factory.db`, created by `Database.EnsureCreatedAsync`. Npgsql is used only when `ConnectionStrings:Factory` contains `Host=`. `infrastructure/database/001_factory.sql` creates `knowledge_chunks` and an optional `vector(64)` column. It does not create the other tables. Those tables exist because EF creates them from the entity classes.

v2.0 adds columns and tables to the same EF model. It does not add Redis, a document database, or a graph database. A PostgreSQL deployment remains optional. If someone applies the SQL script as the PostgreSQL contract later, that script has to grow to the EF model. That script update is part of the implementation phase that turns on PostgreSQL, and it is not required while SQLite is the store.

`EnsureCreated` does not alter an existing SQLite file. The statement-status increment adds nullable text columns through `RequirementStatementSchema` after `EnsureCreated`, and the same statements are in `infrastructure/database/002_requirement_statement_status.sql`. The kind increment then adds `UniversalKind`, `DomainPackId`, `DomainPackVersion`, and `DomainLabel` through `RequirementClassificationSchema` and `003_requirement_kind_and_domain.sql`. Existing rows keep a null status and a null kind. Null status is not `Explicit`. Null kind is not `Functional`. The patches do not delete rows and do not change `knowledge_chunks`.

## Global configuration and project configuration

| Global, `appsettings.json` and environment | Project, rows in the factory database |
|---|---|
| `Factory` paths, `AI` provider, transmission flag, mock fallback, prices | Domain id, pack version, technology pack id, slice, operating mode |
| Process-wide pack files once loaded | Registered reference repository keys |
| SQLite path or the optional Host connection | Jurisdiction code and display name, optional |
| | Approvals, requirements, documents, blueprints |

There is no tenant implementation. Every project row will carry `TenantId` defaulting to `local` so a later filter has a column. All current queries behave as one tenant. List-all-projects remains a local-admin operation. A second tenant is not a goal of the first universal release.

Project isolation that **is** required now in the design, and missing in places:

| Data | Required filter | Today |
|---|---|---|
| Documents, requirements, trace links, artifacts, blueprint | Factory project id | Implemented |
| Runs | Project id on list when the caller passes it | `ListRunsAsync` can list all |
| Chunks of class `Document` | Factory project id | Document text is not chunked |
| Chunks of class `Implementation` | Source project key, and that key must be registered for the factory project | Filter is optional. Omitted key scans every indexed source project |
| Audits and AI usage | Retain global rows for a local install. Do not put requirement text in the audit detail | Audit detail is a short action string |

## Entity relationship diagram

The diagram is the target model. Entities marked "(now)" exist in `FactoryDbContext`. Entities marked "(new)" do not.

```mermaid
erDiagram
  TENANT ||--o{ PROJECT : owns
  PROJECT ||--o{ PROJECT_CONFIG : has
  PROJECT ||--o{ DOCUMENT : uploads
  DOCUMENT ||--o{ DOCUMENT_VERSION : versions
  PROJECT ||--o{ REQUIREMENT : extracts
  REQUIREMENT ||--o{ TRACE_LINK : traces
  PROJECT ||--o{ DOMAIN_DETECTION : detects
  PROJECT ||--o| PROVISIONAL_DOMAIN : may_have
  PROJECT ||--o{ REPOSITORY_REGISTRATION : registers
  PROJECT ||--o{ RUN : starts
  RUN ||--o{ TASK : contains
  TASK ||--o{ APPROVAL : approved_by
  PROJECT ||--o| BLUEPRINT : plans
  BLUEPRINT ||--o{ ARCH_DECISION : records
  PROJECT ||--o{ ARTIFACT : emits
  PROJECT ||--o{ VALIDATION_RESULT : checks
  PROJECT ||--o{ SECURITY_FINDING : scans
  SOURCE_PROJECT ||--o{ CHUNK : indexes
  SOURCE_PROJECT ||--o{ SYMBOL : indexes
  RUN ||--o{ AI_USAGE : records
  RUN ||--o{ AUDIT : records
  DOMAIN_PACK ||--o{ PROJECT_CONFIG : selected_by
  TECH_PACK ||--o{ PROJECT_CONFIG : selected_by
```

## Entities that exist

| Entity | Table role | Key |
|---|---|---|
| `FactoryProject` | `Id`, `Name`, `StateCode`, `StateName`, `Status`, `CreatedAt` | `Id` |
| `RequirementDocument` | Project, file name, stored path, media type, uploaded time | `Id` |
| `RequirementRecord` | Key, text, single `Classification`, module key, confidence, ambiguous, gap, source document, locator | `Id` |
| `TraceLink` | Requirement to rule, module, source path, symbol, generated component, test id | `Id` |
| `KnowledgeChunk` | Source project key, path, symbol, kind, lines, commit, text, embedding JSON | `Id` |
| `CodeSymbolRecord` | Source project key, path, kind, name, namespace, lines, commit | `Id` |
| `OrchestrationRun` | Project, workflow name, state, output path | `Id` |
| `OrchestrationTask` | Agent id, state, input and output JSON, error, attempt, approval flag, ownership, dependencies, system step | `Id` |
| `ApprovalRecord` | Task, project, approver, comment, time | `Id` |
| `AuditEntry` | Actor, action, detail, time | `Id` |
| `AiUsageEntry` | Provider, model, agent, tokens, cost, fallback flag | `Id` |
| `GeneratedArtifact` | Project, task, kind, name, content path | `Id` |
| `BlueprintRecord` | One per project: JSON, approved flag, approver, time | `ProjectId` |

`FactoryProject.StateCode` stays for the pilot. Universal projects use `ProjectConfiguration.JurisdictionCode` and may leave state code empty. Making state code optional is a behaviour change for `ProjectsController`, which currently rejects an empty state code. The pilot API path keeps the requirement until the new create-project contract is accepted. See [12-API-AND-MCP-CONTRACTS.md](12-API-AND-MCP-CONTRACTS.md).

## Entities to add

| Entity | Purpose | Notes |
|---|---|---|
| `Tenant` | `Id` default `local` | One row in the first release |
| `ProjectConfiguration` | Mode, domain id, pack version, technology pack id and version, slice id, jurisdiction | One current row per project |
| `DocumentVersion` | Hash, version number, document class | Class is `Requirement`, `DomainKnowledge`, `Reference`, or `Other` |
| `DomainPackRecord` | Id, version, maturity, manifest path | `eodb` `1.0.0` when the manifest exists. Not a copy of the catalogue |
| `TechnologyPackRecord` | Id, version, maturity | `dotnet` `1.0.0` `pilot` |
| `DomainDetectionRecord` | The `DomainDetection` fields and confirmation status | Confirmation status: `NotRequired`, `Pending`, `Confirmed`, `Corrected` |
| `ProvisionalDomainModel` | JSON of suggested terms, entities, processes, and the missing-pack statement | One per project when pack match is not established |
| `RepositoryRegistration` | Factory project id plus source project key | Does not copy the manifest |
| `ArchitectureDecisionRecord` | Project, blueprint version, title, rationale, requirement keys | Project ADRs, not the factory's `docs/decisions` |
| `ValidationResult` | Project, run, stage name, status, detail | Status enum of four values |
| `SecurityFinding` | Project, path, marker class | Populated from `SecretScan` and the forbidden-name scan |

`RequirementRecord` now has nullable `StatementStatus`, `StatementRuleId`, `StatementBasis`, `StatementEvidence`, `ClarificationNeeded`, `EvidenceRequirementKey`, `StatementReview`, `StatementReviewNote`, `UniversalKind`, `DomainPackId`, `DomainPackVersion`, and `DomainLabel`. `Classification` remains the pilot string. `ModuleKey` remains the catalogue key. `RequirementSetVersion` is not a column. Priority and implementation state are not columns.

`ApprovalRecord` gains `Decision` (`Approved`, `Rejected`, `Invalidated`), `ArtifactVersion`, and `Gate` (`domain`, `requirements`, `architecture`, `write`, `acceptance`). Existing rows are `Approved` at gate `architecture` for the pilot, which matches the only gate the code writes.

`KnowledgeChunk` gains `KnowledgeClass` and nullable `FactoryProjectId`. Implementation chunks leave `FactoryProjectId` null and keep `ProjectKey` as the source key. Document chunks set `FactoryProjectId` and must not be returned to other projects.

`AiUsageEntry` may gain `RunId`. It must not gain a prompt column.

## Versioning

| Object | Version rule |
|---|---|
| Domain pack | Semantic version on the manifest. Projects store the version they confirmed |
| Technology pack | Semantic version. Pilot behaviour is version `1.0.0` of slice `investor-application` |
| Document | Integer version per upload hash |
| Requirement set | Integer incremented when `SaveRequirementsAsync` replaces rows |
| Blueprint | Integer incremented when the architect writes a new JSON |
| Approval | Stores the artifact version it approved. A newer requirement set or blueprint invalidates gates that depend on it |

Invalidation order: requirement-set change invalidates requirement approval, architecture approval, write approval, and acceptance. Domain correction invalidates all of those. Architecture change invalidates write approval and acceptance. A new generation invalidates acceptance until the report is accepted again.

The pilot workflow does not use these version fields. One approval still sets `BlueprintRecord.Approved`.

## Relationships that must stay true

- A generated artifact's project id is the factory project, and the files live under that run's output path.
- A trace link's source path is either a catalogue note or an index path. It is not a `ProjectReference`.
- A chunk's text has already passed `SecretRedactor` when it came from the indexer.
- Deleting a factory project is not implemented. If it is added later, it deletes project rows and upload files for that project id and does not delete source repositories or other projects' generated folders.

## Indexes

Existing indexes: requirements by project id, chunks by source project key, symbols by project key and name, tasks by run id.

Add, when the columns exist: requirements by project id and requirement-set version; chunks by factory project id; validation results by project id and run id; approvals by project id and gate.

Cosine similarity stays in the process. ADR-002 already says an unfiltered index of every Web Forms page will not be acceptable. The 200-file default cap in `SourceCorpusIndexer` remains. Domain filters reduce what a query loads. They do not replace the cap.
