# 15 — Architecture decisions

Status: index. ADR-001 through ADR-005 are accepted and unchanged. ADR-006 is accepted for the domain-pack split. ADR-007 is implemented for domain discovery. ADR-010 is implemented for knowledge isolation. ADR-012 is implemented for statement status, universal kind, and domain classification. ADR-014 through ADR-018 record the implementation deviations and are accepted. ADR-008, ADR-009, ADR-011, and ADR-013 are approved and not implemented.
Date: 16 December 2026.

Accepted pre-v2 records stay in `docs/decisions/`. v2 records are in [decisions/](decisions/).

## Accepted, and kept

| Id | Decision | v2 effect |
|---|---|---|
| [ADR-001](../../decisions/ADR-001-modular-monolith.md) | .NET 10 modular monolith, one host | Unchanged. The pack loader runs in that host |
| [ADR-002](../../decisions/ADR-002-sqlite-and-optional-postgres.md) | SQLite now, PostgreSQL when a host connection contains `Host=` | Unchanged. Later phases add nullable columns and the `DomainDiscoveries` table. They do not add a new database product |
| [ADR-003](../../decisions/ADR-003-reference-not-runtime.md) | Source applications are references, not dependencies | Unchanged |
| [ADR-004](../../decisions/ADR-004-tools-over-model-facts.md) | Tools establish facts, models narrate, mock by default | Unchanged. Universal kind and the EODB pack label are deterministic. The model does not write requirement rows |
| [ADR-005](../../decisions/ADR-005-approval-before-write.md) | Named approval of the solution architect before files are written | Unchanged. Domain confirmation does not write a project. The universal workflow was not added |
| [ADR-006](decisions/ADR-006-universal-core-and-packs.md) | Core plus domain packs | Domain pack and domain discovery are implemented. Technology pack registry is not |
| [ADR-007](decisions/ADR-007-domain-discovery-agent.md) | Add `domain-discovery` and stop hardcoding 15 agents | Implemented. Deviations are ADR-017 |
| [ADR-010](decisions/ADR-010-knowledge-isolation.md) | Knowledge classes and retrieval filters | Implemented. Deviations are ADR-018 |
| [ADR-012](decisions/ADR-012-requirement-statement-status.md) | Statement status, universal kind, and domain classification are separate | Implemented. Deviations are ADR-015 and ADR-016 |
| [ADR-014](decisions/ADR-014-phase-1-domain-pack-foundation.md) | Phase 1 scope and deviations | Accepted |
| [ADR-015](decisions/ADR-015-requirement-statement-status.md) | Statement-status scope and deviations from ADR-012 | Accepted |
| [ADR-016](decisions/ADR-016-universal-kind-and-domain-classification.md) | Universal kind, domain label, and deviations from ADR-012 | Accepted |
| [ADR-017](decisions/ADR-017-domain-discovery.md) | Domain discovery scope and deviations from ADR-007 | Accepted |
| [ADR-018](decisions/ADR-018-knowledge-and-context.md) | Knowledge classes, retrieval, context bundles, and deviations from ADR-010 | Accepted |

## Approved, not implemented

| Id | Title | Blocks |
|---|---|---|
| [ADR-008](decisions/ADR-008-project-configuration.md) | Project mode, domain, technology, optional jurisdiction | Not implemented. Discovery is stored on its own rows, not on `FactoryProject` |
| [ADR-009](decisions/ADR-009-approval-gates-by-workflow.md) | Extra gates on the universal workflow only | Phase 7 |
| [ADR-011](decisions/ADR-011-dotnet-first-technology-pack.md) | `dotnet` technology pack registry | Phase 6. Admission gate exists; the registry does not |
| [ADR-013](decisions/ADR-013-validation-report.md) | Four validation statuses and no production-ready claim | Phase 7. The "no production-ready claim" rule already matches the generator |

## Change template

Each v2 ADR records the current decision, the limitation, the alternative, the justification, the cost, the migration impact, and whether it is required now or can wait. None of them replace ADR-001 through ADR-005.

## Explicitly deferred decisions

| Topic | Current fact | When to reopen |
|---|---|---|
| Per-task model routing | One `AI:Provider` | A task needs a different model and a person sets the rates and the transmission flag |
| PostgreSQL as the default store | SQLite is the verified store. `001_factory.sql` is only `knowledge_chunks` | Docker exists and search no longer fits in-process cosine |
| API authentication and multiple tenants | No auth middleware | The host is exposed beyond one operator |
| Java, Python, Angular, React | Admission returns `Unimplemented`. No templates | A project requirement names that stack |
| A second established domain pack | Only `eodb` loads | A person authors and reviews the pack |
| External embedding API | 64-dimension local hash | ADR-002 is revised |

## Approval already used

The Phase 1 request accepted ADR-006 through ADR-013, the threshold `0.75`, the margin `0.10`, and stopping unsupported generation at `Unimplemented`. That approval was applied only to the domain-pack foundation. It was not used to start Phases 2 through 8 of the roadmap. `technology-packs/dotnet/pack.json` was not created.
