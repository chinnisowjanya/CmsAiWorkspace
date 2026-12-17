# Implementation status

Date: 16 December 2026.
Baseline: [BASELINE-VERIFICATION.md](BASELINE-VERIFICATION.md).
Statement-status evidence: [PHASE-2-VERIFICATION.md](PHASE-2-VERIFICATION.md).
Kind and domain-classification evidence: [PHASE-3-VERIFICATION.md](PHASE-3-VERIFICATION.md).
Domain-discovery evidence: [PHASE-4-VERIFICATION.md](PHASE-4-VERIFICATION.md).
Knowledge and context evidence: [PHASE-5-VERIFICATION.md](PHASE-5-VERIFICATION.md).

## Phase 1 — domain packs

`.\scripts\build.ps1` after that change: restore up to date, build 0 warnings and 0 errors, tests 23 passed. Details remain in the Phase 1 section of the baseline and in [ADR-014](decisions/ADR-014-phase-1-domain-pack-foundation.md).

`eodb` `1.0.0` is loaded from `domains/eodb/pack.json`. `InvestorGenerationAdmission` admits only `eodb` + `dotnet` + `investor-application`. `ProjectGenerator` was not edited.

## Phase 2 — requirement statement status

`.\scripts\build.ps1` before the change: 23 passed, 0 failed, 0 warnings.
`.\scripts\build.ps1` after the change: restore up to date, build 0 warnings and 0 errors in about 4.2 seconds, tests **32 passed, 0 failed, 0 skipped**, about 24 seconds.

| Item | Where |
|---|---|
| Status and review enums | `execution-plane/shared/EodbFactory.Domain/StatementStatus.cs` |
| Assignment, inference, review | `execution-plane/shared/EodbFactory.Domain/StatementAssessor.cs` |
| Fields on `RequirementRecord` | `execution-plane/shared/EodbFactory.Domain/Entities.cs` |
| Pipeline | `execution-plane/requirement-engine/RequirementPipeline.cs` |
| Additive columns | `RequirementStatementSchema`, `infrastructure/database/002_requirement_statement_status.sql` |
| Review route | `POST /api/projects/{projectId}/requirements/{requirementKey}/review` |

`RequirementPipeline.Classify` is unchanged. The agent catalog still has 15 definitions. `requirement-to-project` still has one approval, at `solution-architect`.

## Phase 3 — universal kind and domain classification

`.\scripts\build.ps1` before the change: 32 passed, 0 failed, 0 warnings.
`.\scripts\build.ps1` after the change: restore up to date, build 0 warnings and 0 errors in about 4.1 seconds, tests **37 passed, 0 failed, 0 skipped**, about 18 seconds.

| Item | Where |
|---|---|
| Kind enum, parser, assessor | `execution-plane/shared/EodbFactory.Domain/UniversalKind.cs` |
| Domain label | `EodbDomainPack.Classify` in `execution-plane/domain-packs/DomainPackLoader.cs` |
| Fields on `RequirementRecord` | `UniversalKind`, `DomainPackId`, `DomainPackVersion`, `DomainLabel` |
| Additive columns | `RequirementClassificationSchema`, `infrastructure/database/003_requirement_kind_and_domain.sql` |

The pilot string `Classification` is still `RequirementPipeline.Classify`. The pack no longer returns that string. A missing pack is not replaced with `eodb`. Details and deviations are in [ADR-016](decisions/ADR-016-universal-kind-and-domain-classification.md).

## Phase 4 — domain discovery

`.\scripts\build.ps1` before the change: 37 passed, 0 failed, 0 warnings.
`.\scripts\build.ps1` after the change: restore up to date, build 0 warnings and 0 errors in about 23.9 seconds, tests **44 passed, 0 failed, 0 skipped**, about 36 seconds.

