# Universal AI Software Factory — System Architecture v2.0

Status: architecture accepted for implementation in phases. **Domain packs, requirement statement status, universal kind, domain classification, domain discovery, knowledge classes, filtered retrieval, and per-task context assembly are implemented.** The universal workflow and technology-pack registration are not. Read [IMPLEMENTATION-STATUS.md](IMPLEMENTATION-STATUS.md) before treating a section below as running code.
Date: 16 December 2026.
Baseline: `docs/CURRENT_STATUS.md` (14 December 2026) and the source inspected on 16 December 2026.
The adopted design remains `docs/architecture/SYSTEM_ARCHITECTURE.md` and `docs/decisions/ADR-001` through `ADR-005`.

This folder specifies how the EODB Domain-Specific AI Software Factory evolves into a universal factory: one core, domain intelligence packs, and technology generation packs. It does not author domain packs for industries that are not already evidenced in this repository, and it does not claim those packs exist.

## Reading order

| Order | Document | What it decides |
|---|---|---|
| 1 | [00-CURRENT-STATE-ASSESSMENT.md](00-CURRENT-STATE-ASSESSMENT.md) | What the code actually does |
| 2 | [01-UNIVERSAL-SOFTWARE-FACTORY-VISION.md](01-UNIVERSAL-SOFTWARE-FACTORY-VISION.md) | Product scope and three operating modes |
| 3 | [02-SYSTEM-ARCHITECTURE.md](02-SYSTEM-ARCHITECTURE.md) | Planes, layers, flows, trust boundaries |
| 4 | [03-UNIVERSAL-CORE-DESIGN.md](03-UNIVERSAL-CORE-DESIGN.md) | Core services and which current types they reuse |
| 5 | [04-DOMAIN-PACK-ARCHITECTURE.md](04-DOMAIN-PACK-ARCHITECTURE.md) | Pack contract and the EODB pack |
| 6 | [05-TECHNOLOGY-PACK-ARCHITECTURE.md](05-TECHNOLOGY-PACK-ARCHITECTURE.md) | Generation stacks and support maturity |
| 7 | [06-DOCUMENT-AND-REQUIREMENT-INTELLIGENCE.md](06-DOCUMENT-AND-REQUIREMENT-INTELLIGENCE.md) | Ingestion, statement status, traceability |
| 8 | [07-DOMAIN-DISCOVERY-AND-KNOWLEDGE-ENGINE.md](07-DOMAIN-DISCOVERY-AND-KNOWLEDGE-ENGINE.md) | Detection, RAG, context assembly, provenance |
| 9 | [08-AGENT-AND-ORCHESTRATION-ARCHITECTURE.md](08-AGENT-AND-ORCHESTRATION-ARCHITECTURE.md) | Agents, tasks, approvals |
| 10 | [09-ARCHITECTURE-AND-PROJECT-GENERATION.md](09-ARCHITECTURE-AND-PROJECT-GENERATION.md) | Planning, generation, validation |
| 11 | [10-UNIVERSAL-DATA-MODEL.md](10-UNIVERSAL-DATA-MODEL.md) | Entities, persistence, isolation |
| 12 | [11-SECURITY-AND-GOVERNANCE.md](11-SECURITY-AND-GOVERNANCE.md) | Boundaries that stay in force |
| 13 | [12-API-AND-MCP-CONTRACTS.md](12-API-AND-MCP-CONTRACTS.md) | Current APIs and proposed contracts |
| 14 | [13-MIGRATION-PLAN-EODB-TO-UNIVERSAL.md](13-MIGRATION-PLAN-EODB-TO-UNIVERSAL.md) | Retain, refactor, extract, extend, defer |
| 15 | [14-IMPLEMENTATION-ROADMAP.md](14-IMPLEMENTATION-ROADMAP.md) | Phases and acceptance tests |
| 16 | [15-ARCHITECTURE-DECISIONS.md](15-ARCHITECTURE-DECISIONS.md) | Accepted decisions and approved ADRs |

