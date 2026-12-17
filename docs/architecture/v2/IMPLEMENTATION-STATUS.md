# Implementation status

Date: 17 December 2026.
Baseline: [BASELINE-VERIFICATION.md](BASELINE-VERIFICATION.md).
Statement-status evidence: [PHASE-2-VERIFICATION.md](PHASE-2-VERIFICATION.md).
Kind and domain-classification evidence: [PHASE-3-VERIFICATION.md](PHASE-3-VERIFICATION.md).
Domain-discovery evidence: [PHASE-4-VERIFICATION.md](PHASE-4-VERIFICATION.md).
Knowledge and context evidence: [PHASE-5-VERIFICATION.md](PHASE-5-VERIFICATION.md).
Technology-pack evidence: [PHASE-6-VERIFICATION.md](PHASE-6-VERIFICATION.md).
Universal generation evidence: [PHASE-7-VERIFICATION.md](PHASE-7-VERIFICATION.md).
Generic scaffold evidence: [PHASE-8-VERIFICATION.md](PHASE-8-VERIFICATION.md).
Multi-domain expansion evidence: [PHASE-9-VERIFICATION.md](PHASE-9-VERIFICATION.md).
Advanced AI engineering evidence: [PHASE-10-VERIFICATION.md](PHASE-10-VERIFICATION.md).
Integration engineering evidence: [PHASE-11-VERIFICATION.md](PHASE-11-VERIFICATION.md).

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

## Phase 6 — technology pack framework

`.\scripts\build.ps1` before the change: 51 passed, 0 failed, 0 warnings.
`.\scripts\build.ps1` after the change: restore up to date, build 0 warnings and 0 errors in about 10.0 seconds, tests **59 passed, 0 failed, 0 skipped**, about 51 seconds.

| Item | Where |
|---|---|
| Contract and enums | `TechnologyPackContracts.cs` |
| Loader and registry | `execution-plane/technology-packs/TechnologyPackLoader.cs` |
| Compatibility service | `TechnologyCompatibilityService.cs` |
| Initial pack | `technology-packs/dotnet/pack.json` |
| API | `TechnologyPackController` |
| Tests | `TechnologyPackTests.cs` |
| Decision | [ADR-019](decisions/ADR-019-technology-pack-framework.md) |

### Status legend for Phase 6

| State | What it means |
|---|---|
| Implemented | Code and tests exist and the named capability is backed by a real component |
| Registered but not implemented | Listed on the `dotnet` manifest as planned or unimplemented; cannot pass generation admission |
| Planned | Roadmap item without a registered generator |
| Not started | Later phases |

| Item | State |
|---|---|
| Technology pack contract and in-process registry | Implemented |
| `dotnet` `1.0.0` pack manifest | Implemented |
| Capability `investor-application` | Implemented |
| Compatibility / admission inspection API | Implemented |
| Solution-architect technology inspection fields | Implemented |
| Technology knowledge gated by registered pack | Implemented |
| Capability `project-scaffolding`, `api-generation`, `razor-ui-generation`, `database-integration`, `unit-test-generation`, `build-validation` | Registered but not implemented |
| Capability `authentication-authorization`, `integration-test-generation`, `deployment-configuration` | Registered but not implemented |
| Capability `modular-monolith-scaffold` | Implemented (Phase 8; requires domain pack slice declaration) |
| Java / Python / Angular / React packs | Not started |
| Pack-owned investor `GenerateAsync` | Implemented via existing `ProjectGenerator` |
| Universal document-to-project workflow | Implemented in Phase 7 |
| Banking / healthcare / ERP draft domain packs | Implemented in Phase 9 |
| Phase 7 universal generation pipeline | Implemented |
| Phase 8 generic scaffold generator | Implemented |
| Phase 9 multi-domain expansion | Implemented |

`ProjectGenerator` output is unchanged. `requirement-to-project` still has one approval at `solution-architect`.

## Phase 7 — universal generation pipeline

`.\scripts\build.ps1` before the change: 59 passed, 0 failed, 0 warnings.
`.\scripts\build.ps1` after the change: restore up to date, build 0 warnings and 0 errors in about 2.7 seconds, tests **63 passed, 0 failed, 0 skipped**, about 20 seconds.

| Item | Where |
|---|---|
| `ArchitectureBlueprint` + planner | `ArchitectureBlueprint.cs`, `ArchitecturePlanner.cs` |
| Validation stages + reporter | `ValidationReport.cs`, `ValidationReporter.cs` |
| Universal workflow + gates | `WorkflowCatalog`, `Orchestrator.ApproveAsync` |
| System steps | `platform.generation-approval`, `platform.acceptance` in `AgentRuntime` |
| Persistence | patch `006_validation_and_approvals` |
| API | `ValidationController` |
| Tests | `UniversalGenerationTests.cs` |
| Decision | [ADR-020](decisions/ADR-020-universal-generation-pipeline.md) |

