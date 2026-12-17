# 12 — API and MCP contracts

Status: the current routes are implemented. Routes and tools marked **proposed** are not.
Date: 16 December 2026.
Host: `EodbFactory.Api`. Swagger document title: `EODB Software Factory`. MCP server info name: `eodb-factory`, version `0.1.0`.

JSON uses the web defaults in `FactoryJson` plus a string enum converter on MVC. Task states appear as names such as `WaitingForApproval`.

## Platform API that exists

| Method | Path | Behaviour |
|---|---|---|
| GET | `/health` | Database connectivity and the configured agent definitions. The catalog has 16 specialists |
| GET | `/api/projects` | All projects |
| GET | `/api/projects/{id}` | One project or 404 |
| POST | `/api/projects` | Body `name`, `stateCode`, `stateName`, all required |
| GET | `/api/projects/{projectId}/documents` | Documents for the project |
| POST | `/api/projects/{projectId}/documents` | Multipart file, extensions txt, md, csv, docx, xlsx, pdf, max 20 MB |
| POST | `/api/orchestration/projects/{projectId}/runs?workflow=` | Default workflow `requirement-to-project` |
| GET | `/api/orchestration/runs/{runId}` | Run and tasks, or 404 |
| POST | `/api/orchestration/tasks/{taskId}/approve` | Body `approver`, optional `comment` |
| GET | `/api/knowledge/search` | Hybrid hits. Optional `q`, `projectKey`, `limit`, `knowledgeClass`, `factoryProjectId`, `domainPackId`, `domainPackVersion`, `technologyId`, `repositoryKeys`, and `requireConfirmedDomain`. A call that sets none of the scope fields keeps the pilot index-plus-catalogue result. The response does not include a filesystem path |
| POST | `/api/projects/{projectId}/knowledge` | Register document, domain, or technology text. Implementation text is rejected. An unknown domain pack is rejected. Secret markers are rejected and are not echoed |
| POST | `/api/projects/{projectId}/knowledge/documents` | Index uploaded documents for that project. Failures are counted. Existing rows are not deleted |
| POST | `/api/projects/{projectId}/context` | Assemble a task bundle for `agentId`. The bundle is not stored. Domain evidence requires a confirmed `eodb` discovery row |
| GET | `/api/knowledge/symbols?projectKey=&name=` | Symbol rows |
| GET | `/api/source-projects` | Manifest entries |
| POST | `/api/source-projects/index` | `IndexRequest` |
| GET | `/api/agents` | 16 definitions, including `domain-discovery` |
| POST | `/api/projects/{projectId}/domain-discovery` | Assess documents and requirements. Does not generate |
| GET | `/api/projects/{projectId}/domain-discovery` | Current discovery result, or 404 |
| POST | `/api/projects/{projectId}/domain-discovery/{discoveryId}/confirm` | Bind an identified candidate that has a registered pack. Actor label is not a verified identity |
| POST | `/api/projects/{projectId}/domain-discovery/{discoveryId}/reject` | Reject the current result |
| POST | `/api/projects/{projectId}/domain-discovery/{discoveryId}/reassess` | Keep the human decision and open a new assessment |
| GET | `/api/projects/{projectId}/requirements` | Requirement rows, including statement status when it was recorded |
| POST | `/api/projects/{projectId}/requirements/{requirementKey}/review` | Body `decision` (`Accepted` or `Rejected`) and optional `note`. Suggested and inferred rows only. Does not change text, classification, status, or source |
| GET | `/api/projects/{projectId}/requirements/trace` | Trace links |
| POST | `/mcp` | JSON-RPC |

Unknown MCP methods return JSON-RPC error `-32601`. Controller failures of type `InvalidOperationException`, `ArgumentException`, or `FileNotFoundException` return HTTP 400 with `{ "error": "message" }`.

There is no cancel endpoint and no authentication scheme. The statement review route is not a workflow gate. Domain confirmation does not start a run and does not approve generation. `POST /api/orchestration/tasks/{taskId}/approve` is still the only generation approval, and it still belongs to `solution-architect`. The approver string is not a verified identity.

## Platform API proposed

These routes are additive. The current create-project body stays valid for the pilot so existing callers that send a state code keep working.

| Method | Path | Purpose |
|---|---|---|
| POST | `/api/projects` | Accept an optional `mode`, `domainId`, `technologyPackId`, and `jurisdictionCode`. When `mode` is absent, behaviour stays today's state-code project |
| POST | `/api/projects/{id}/repositories` | Body `projectKey` must exist on the manifest and `readOnly` must be true |
| POST | `/api/projects/{id}/domain-confirmation` | Body `approver`, `domainId`. Used if confirmation is done outside the task approve route. The task approve route is sufficient and this route is optional |
| GET | `/api/domain-packs` | Manifests the registry can see. Empty until `eodb` is registered |
| GET | `/api/technology-packs` | Returns `dotnet` once its manifest exists. Does not list unimplemented packs as if they generate |
| GET | `/api/projects/{id}/validation` | Stage rows for the latest run |
| GET | `/api/projects/{id}/blueprint` | The stored blueprint JSON |

`POST /api/orchestration/projects/{id}/runs?workflow=universal-document-to-project` is the new workflow. Any other unknown name still throws, as `WorkflowCatalog.Get` does today.

Approval remains `POST /api/orchestration/tasks/{taskId}/approve`. The gate is determined by the task, not by a different URL.

## Domain pack interface

Defined in [03-UNIVERSAL-CORE-DESIGN.md](03-UNIVERSAL-CORE-DESIGN.md) and [04-DOMAIN-PACK-ARCHITECTURE.md](04-DOMAIN-PACK-ARCHITECTURE.md).