Phase 1 evidence is in [BASELINE-VERIFICATION.md](BASELINE-VERIFICATION.md) and [IMPLEMENTATION-STATUS.md](IMPLEMENTATION-STATUS.md). Statement-status evidence is in [PHASE-2-VERIFICATION.md](PHASE-2-VERIFICATION.md). Kind and domain-classification evidence is in [PHASE-3-VERIFICATION.md](PHASE-3-VERIFICATION.md). Domain-discovery evidence is in [PHASE-4-VERIFICATION.md](PHASE-4-VERIFICATION.md). Knowledge and context evidence is in [PHASE-5-VERIFICATION.md](PHASE-5-VERIFICATION.md). Deviations are in [decisions/ADR-014-phase-1-domain-pack-foundation.md](decisions/ADR-014-phase-1-domain-pack-foundation.md), [decisions/ADR-015-requirement-statement-status.md](decisions/ADR-015-requirement-statement-status.md), [decisions/ADR-016-universal-kind-and-domain-classification.md](decisions/ADR-016-universal-kind-and-domain-classification.md), [decisions/ADR-017-domain-discovery.md](decisions/ADR-017-domain-discovery.md), and [decisions/ADR-018-knowledge-and-context.md](decisions/ADR-018-knowledge-and-context.md).

Proposed ADRs live in [decisions/](decisions/). ADR-006 is accepted for the domain-pack split. ADR-007 is implemented for domain discovery, with the deviations in ADR-017. ADR-010 is implemented for knowledge isolation, with the deviations in ADR-018. ADR-008, ADR-009, ADR-011, and ADR-013 are approved and not implemented. ADR-012 is implemented for statement status, universal kind, and domain classification, with the deviations in ADR-015 and ADR-016. ADR-014 through ADR-018 record implementation deviations. Accepted pre-v2 decisions stay in `docs/decisions/`.

## Diagram index

| Diagram | Document |
|---|---|
| High-level architecture | [02](02-SYSTEM-ARCHITECTURE.md) |
| Control plane and execution plane | [02](02-SYSTEM-ARCHITECTURE.md) |
| Core, domain packs, technology packs | [02](02-SYSTEM-ARCHITECTURE.md) |
| Document-to-project workflow | [02](02-SYSTEM-ARCHITECTURE.md) |
| Domain discovery and confirmation | [07](07-DOMAIN-DISCOVERY-AND-KNOWLEDGE-ENGINE.md) |
| RAG and context preparation | [07](07-DOMAIN-DISCOVERY-AND-KNOWLEDGE-ENGINE.md) |
| Agent orchestration sequence | [08](08-AGENT-AND-ORCHESTRATION-ARCHITECTURE.md) |
| Architecture approval and generation | [09](09-ARCHITECTURE-AND-PROJECT-GENERATION.md) |
| Project data model | [10](10-UNIVERSAL-DATA-MODEL.md) |
| Security and trust boundaries | [11](11-SECURITY-AND-GOVERNANCE.md) |
| EODB-to-universal migration | [13](13-MIGRATION-PLAN-EODB-TO-UNIVERSAL.md) |

## Locked names

These names are used with the same meaning in every v2 document.

| Name | Meaning |
|---|---|
| `requirement-to-project` | The existing workflow in `WorkflowCatalog`. It stays the EODB investor-application pilot. |
| `universal-document-to-project` | The proposed workflow. It is not registered in code. |
| `eodb` | The first domain pack. `domains/eodb/pack.json` is version `1.0.0`, maturity `established`. The loader is implemented. |
| `dotnet` | Named by investor-slice admission. There is no technology-pack registry yet. Maturity of generation remains the investor slice inside `ProjectGenerator`. |
| `platform.project-generator` | A system step, not a specialist agent. It is implemented. |
| `domain-discovery` | The specialist added in Phase 4. It is in `agents.json`. It is not a step of `requirement-to-project`. |
| Statement status | `Explicit`, `Inferred`, `Suggested`, or `Unresolved`. Nullable. Null is unrecorded, not `Explicit`. |
| Universal kind | `NonFunctional`, `Integration`, `Security`, `Data`, `Workflow`, `BusinessRule`, `Functional`, or `Unknown`. Independent of the EODB module. |
| Domain classification | Pack id, pack version, and the pack's label. For the pilot, pack `eodb` `1.0.0`. A missing match leaves the label empty. |
| Validation status | `Passed`, `Failed`, `Skipped`, `Unimplemented`. |
| Operating mode | `DocumentsOnly`, `DocumentsAndSource`, `DocumentsDomainAndSource`. |

## What this specification refuses to claim

- A generated solution is production-ready.
- Banking, healthcare, ERP, education, logistics, insurance, retail, or manufacturing packs exist.
- Java, Python, Angular, or React generators exist.
- The investor-application pilot has been replaced.
- Catalogue notes are source code.
- An inference is an approved requirement.

No application code was modified to write the original specification. Later phases added the domain-pack loader, statement status, universal kind, domain classification, and domain discovery described in [IMPLEMENTATION-STATUS.md](IMPLEMENTATION-STATUS.md). They did not add the universal workflow or a second generator.