| Item | State |
|---|---|
| `universal-document-to-project` | Implemented |
| Architecture / write / acceptance gates | Implemented |
| Eleven-stage validation report | Implemented |
| Non-EODB generation without investor SQL | Implemented (blueprint + `Unimplemented` stages) |
| Modular-monolith scaffold generator | Implemented |
| Phase 8 scenario suite (A–J) | Implemented |

## Phase 8 — generic .NET scaffold generator

`.\scripts\build.ps1` before the change: 63 passed, 0 failed, 0 warnings.
`.\scripts\build.ps1` after the change: restore up to date, build 0 warnings and 0 errors in about 3.8 seconds, tests **74 passed, 0 failed, 0 skipped**, about 46 seconds.

| Item | Where |
|---|---|
| Contracts | `ScaffoldGeneration.cs` |
| Admission | `ScaffoldGenerationAdmission.cs` |
| Generator | `GenericDotNetScaffoldGenerator.cs` |
| Runtime wiring | `AgentRuntime`, `Program.cs` |
| Capability | `technology-packs/dotnet/pack.json` → `modular-monolith-scaffold` |
| API | `GET /api/projects/{id}/generation` |
| Tests | `ScaffoldGenerationTests.cs` |
| Decision | [ADR-021](decisions/ADR-021-generic-dotnet-scaffold-generator.md) |

| Item | State |
|---|---|
| `modular-monolith-scaffold` on `dotnet` 1.0.0 | Implemented (`GenericScaffoldGenerator`) |
| EODB investor generation | Unchanged; still `ProjectGenerator` |
| EODB + generic scaffold | Blocked (eodb pack does not declare the slice) |
| Healthcare / banking / ERP **business** generation | Unsupported (draft packs; slices unimplemented) |
| Synthetic `scaffold-fixture` | Test-only; not under `domains/` |
| Scenarios A–J | Verified |

## Phase 9 — multi-domain expansion (Banking, Healthcare, ERP)

`.\scripts\build.ps1` before the change: 74 passed, 0 failed, 0 warnings (Phase 8 final).
`.\scripts\build.ps1` after the change: restore up to date, build 0 warnings and 0 errors in about 4.6 seconds, tests **82 passed, 0 failed, 0 skipped**, about 55 seconds.

| Item | Where |
|---|---|
| Packs | `domains/banking`, `domains/healthcare`, `domains/erp` |
| Module catalogues | `knowledge-base/{banking,healthcare,erp}-module-catalog.json` |
| Generic pack loader | `GenericDomainPack`, `DomainModuleCatalog`, `DomainPackLoader` |
| Knowledge seeding | `DomainPackKnowledgeSeeder` |
| Discovery signals | `DomainSignalCatalog` |
| API | `DomainPackController` |
| Tests | `Phase9MultiDomainTests.cs` (+ regression updates) |
| Decision | [ADR-022](decisions/ADR-022-multi-domain-expansion.md) |

### Per-domain status

| Concern | Banking | Healthcare | ERP |
|---|---|---|---|
| Pack registration | Implemented (draft) | Implemented (draft) | Implemented (draft) |
| Discovery | Implemented | Implemented | Implemented |
| Glossary | Curated pack content | Curated pack content | Curated pack content |
| Entity catalogue | Present | Present | Present |
| Process catalogue | Present | Present | Present |
| Business-rule catalogue | Present (mostly unresolved/curated guardrails) | Present (no clinical CDS rules) | Present (no invented tax/policy) |
| Knowledge retrieval | Isolated by pack id/version | Isolated | Isolated |
| Architecture planning | Uses confirmed pack; no EODB SQL | Uses confirmed pack | Uses confirmed pack |
| Technology compatibility | Evaluated; investor not allowed | Evaluated; investor not allowed | Evaluated; investor not allowed |
| Generation capabilities | Unimplemented | Unimplemented | Unimplemented |
| Automated tests | Covered in Phase 9 suite | Covered | Covered |

Pack load ≠ fully supported product domain. Draft maturity means discovery, classification, and knowledge isolation work; it does not mean a production banking, clinical, or ERP application is generated.

## Phase 10 — advanced AI engineering

`.\scripts\build.ps1` before the change: 82 passed, 0 failed, 0 warnings (Phase 9 final).
`.\scripts\build.ps1` after the change: restore up to date, build 0 warnings and 0 errors, tests **91 passed, 0 failed, 0 skipped**.

| Item | Where |
|---|---|
| Contracts | `AiEngineering.cs` |
| Collaboration | `EngineeringCollaborationService` |
| Contracts validation | `AgentContractValidator` |
| Generation plan | `GenerationPlanBuilder` |
| Code review | `CodeReviewService` + `platform.code-review` |
| Self-correction | `SelfCorrectionEngine` + `platform.self-correction` |
| Model routing | `ModelRouter` (metadata; Mock = not live-switched) |
| Persistence | patch `007_ai_engineering` |
| API | `AiEngineeringController` |
| Tests | `Phase10AiEngineeringTests.cs` |
| Decision | [ADR-023](decisions/ADR-023-advanced-ai-engineering.md) |

