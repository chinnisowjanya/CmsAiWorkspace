# Phase 10 verification — advanced AI engineering

Date: 17 December 2026.
Command: `.\scripts\build.ps1` from the factory root.
Decision: [ADR-023](decisions/ADR-023-advanced-ai-engineering.md).
This file does not replace earlier phase verification files.

## Baseline

Phase 9 final (prerequisite gate): restore succeeded; build **0 warnings / 0 errors**; tests **82 passed, 0 failed, 0 skipped**.

Prerequisite artifacts confirmed:

| Check | Result |
|---|---|
| `AGENTS.md` | Present |
| `PHASE-7/8/9-VERIFICATION.md` | Present |
| ADR-018 … ADR-022 | Present |
| AgentRuntime + `agents.json` (16) | Present |
| `IAIModelProvider` / Mock | Present |
| Orchestrator + workflows | Present |
| ContextAssembler | Present |
| Generators + ValidationReporter | Present |
| Approval / admission | Present |

Phase 8/9 were not re-implemented as part of Phase 10.

## Final result

| Step | Result |
|---|---|
| Restore | Succeeded |
| Build | Succeeded. **0 warnings, 0 errors** |
| Test | **91 passed, 0 failed, 0 skipped** |

Net change versus Phase 9 baseline: **+9 tests**.

## Agent responsibilities

| Logical role | Existing agent / platform step |
|---|---|
| Requirement analyst | `business-analyst` |
| Domain specialist | `domain-intelligence` |
| Solution architect | `solution-architect` |
| Data architect | `database-architect` |
| API specialist | `api-integration` |
| Application developer | `backend-developer` (+ generation plan node) |
| Code reviewer | `security-review` + `platform.code-review` |
| Test engineer | `qa-testing` |
| Build/validation | `platform.build-validate` |
| Orchestrator | existing `Orchestrator` + `EngineeringCollaborationService` |

Agent JSON catalog size remains **16**. No second AgentRuntime.

## Agent contract design

- Types: `AgentTaskContract`, `AgentTaskResult` in `AiEngineering.cs`.
- Validator: `AgentContractValidator` rejects missing ids, mismatched task/agent ids, and invalid terminal statuses.
- Model narrative remains non-authoritative.

## Orchestration and dependencies

- `EngineeringCollaborationService` executes the requirement → domain → architecture → (data ‖ api) → generation-plan graph.
- Ownership prefixes prevent overlapping file ownership in a batch.
- Failed architecture blocks dependents; invalid structured output is rejected and does not flow downstream.
- Universal workflow adds `platform.code-review`, `platform.build-validate`, `platform.self-correction` after generation.
- Pilot `requirement-to-project` workflow shape unchanged.

## Context isolation

- `AgentKnowledgeAccess` extended for platform engineering steps (Technology only).
- Universal runs assemble context with `UsePilotEodbScope = false` so confirmed domain scope applies.
- Pilot runs retain EODB-scoped context.
- Secret redaction and budgets unchanged.

## Generation planning

- `GenerationPlanBuilder` requires approved architecture.
- Components carry requirement and architecture references.
- Duplicate file ownership detection.
- Plan `Approved` remains false until human write/architecture process authorizes generation.

## Code review

- `CodeReviewService` is read-only (`FilesModified = false`, `SelfApprovedCorrection = false`).
- Findings include severity, category, path, evidence, remediation.
- Persisted to `ReviewFindings` (migration 007).
- Deterministic checks: secrets, unsupported packages, forbidden names, traceability gaps.

## Self-correction

- `SelfCorrectionEngine` requires failure evidence + authorization.
- Rejects path escape, reference-repo writes, test removal, silent architecture/domain/technology/requirement changes.
- Limits (defaults): 2 attempts/generation, 3 files/attempt, 6 total files, 2MB output, 120s build/test.
- Workflow step evaluates correction; without an authorized structured proposal it records rejection/skip and does not false-accept.

## Approval gates

Preserved: domain, requirements, architecture, write, acceptance.
Added gate name: `correction`.
Agents cannot approve their own output. Successful builds do not replace acceptance.

## Provider routing status

- `ModelRouter` returns task-type preference metadata over configured `AI:Provider`.
- With Mock (default/tests): `RoutingImplemented = false` with documented limitations.
- Execution still uses existing `IAIModelProvider` / `ResilientModelProvider`.
- External source transmission still gated by `AI:AllowExternalSourceTransmission`.

## Observability and cost controls

- Correlation ids on collaboration, review, correction.
- Audit entries for correction evaluation.
- `AiEngineeringOptions`: max parallel tasks (2), retries, model-call and generation caps, correction limits.
- Cost: Mock has no real cost; router reports that limitation rather than inventing spend.

## Acceptance scenarios

| Id | Scenario | Result | Evidence |
|---|---|---|---|
| 1 | Complete agent collaboration | **Passed** | `Scenario1_and_2_and_3_collaboration_dependencies_and_invalid_output` |
| 2 | Invalid agent output rejected | **Passed** | Same test (`InjectInvalidOutput`) |
| 3 | Dependency failure blocks generation plan | **Passed** | Same test (`FailArchitecture`) |
| 4 | Code-review finding, read-only | **Passed** | `Scenario4_code_review_is_read_only_and_records_findings` |
| 5 | Authorized correction applies | **Passed** | `Scenario5_and_6_and_7_self_correction_boundaries` |
| 6 | Correction limit reached | **Passed** | Same test |
| 7 | Path escape / security boundary | **Passed** | Same test (escape + RemovesTests) |
| 8 | EODB investor regression | **Passed** | `Scenario8_eodb_investor_pilot_unchanged` |
| 9 | Banking/Healthcare/ERP isolation | **Passed** | `Scenario9_domain_isolation_and_routing_endpoint` (+ Phase 9 suite) |
| 10 | Model provider routing limitation | **Passed** | `Scenario10_model_router_reports_mock_limitation` |

## API / MCP

| Route | Purpose |
|---|---|
| `POST /api/projects/{id}/engineering/collaborate` | Run structured collaboration graph |
| `GET /api/projects/{id}/engineering/review-findings` | List persisted findings |
| `GET /api/projects/{id}/engineering/corrections` | List correction attempts |
| `GET /api/projects/{id}/engineering/routing` | Routing metadata + limits |
| `POST /api/projects/{id}/engineering/correct` | Apply authorized correction proposal |

No new MCP tools.

## Database / migrations

- Patch **007** (`AiEngineeringSchema`, `infrastructure/database/007_ai_engineering.sql`).
- Tables: `ReviewFindings`, `CorrectionAttempts`.
- Patches 002–006 preserved. Database not reset.

## Security verification

- Path jail on corrections.
- Reference repositories not written.
- Secrets scanned in review/validation.
- No API keys persisted in engineering records.
- Human gates preserved.

## Generated project verification

Investor pilot still writes `{State}-EODB` without `generation-manifest.json`. No unexpected banking/healthcare/ERP business apps generated by Phase 10.

## EODB pilot regression

Passed in Scenario 8 and existing factory/scaffold suites within the 91-test run.

## Deviations

- ADR-023 documents controlled collaboration and bounded correction.
- Model routing is metadata-complete for Mock; not claimed as live multi-model production routing.

## Known limitations

1. Automatic correction does not invent patches from model text; authorized structured proposals are required.
2. Multi-domain project confirmation remains a Phase 9 limitation.
3. Provider cost metering for Mock is unavailable.
4. Code-quality stage uses deterministic checks; it is not a substitute for full static analysis suites.
5. Phase 11 was not started.
