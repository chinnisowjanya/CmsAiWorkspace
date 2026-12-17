# 08 — Agent and orchestration architecture

Status: the running catalog has 16 specialists in `execution-plane/agents/definitions/agents.json`, including `domain-discovery`, and one system step in `WorkflowCatalog`. `requirement-to-project` does not call `domain-discovery`. Each specialist receives a context bundle limited to the classes in [ADR-018](decisions/ADR-018-knowledge-and-context.md). See [ADR-017](decisions/ADR-017-domain-discovery.md).
Date: 16 December 2026.

The runtime stays one `AgentRuntime` and one `Orchestrator`. Specialist roles are JSON definitions. Adding a role is a catalog change plus a handler. It is not a new process. The project generator stays a platform step.

## Catalog evolution

| Agent id | Action | Why |
|---|---|---|
| `requirement-extraction` | Refactor contract | Still extracts. Universal path does not assign EODB module keys |
| `domain-discovery` | Add | No current agent selects a domain. `domain-intelligence` assumes the EODB catalogue |
| `business-analyst` | Refactor contract | Summarises kinds, gaps, duplicates, and conflicts. Does not approve |
| `domain-intelligence` | Refactor contract | Returns modules from the confirmed pack only |
| `source-discovery` | Retain | Searches index and catalogue. Universal path filters by mode and registered repositories |
| `reusable-module` | Refactor contract | Maps a statement to a pack module or records a gap. State-specific stays cite-only for EODB |
| `solution-architect` | Refactor contract | Calls `IArchitecturePlanner` on the universal path. Pilot path keeps `ArchitectAsync` |
| `database-architect` | Refactor contract | Emits the slice SQL from the technology pack. Pilot returns `DatabaseScript.InvestorApplication` |
| `backend-developer` | Refactor contract | Names services the slice will write. Pilot returns `InvestorApplicationRules` |
| `frontend-developer` | Refactor contract | Pilot returns Razor pages `Index` and `Apply` |
| `api-integration` | Refactor contract | Pilot returns the two investor routes |
| `workflow-developer` | Refactor contract | Pilot status list stays. Universal path marks extra statuses `Suggested` |
| `qa-testing` | Extend | Writes the validation rows it is allowed to run. Does not approve |
| `security-review` | Retain | Secret scan. Fails the task when findings are non-empty, as it does now |
| `documentation` | Retain | Names the README sections the generator writes |
| `devops` | Retain | No tools. States that no deployment ran |

`platform.project-generator` stays a system step with a handler and no row in `agents.json`.

Two further system steps exist only on `universal-document-to-project`:

| Step id | Role |
|---|---|
| `platform.generation-approval` | Checks that architecture approval is present, then waits for a named write approval. It does not call the model to decide |
| `platform.acceptance` | Attaches the validation report and waits for a named acceptance. Acceptance does not mark the software production-ready |

The pilot workflow does not include those steps. `AgentCatalogLoader`'s check for exactly 15 definitions changes only when `domain-discovery` is added, in the same change as `AgentCatalogHealthCheck` and `Health_lists_the_agent_catalog_and_search_returns_catalogue_provenance`. Until that change, the loader stays at 15. Proposed ADR: [decisions/ADR-007-domain-discovery-agent.md](decisions/ADR-007-domain-discovery-agent.md).

Document analysis is not a new agent. `IDocumentIntelligence` remains a service called by `requirement-extraction`.

## Contracts

Each specialist keeps `inputSchema`, `outputSchema`, `allowedTools`, `knowledgeScopes`, `maxInputCharacters`, and `timeoutSeconds`. The runtime today validates input and output with `JsonSchemaValidator` and does not enforce `allowedTools`. Enforcement is an extension: a handler may call only tools named on its definition. MCP calls from outside the runtime are a separate policy surface and stay on the tool list in `McpHost`.

Shared input for every current agent is `{ "projectId": "string" }`. That stays. Universal tasks add optional `runId`, which the orchestrator already puts in `InputJson`.

| Agent | Output required today | Universal output added |
|---|---|---|
| `requirement-extraction` | `requirements` | `statementStatus` on each item |
| `domain-discovery` | new: `detection` | The `DomainDetection` object |
| `business-analyst` | `summary`, `classifications` | `gaps`, `conflicts`, `duplicates` |
| `domain-intelligence` | `modules` | `packId`, `packVersion`, `packMatch` |
| `source-discovery` | `hits` | Hits already match `SearchHit` |
| `reusable-module` | `mappings`, `gaps` | `reusability` already in the handler payload |
| `solution-architect` | `blueprint` | `ArchitectureBlueprint` on the universal path |
| `database-architect` | `sql` | Empty string and `notGenerated` when the slice has no SQL |
| `backend-developer` | `services` | Slice service names only |
| `frontend-developer` | `pages` | Slice page names only |
| `api-integration` | `endpoints` | Slice endpoints only |
| `workflow-developer` | `statuses` | Statuses plus which ones are suggested |
| `qa-testing` | `testCases` | `validationStages` it executed |
| `security-review` | `findings` | Same. Non-empty fails the task |
| `documentation` | `sections` | Same |
| `devops` | `deployment` | The same refusal sentence |