| Capability | State |
|---|---|
| Structured agent contracts | Implemented |
| Dependency collaboration graph | Implemented |
| Generation plan from approved architecture | Implemented |
| Deterministic code review (read-only) | Implemented |
| Bounded self-correction | Implemented (authorized proposals only) |
| Universal workflow engineering steps | Implemented |
| Pilot workflow unchanged | Implemented |
| Live multi-model routing | Planned / metadata only under Mock |
| Autonomous unrestricted coding agents | Out of scope / not implemented |

## Phase 11 — integration engineering framework

`.\scripts\build.ps1` before the change: 91 passed, 0 failed, 0 warnings (Phase 10 final).
`.\scripts\build.ps1` after the change: restore up to date, build 0 warnings and 0 errors, tests **103 passed, 0 failed, 0 skipped**.

| Item | Where |
|---|---|
| Contracts | `IntegrationEngineering.cs` |
| Services | `execution-plane/integration-engineering/` |
| Blueprint integrations | `ArchitectureBlueprint.Integrations` |
| Technology capabilities | `technology-packs/dotnet/pack.json` |
| API | `IntegrationController` |
| Persistence | patch `008_integration_engineering` |
| Tests | `Phase11IntegrationEngineeringTests.cs` |
| Decision | [ADR-024](decisions/ADR-024-integration-engineering-framework.md) |

| Capability | State |
|---|---|
| REST HTTP client generation | Implemented |
| OAuth2 client-credentials config (secret refs) | Implemented |
| Webhook receiver | Implemented |
| SOAP / WSDL client | Unimplemented |
| Messaging adapters | Unimplemented |
| External DB / file exchange | Planned |
| Live external connectivity | Not claimed |

## What is not implemented

- Banking / healthcare / ERP **business** application generators
- Multi-domain project confirmation (mixed evidence stays ambiguous)
- Automatic model-invented file patches without authorized proposals
- Live multi-provider model switching as a production feature under Mock
- Live SOAP / messaging / payment / healthcare connectivity
- Project mode, domain, and technology columns on `FactoryProject`
- Java, Python, Angular, or React generation
- Auth, CQRS infrastructure, integration-test generation, non-SQLite databases
- Persistence of context bundles
- Integration review UI
- Phase 12

## Known limitations

- A null statement status means the row was stored before status existed, or status was not recorded. It is not `Explicit`. A null universal kind means the row was stored before kind existed. It is not `Unknown` and it is not `Functional`.
- The pilot approval still allows generation when an `Unresolved` row is present. The row stays visible. Blocking that approval would change the investor pilot, because the sample SRS contains an ambiguous sentence.
- `Suggested` and `Inferred` rows are excluded from the blueprint module list until a person accepts them. Accepting one does not change its status to `Explicit`.
- Scaffold generation additionally excludes `Unresolved` rows from business components even when the pilot helper still lists them as generation-set members.
- `department-specific` still does not fire. Those module keys are not in the catalogue.
- `001_factory.sql` is still only `knowledge_chunks`. Statement columns are patch `002`. Kind and domain columns are patch `003`. Discovery rows are patch `004`. Knowledge class and provenance columns are patch `005`. Validation/approvals are patch `006`. AI engineering tables are patch `007`. Integration requirements are patch `008`. A null knowledge class is implementation evidence. It is not a document, domain, or technology row.
- A search with no scope fields still returns implementation rows and EODB catalogue notes. That is the pilot path. Isolation applies when a scope field is set.
- Context size uses `ceil(characters / 4)`. It is not a provider token count. The budget is `Context:MaxCharacters`, default 8000.
- Technology knowledge can be registered only for a registered technology pack. Today that is `dotnet` `1.0.0`.
- A row can have `Classification` `new-functionality` and a null `DomainLabel`. The null label means no pack module matched. It is not a fabricated module.
- Discovery confirmation does not start `requirement-to-project`. The pilot still requires pack `eodb` on its own path.
- The domain signal lexicon is a fixed list. It is not a registered pack.
- Two generation capabilities are implemented: `investor-application` and `modular-monolith-scaffold`. The latter still needs a domain pack that declares the slice as implemented; banking/healthcare/erp declare it unimplemented.
- Scaffold entities require structured requirement phrasing; free-form text does not invent properties.
- Mixed-domain documents report alternatives; the factory does not yet model a multi-pack confirmed project.
- Draft domain packs are not legal, clinical, or financial certifications.
- Self-correction does not invent patches from model narrative; authorized structured proposals are required.
- Model routing under Mock reports advisory metadata only.
- Generated integration adapters are not live connectivity proofs; SOAP and messaging remain unimplemented.
- Integration validation is additive and does not replace the eleven core validation stages.
- The factory is not fully autonomous and is not production-ready certification.
- The factory folder is still not a Git repository.
- Configured reference repository roots may be absent on a given machine; this phase does not create or modify them.

## Next increment

Do not start it automatically. Phase 12 was not started. This increment did not add a new domain pack, a second technology stack, or automatic calls to real external systems.
