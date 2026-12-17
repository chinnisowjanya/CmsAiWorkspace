# ADR-020 — Universal generation pipeline

Status: **accepted**.
Date: 17 December 2026.
Related: ADR-005, ADR-009, ADR-013, ADR-017, ADR-019.

## Context

Phase 6 registered the `dotnet` technology pack. The only workflow remained `requirement-to-project` with one architecture approval that also authorized file writes. ADR-009 and ADR-013 required a separate universal workflow with write and acceptance gates plus an eleven-stage validation report.

## Decision

Register `universal-document-to-project` alongside the unchanged pilot workflow. Default remains `requirement-to-project`.

On the universal workflow only:

1. Domain discovery may wait for confirmation.
2. Business analyst waits for requirement-set approval.
3. Solution architect writes `ArchitectureBlueprint` and waits. Architecture approval does not create files.
4. `platform.generation-approval` waits for write approval.
5. `platform.project-generator` runs only when architecture and write approvals are present. It calls `ProjectGenerator` only for confirmed `eodb` + `investor-application`. Other domain/slice combinations return `Unimplemented` without creating a directory.
6. `IValidationReporter` stores eleven stage rows with statuses `Passed`, `Failed`, `Skipped`, or `Unimplemented`.
7. `platform.acceptance` waits. Failed stages cannot be accepted. Skipped or unimplemented stages require an acknowledging comment.

`IArchitecturePlanner` produces `ArchitectureBlueprint`. Non-EODB plans omit investor SQL. The modular-monolith scaffold is not built; those generation stages stay `Unimplemented`.

Pilot behaviour stays on ADR-005: one `solution-architect` approval still generates. The pilot may also receive a validation report without an acceptance wait when generation runs through the pilot path's reporter call after generation.

Approval rows store `Gate`, `ArtifactVersion`, and `Decision`. Patch `006_validation_and_approvals` adds additive columns and the `ValidationResults` table. Patches 002–005 are preserved.

## Consequences

Callers opt into universal gates by workflow name. Unsupported domains do not silently use the investor generator. Phase 8 cross-domain scenario fixtures remain separate work.