Completion condition for every handler:

- Output JSON satisfies the definition's required properties, or the task fails.
- The handler does not set an approval record. `RequiresApproval` only asks the orchestrator to wait.
- The handler does not write under `generated-projects` except `platform.project-generator`.
- Timeout is `definition.TimeoutSeconds`, default 180 seconds when the definition is missing, which is the current `ExecuteAsync` behaviour for the system step.

## Tool allow-list by agent

These names match `agents.json` today. `domain-discovery` is new.

| Agent | Permitted tools |
|---|---|
| `requirement-extraction` | `extract_requirements` |
| `domain-discovery` | `detect_domain` |
| `business-analyst` | `classify_requirements` |
| `domain-intelligence` | `search_domain_module` |
| `source-discovery` | `search_source_code`, `get_method_implementation` |
| `reusable-module` | `map_requirement_to_module` |
| `solution-architect` | `create_project_blueprint` |
| `database-architect` | `generate_database_schema` |
| `backend-developer` | `generate_module` |
| `frontend-developer` | `generate_project_structure` |
| `api-integration` | `generate_api_contract`, `find_api_endpoint` |
| `workflow-developer` | `find_similar_workflow` |
| `qa-testing` | `run_tests`, `generate_traceability_matrix` |
| `security-review` | `run_build` is listed today and is not called. The enforced tool becomes the secret scan service, which has no MCP name yet. `run_build` stays available to MCP under the generated-path jail |
| `documentation` | `create_project_blueprint` |
| `devops` | none |
| `platform.project-generator` | `generate_project_structure` inside the host, after both approvals on the universal path |

`search_eodb_module` remains an alias of `search_domain_module` when the confirmed domain is `eodb`, so current MCP clients keep working. On any other domain the alias throws.

## Dependencies

Pilot order in `WorkflowCatalog.Get` stays byte-for-byte in behaviour:

`requirement-extraction` → `business-analyst` and `domain-intelligence` → `source-discovery` → `reusable-module` → `solution-architect` (approval) → database, backend, frontend, api, workflow, documentation → `platform.project-generator` → `qa-testing` and `security-review` → `devops`.

Universal order:

1. `requirement-extraction`
2. `domain-discovery` (dynamic approval when `confirmationRequired`)
3. `business-analyst` (approval of the requirement set), depends on extraction and discovery
4. `domain-intelligence`, depends on discovery and the requirement approval
5. `source-discovery`, depends on business-analyst. In Mode A the handler returns no implementation hits
6. `reusable-module`, depends on domain-intelligence and source-discovery
7. `solution-architect` (architecture approval)
8. Database, backend, frontend, API, workflow, documentation, with the same ownership prefixes as today: `spec/database`, `spec/backend`, `spec/frontend`, `spec/api`, `spec/workflow`, `spec/docs`
9. `platform.generation-approval`
10. `platform.project-generator`
11. `qa-testing`, `security-review`
12. `devops`
13. `platform.acceptance`

Ownership prefixes still use `TaskBatches.Overlaps`. The orchestrator still runs a batch of at most two tasks one after another.

## Task lifecycle

The state machine in `TaskStateMachine` is unchanged. Illegal transitions throw.

```mermaid
sequenceDiagram
  participant Orch as Orchestrator
  participant Run as AgentRuntime
  participant User
  Orch->>Run: Assigned then Running
  Run-->>Orch: Output JSON
  alt Requires approval
    Orch-->>User: WaitingForApproval
    User->>Orch: Approver name
    Orch->>Orch: Completed and unlock dependents
  else No approval
    Orch->>Orch: Completed and unlock dependents
  end
```

Failure and retry stay as implemented: one automatic requeue, then `Failed`. Dependents of a failed or cancelled task are cancelled with the existing error `A dependency failed or was cancelled.`

`ApproveAsync` special case for `solution-architect` (set `SolutionBlueprint.Approved`) stays for both workflows. Additional special cases on the universal workflow only:

- Approving `domain-discovery` writes the confirmed domain id.
- Approving `business-analyst` writes the requirement-set approval version.
- Approving `platform.generation-approval` sets write-approved on the project run.
- Approving `platform.acceptance` stores acceptance of the report and completes the run.

A correction comment on domain discovery that changes the domain id invalidates requirement-set, architecture, and write approvals for that project. The run does not continue into generation until those gates are passed again. This invalidation does not exist in `ApproveAsync` today.

## Agent prompts

`AgentRuntime.NarrateAsync` uses a fixed system prompt that forbids inventing requirements, procedure names, fees, or source code. That prompt becomes domain-neutral: it forbids inventing requirements, formulas, and source that tools did not return. The EODB sentence can remain on the pilot path.

`control-plane/prompts/*.md` stay unloaded. A later phase may append the pack's short task prompt to the system prompt when the prompt file is marked non-sensitive. Those files are not a source of business rules. Tool JSON remains the fact (ADR-004).

## Health

Today, healthy means 15 unique definitions. After ADR-007 is accepted and implemented, healthy means the file loaded, every id is unique, and every id in the file has a handler. The system steps are not required to appear in the file. The health message stops saying that 15 is the only legal size.
