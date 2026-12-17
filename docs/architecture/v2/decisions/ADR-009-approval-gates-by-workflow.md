# ADR-009 — Approval gates by workflow

Status: **accepted and implemented** for `universal-document-to-project` in Phase 7. See [ADR-020](ADR-020-universal-generation-pipeline.md). `requirement-to-project` still has one approval (ADR-005).
Date: 16 December 2026. Implemented: 17 December 2026.
Related: ADR-005, which stays accepted for the pilot workflow.

## Current decision

ADR-005: the solution-architect task waits for a named approver. That approval sets `SolutionBlueprint.Approved`. The generator then runs in the same run. There is no separate write approval, no domain confirmation, no requirement-set approval, and no acceptance of a validation report. `ApproveAsync` does not invalidate anything when requirements are replaced.

## New requirement or limitation

The universal factory must confirm an uncertain domain, review requirements and gaps, approve architecture, approve the file write, and accept the validation report. A changed requirement or domain must invalidate downstream approvals. The pilot test approves once and expects `Completed` with a generated project, so the pilot cannot gain four extra waits.

## Proposed alternative

Leave `requirement-to-project` on ADR-005. On `universal-document-to-project` only, add waits for domain discovery when required, business-analyst requirement review, solution-architect architecture approval, `platform.generation-approval`, and `platform.acceptance`. Store gate id and artifact version on `ApprovalRecord`. Invalidated approvals do not allow generation.

Agents still cannot insert `ApprovalRecord`. The client-supplied approver name remains the local-install identity until a later security ADR says otherwise.

## Technical justification

`AgentExecutionResult.RequiresApproval` and `ApprovalAfter` already stop a run. The pilot and universal workflows are different step lists in `WorkflowCatalog`. Splitting workflows is cheaper and safer than parameterising the pilot gate.

## Cost and complexity

Medium. More task states per universal run. Pilot path stays a single wait. Operators must learn that the new workflow stops more than once.

## Migration impact

Default workflow name remains `requirement-to-project`. No existing API client hits the new gates unless it passes the new workflow name. ADR-005's text is not rewritten.

## Timing

Required before Phase 7. Not required for pack seams.
