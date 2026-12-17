# ADR-021 — Generic .NET scaffold generator

## Status

Accepted — 17 December 2026.

## Context

Phase 7 introduced `ArchitectureBlueprint`, write/architecture gates, and eleven-stage validation. Non-EODB runs stopped at an unimplemented generation stage. The factory needed a **technology-pack-backed**, requirement-driven modular-monolith scaffold that does not replace the EODB investor generator and does not invent business rules for unsupported domains.

## Decision

1. Add `IGenericApplicationScaffoldGenerator` / `GenericDotNetScaffoldGenerator` behind the existing generation host (`AgentRuntime`), not a second runtime.
2. Register `modular-monolith-scaffold` on the existing `dotnet` `1.0.0` pack as **Implemented** with component `GenericScaffoldGenerator`, only after generator + build/test evidence.
3. Keep `investor-application` → `ProjectGenerator` for confirmed EODB. Do not redirect that slice to the scaffold generator.
4. Admit scaffold generation only when:
   - domain is confirmed,
   - domain pack exists and declares `modular-monolith-scaffold` as an implemented slice,
   - technology capability is implemented,
   - architecture and write approvals are present,
   - destination is inside the generated-projects root and does not overwrite.
5. Use **synthetic test-only** domain packs (for example `scaffold-fixture`) to prove Scenario A. Do not place them under `domains/` or present them as production packs.
6. Drive file writes from deterministic templates and accepted structured requirements. Model narration must not write arbitrary files.
7. Persist requirement-to-component traceability in `generation-manifest.json`.

## Consequences

- Healthcare / banking / ERP without packs remain unsupported; no EODB fallback.
- Production `eodb` does not gain generic scaffold generation until its pack explicitly declares the slice (out of scope for Phase 8).
- Technology `AllowedDomainIds` remains eodb-centric for investor; scaffold compatibility is domain-pack-slice gated instead.
- Unsupported domains still produce blueprints with honest `NotGenerated` / validation statuses.

## Trade-offs

| Choice | Trade-off |
|---|---|
| Separate generator vs extending `ProjectGenerator` | Avoids contaminating investor templates; slight duplication of path/safety patterns |
| Synthetic fixture packs | Proves the scaffold without claiming a new production domain |
| Structured entity phrases only | Prevents invented properties; free-form SRS lines are warnings, not entities |
| Mark capability Implemented in the same phase as the generator | Matches ADR-019 maturity rules; pack status tracks verified code |

## Deviations

- Supersedes ADR-020’s statement that modular-monolith scaffold generation is unimplemented, for this capability only.
- Artifact validation may `Passed` when an output path exists; provenance under `docs/` is not treated as product source for forbidden-name checks.