```csharp
public interface IDomainPack
{
    DomainPackManifest Manifest { get; }
    IReadOnlyList<DomainModule> Modules { get; }
    DomainClassification? Classify(string text, DomainModule? best);
}
```

`Classify` returns null when no module scores at least 0.2. The universal kind still stands. The EODB implementation returns `common-eodb`, `state-specific`, or `department-specific`. It does not return the pilot strings `integration` or `non-functional`.

`IDomainPackRegistry.Find` returns null for unknown ids. It does not return the EODB pack as a default.

## Technology pack interface

```csharp
public interface ITechnologyPack
{
    TechnologyPackManifest Manifest { get; }
    Task<GenerationResult> GenerateAsync(GenerationRequest request, CancellationToken cancellationToken);
    IReadOnlyList<ValidationCommand> ValidationCommands { get; }
}
```

`ValidationCommand` is `{ FileName: "dotnet", Arguments: ["test", path] }`. The host starts the process. The pack does not receive a shell string.

Slice `investor-application` adapts the current `IProjectGenerator`.

## Agent contracts

The machine-readable contracts remain `agents.json` plus the system step ids in `WorkflowCatalog`. [08-AGENT-AND-ORCHESTRATION-ARCHITECTURE.md](08-AGENT-AND-ORCHESTRATION-ARCHITECTURE.md) is the human-readable contract. A handler that emits JSON missing a required property fails `JsonSchemaValidator`, which is the current behaviour.

`domain-discovery` output:

```json
{
  "detection": {
    "detectedDomainId": "eodb",
    "detectedSubdomain": "",
    "confidence": 0.0,
    "evidence": [],
    "alternatives": [],
    "packMatch": "Established",
    "confirmationRequired": true
  }
}
```

The numbers and ids are an example of shape. A real response must come from `IDomainDetector`, not from this document.

## MCP

Protocol methods that exist: `initialize`, `tools/list`, `tools/call`, `ping`.

`tools/list` returns each name with `inputSchema` `{ "type": "object" }`. Required fields are checked in code.

### Tools that exist

| Tool | Required arguments | Implementation note |
|---|---|---|
| `search_source_code` | `query` | Hits filtered toward index and catalogue. Optional `knowledgeClass`, `domainPackId`, `technologyId`, `factoryProjectId`, `repositoryKeys`, and `requireConfirmedDomain` use the same isolation rules as the search API. The tool list is unchanged |
| `get_class_details` | `query` | Same search |
| `get_method_implementation` | `name` | Index hits, or a message that catalogue notes are not source |
| `find_api_endpoint` | `query` | Unfiltered search |
| `find_database_object` | `query` | Unfiltered search |
| `get_project_dependencies` | `projectKey` | Catalogue sources for that key |
| `search_eodb_module` | `query` | `ModuleCatalog.Match` |
| `get_business_rules` | `projectId` | Trace links that have a business rule key |
| `find_similar_workflow` | none in code | Returns sources of module `approval-routing` and ignores arguments |
| `compare_state_implementations` | `moduleKey` | Catalogue module plus a note that behaviour was not proven identical |
| `extract_requirements` | `projectId` | Runs the requirement pipeline |
| `classify_requirements` | `text` | `classification` from `RequirementPipeline.Classify`, plus `universalKind`, `domainPackId`, and `domainLabel` |
| `map_requirement_to_module` | `text` | Top catalogue matches |
| `generate_traceability_matrix` | `projectId` | Trace links |
| `create_project_blueprint` | `projectId` | Returns the stored blueprint or throws |
| `generate_database_schema` | none | Always `DatabaseScript.InvestorApplication()` |
| `generate_api_contract` | none | Always the two investor routes |
| `generate_project_structure` | `projectId` | Generator if the blueprint is approved |
| `generate_module` | `projectId` | Same as generate project structure |
| `run_build` | `projectPath` | `dotnet build` inside the generated root |
| `run_tests` | `projectPath` | `dotnet test` inside the generated root |

Each call writes an audit row with actor `mcp`, the tool name, and detail `ok`.

### Tools proposed

| Tool | Rule |
|---|---|
| `detect_domain` | Returns `DomainDetection` for a `projectId`. Does not confirm |
| `search_domain_module` | Requires `query` and uses the confirmed pack. `search_eodb_module` calls this when the pack id is `eodb` |
| `assemble_context` | Returns the context bundle metadata and the hit list, not a license to skip tools |
| `get_validation_report` | Returns stage rows |

`generate_database_schema` and `generate_api_contract` on the universal path require `projectId` and return the investor script only for the investor slice. For any other slice they return `{ "status": "Unimplemented" }` and do not emit investor SQL. Changing the current no-argument behaviour is a breaking MCP change. It is deferred until the universal workflow is on, and the pilot tests do not call these two tools. The factory test only asserts that `tools/list` contains `search_source_code`.

`find_similar_workflow` returns EODB `approval-routing` sources only when the confirmed domain is `eodb` or the caller is the pilot workflow. Otherwise it returns an empty list and does not substitute that module.

## Error contract

Proposed and current errors stay human-readable exceptions. The host does not invent a second error schema. Messages that must remain stable because tests or operators depend on them:

- `Cannot move a task from {from} to {to}.`
- `No requirements were found in the uploaded documents. The factory will not invent them.`
- `Refusing to generate files before the blueprint is approved.`
- `Generated project already exists at {root}. The factory will not overwrite it.`
- `Sending source code to an external model is disabled.`
- `Path escapes the allowed root.`
- `Approver name is required.`

## Compatibility

`Health_lists_the_agent_catalog_and_search_returns_catalogue_provenance` requires `/api/agents` to expose 15 definitions and MCP `tools/list` to include `search_source_code`. Those stay true until the change that adds `domain-discovery` updates the test in the same commit. This document does not perform that change.