| Item | Where |
|---|---|
| Statuses and the discovery record | `execution-plane/shared/EodbFactory.Domain/DomainDiscovery.cs` |
| Detector and confirmation service | `execution-plane/domain-discovery/` |
| Signal lexicon, not a pack | `DomainSignalCatalog` |
| Table | `DomainDiscoverySchema`, `infrastructure/database/004_domain_discovery.sql` |
| Routes | `/api/projects/{projectId}/domain-discovery` |
| Agent | `domain-discovery` in `agents.json`. Catalog size is 16 |

`requirement-to-project` does not call discovery. Confirming a domain does not generate a project. Details and deviations are in [ADR-017](decisions/ADR-017-domain-discovery.md).

## Phase 5 — knowledge and context

`.\scripts\build.ps1` before the change: 44 passed, 0 failed, 0 warnings.
`.\scripts\build.ps1` after the change: restore up to date, build 0 warnings and 0 errors in about 8.5 seconds, tests **51 passed, 0 failed, 0 skipped**, about 45 seconds.

| Item | Where |
|---|---|
| Four classes and provenance fields | `KnowledgeClass`, `KnowledgeChunk`, patch `005_knowledge_classes` |
| Filtered hybrid search | `HybridKnowledgeSearch`, `KnowledgeScope` |
| Context bundle | `ContextAssembler`. It is not stored |
| Ingestion | `KnowledgeIngestionService` |
| Routes | `POST /api/projects/{id}/knowledge`, `POST .../knowledge/documents`, `POST .../context` |
| Agent classes | `AgentKnowledgeAccess` |

The unfiltered search used by the investor pilot still returns implementation rows and EODB catalogue notes. A healthcare or unconfirmed domain query does not. Details and deviations are in [ADR-018](decisions/ADR-018-knowledge-and-context.md).

## What is not implemented

- `universal-document-to-project`
- A second domain pack
- Requirement-set version columns
- Project mode, domain, and technology columns on `FactoryProject`
- Priority and implementation-state fields
- A technology-pack registry, or Java, Python, Angular, or React generation
- Banking, healthcare, or ERP packs
- A validation stage report
- An approved blueprint for an unsupported domain
- Persistence of context bundles

## Known limitations

- A null statement status means the row was stored before status existed, or status was not recorded. It is not `Explicit`. A null universal kind means the row was stored before kind existed. It is not `Unknown` and it is not `Functional`.
- The pilot approval still allows generation when an `Unresolved` row is present. The row stays visible. Blocking that approval would change the investor pilot, because the sample SRS contains an ambiguous sentence.
- `Suggested` and `Inferred` rows are excluded from the blueprint module list until a person accepts them. Accepting one does not change its status to `Explicit`.
- `department-specific` still does not fire. Those module keys are not in the catalogue.
- `001_factory.sql` is still only `knowledge_chunks`. Statement columns are patch `002`. Kind and domain columns are patch `003`. Discovery rows are patch `004`. Knowledge class and provenance columns are patch `005`. A null knowledge class is implementation evidence. It is not a document, domain, or technology row.
- A search with no scope fields still returns implementation rows and EODB catalogue notes. That is the pilot path. Isolation applies when a scope field is set.
- Context size uses `ceil(characters / 4)`. It is not a provider token count. The budget is `Context:MaxCharacters`, default 8000.
- Technology knowledge has an ingest contract and no pack registry. Domain text can be stored only for a registered pack, which is `eodb` `1.0.0`.
- A row can have `Classification` `new-functionality` and a null `DomainLabel`. The null label means no pack module matched. It is not a fabricated module.
- Discovery confirmation does not start `requirement-to-project`. The pilot still requires pack `eodb` on its own path.
- The domain signal lexicon is a fixed list. It is not a registered pack.
- TG-iPASS HEAD (`f216886`) still differs from the manifest commit (`37d55f5`).
- The factory folder is still not a Git repository.

## Next increment

Do not start it automatically. The next roadmap phase is the technology-pack framework: a `dotnet` pack manifest, with `ProjectGenerator` output unchanged. This increment did not register `universal-document-to-project`, a second domain pack, or a technology pack.
