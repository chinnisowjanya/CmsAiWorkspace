# 14 — Implementation roadmap

Status: proposed for Phases 3 through 8. The domain-pack work in Phases 1 and 2 below was implemented on 16 December 2026. See [IMPLEMENTATION-STATUS.md](IMPLEMENTATION-STATUS.md). Do not treat later phases as started.
Date: 16 December 2026.

No calendar dates are assigned. Effort is relative to the current seven-project host and the ten existing tests: **Small** is a seam inside current types, **Medium** is a new service with tests and no new infrastructure, **Large** is a new generation slice.

Every phase ends with `.\scripts\build.ps1` or the equivalent `dotnet test execution-plane/EodbFactory.slnx`, including `Requirement_run_waits_for_approval_then_generates_a_project`. A phase that changes generation or orchestration is not done until that test passes. That is the existing rule in `AGENTS.md`.

## Phase 0 — Current-state assessment

| | |
|---|---|
| Objective | Record what the code does and the target architecture |
| Components | Documentation only |
| Dependencies | None |
| Deliverables | `docs/architecture/v2/*` |
| Acceptance | The assessment cites files, types, and tests. Proposed behaviour is labelled proposed. The pilot workflow is unchanged |
| Risks | Docs drift from later code. Mitigation: the assessment names the ledger date and says the tests were not re-run on 16 December 2026 |
| Tests | None added |
| Effort | This specification |
| Done when | A reader can tell implemented from missing without opening a second design |

## Phase 1 — Universal core seams

| | |
|---|---|
| Objective | Introduce core interfaces that delegate to current implementations |
| Components | `Contracts.cs`, composition in `Program.cs`. No handler behaviour change |
| Dependencies | Phase 0 accepted |
| Deliverables | Interfaces from [03-UNIVERSAL-CORE-DESIGN.md](03-UNIVERSAL-CORE-DESIGN.md) with adapters: document, extractor, catalogue-backed EODB pack, current generator as investor slice, current model provider |
| Acceptance | The host still loads 15 agents. Create-project still requires a state code. A new test shows the EODB adapter returns module `approval-routing` for a department-approval sentence, and a test double registry returns null for domain `healthcare` |
| Risks | Accidental change to `Classify` order. Mitigation: keep `RequirementPipeline.Classify` as the adapter body |
| Tests | Existing ten, plus the registry double test |
| Effort | Medium |
| Done when | `dotnet test` passes and no workflow step list changed |

Implemented on 16 December 2026 together with the pack file from Phase 2. The host still loads 15 agents. Create-project still requires a state code. `EodbDomainPack.Classify("department-wise approval routing")` returns module `approval-routing`. `Find("healthcare")` returns null. The workflow step list is unchanged.

## Phase 2 — Domain pack framework and EODB pack

| | |
|---|---|
| Objective | Load `eodb` from a manifest that references current files |
| Components | New `domains/eodb/pack.json` only. Catalogue and domain markdown stay put |
| Dependencies | Phase 1 |
| Deliverables | `IDomainPackRegistry`, manifest, adapter over `ModuleCatalog` |
| Acceptance | Pack version is stored in the manifest. `Find("eodb")` returns 13 modules. `Find("healthcare")` returns null. Catalogue test `Catalogue_matches_department_approval_without_inventing_a_body` passes |
| Risks | A second copy of the catalogue diverges. Mitigation: the manifest holds a path, not a copy |
| Tests | Registry tests. Existing catalogue test |
| Effort | Medium |
| Done when | The pilot still uses the same keyword match and the healthcare id does not resolve to EODB |

Implemented on 16 December 2026 for `eodb` only. `domains/eodb/pack.json` is version `1.0.0` and references `knowledge-base/eodb-module-catalog.json`. It does not copy it. A second domain id fails to load. The catalogue test `Catalogue_matches_department_approval_without_inventing_a_body` still passes. Provisional models and domain discovery were not part of this increment.

## Phase 3 — Generic document and requirement intelligence

| | |
|---|---|
| Objective | Separate universal kind from EODB domain classification on the new path |
| Components | `RequirementRecord` fields, `RequirementPipeline` |
| Dependencies | Phase 2 |
| Deliverables | `StatementStatus`, `UniversalKind`, `DomainClassification`. Pilot still fills `Classification` |
| Acceptance | The sample SRS in `Requirement_run_waits_for_approval_then_generates_a_project` still yields `state-specific`, ambiguous, and `integration`. A universal-path unit test on a sentence with "DigiLocker" does not set universal kind `Integration` unless the sentence also matches the domain-neutral integration rule. Empty documents still throw the invent-nothing error |
| Risks | Two classifiers disagree on the pilot. Mitigation: pilot keeps the single string from `Classify` |
| Tests | Existing extractor and pilot tests, plus one universal-kind test |
| Effort | Medium |
| Done when | Statement status cannot be set to approved by the model provider. No provider call writes requirements |

The statement-status part of this phase was implemented on 16 December 2026 as the requirement-status increment. See [PHASE-2-VERIFICATION.md](PHASE-2-VERIFICATION.md) and [ADR-015](decisions/ADR-015-requirement-statement-status.md). Universal kind and the separate domain label were implemented later the same day. See [PHASE-3-VERIFICATION.md](PHASE-3-VERIFICATION.md) and [ADR-016](decisions/ADR-016-universal-kind-and-domain-classification.md). `requirement-to-project` was not given a second gate.

## Phase 4 — Domain discovery

| | |
|---|---|
| Objective | Detect, score, and confirm a domain on the universal workflow |
| Components | `IDomainDetector`, `agents.json`, `AgentRuntime`, `WorkflowCatalog`, health check, `FactoryTests` health assertion |
| Dependencies | Phase 3. ADR-007 accepted |
| Deliverables | Agent `domain-discovery`. Confirmation threshold 0.75 and margin 0.10 as configuration defaults |
| Acceptance | An EODB sample scores `eodb` and can load the pack. A hospital fixture does not load EODB modules. Low confidence or a missing pack sets `confirmationRequired`. The pilot workflow step list is unchanged |
| Risks | Health test expects 15 agents. Mitigation: update that assertion in the same change, to 16 definitions and unique ids |
| Tests | Detector fixtures for EODB, healthcare wording, and an unknown industry. Pilot approval test unchanged |
| Effort | Medium |
| Done when | Confirmation waits for a non-empty approver and records `Confirmed` or `Corrected` |

Implemented on 16 December 2026. The agent is registered. Confirmation is a separate route and is required even when confidence is high. Unsupported domains stay unsupported. `requirement-to-project` was not changed. See [PHASE-4-VERIFICATION.md](PHASE-4-VERIFICATION.md) and [ADR-017](decisions/ADR-017-domain-discovery.md).

## Phase 5 — Knowledge and context

| | |
|---|---|
| Objective | Filter retrieval and assemble a per-task context bundle |
| Components | `HybridKnowledgeSearch`, new assembler, chunk fields |
| Dependencies | Phase 4 |
| Deliverables | Knowledge class, project filter, repository registration, `IContextAssembler` |
| Acceptance | Mode A returns no implementation hits. Mode B returns index hits only for registered keys, with path, symbol, and line range when stored. Catalogue hits for the pilot still use origin `catalog`. Context bundle excludes other projects' documents |
| Risks | Pilot architect search starts returning nothing. Mitigation: pilot path keeps today's search calls |
| Tests | `Real_reference_files_are_indexed_when_the_workspace_is_present` when the files exist. A new test that a second project cannot read the first project's document chunk |
| Effort | Medium |
| Done when | Assembler output is bounded by `maxInputCharacters` and is not persisted as a prompt archive |

Implemented on 16 December 2026. The four knowledge classes, filtered retrieval, and per-task context bundles are in the core. The bundle is not stored. The pilot search calls stay unfiltered. Repository registration on `FactoryProject` was not added; a public context request with no repository keys returns no implementation hits. See [PHASE-5-VERIFICATION.md](PHASE-5-VERIFICATION.md) and [ADR-018](decisions/ADR-018-knowledge-and-context.md). Phase 6 was not started.

## Phase 6 — Technology pack framework

| | |
|---|---|
| Objective | Describe `dotnet` as a pack and keep the investor slice |
| Components | `technology-packs/dotnet/pack.json`, registry, `ProjectGenerator` unchanged in output |
| Dependencies | Phase 1. Can proceed in parallel with Phases 3 to 5 after Phase 1 |
| Deliverables | Manifest maturity `pilot`, slice `investor-application` |
| Acceptance | Requesting slice `investor-application` for domain `eodb` still produces the pilot tree. Requesting it for another domain throws before creating a directory. Requesting pack `java` throws "not implemented" and creates nothing |
| Risks | Folder name changes and breaks the pilot test. Mitigation: `{StateCode}-EODB` stays for this slice |
| Tests | Pilot generation test. One negative test for domain mismatch |
| Effort | Small |
| Done when | No other language pack is registered |

## Phase 7 — Universal generation pipeline

| | |
|---|---|
| Objective | Plan, gate, generate, and report without using the investor slice for other domains |
| Components | Planner, `ApproveAsync`, validation reporter, universal workflow |
| Dependencies | Phases 4, 5, and 6. ADR-009 and ADR-013 accepted |
| Deliverables | `ArchitectureBlueprint`, gates for requirements, write, and acceptance, `ValidationResult` rows |
| Acceptance | Universal workflow: architecture approval does not write files; write approval does; existing output directory is not overwritten; report contains the eleven stages with honest statuses; investor SQL is absent when the domain is not `eodb`. Pilot workflow: one approval still generates and `dotnet test` of the generated solution passes |
| Risks | Large behaviour change. Mitigation: separate workflow name, default remains `requirement-to-project` |
| Tests | Pilot test. A universal test that stops before write when the write gate is not approved. A secret-scan failure test already implied by `SecretScan` |
| Effort | Large |
| Done when | The report never uses a status outside `Passed`, `Failed`, `Skipped`, and `Unimplemented`, and the README does not say production-ready |

The scaffold slice `modular-monolith-scaffold` is optional inside this phase. If it is not built, generation stages for non-EODB projects stay `Unimplemented` and the phase can still complete. Shipping the scaffold is a follow-on inside Phase 7 only when accepted data statements are the sole source of entities.

## Phase 8 — Cross-domain pilots

| | |
|---|---|
| Objective | Run the architectural scenarios as tests |
| Components | Test fixtures under the factory test project. No new industry packs |
| Dependencies | Phase 7 |
| Deliverables | Five scenario tests |
| Acceptance | The table below |
| Risks | Fixtures drift into fake regulations. Mitigation: fixtures are short requirement lines written for the test, not clinical or banking rulebooks |
| Tests | Named below |
| Effort | Medium |
| Done when | All five pass and the EODB pilot test still passes |

### Scenario tests

| Scenario | Fixture idea | Pass condition |
|---|---|---|
| A EODB | The existing sample SRS, universal or pilot workflow | Domain `eodb`, pack selected, module provenance origin `catalog` or `index`, investor slice only when that workflow is the pilot or the slice was approved. Independent output: no reference to the six products as project references |
| B Healthcare | Sentences about patient registration and appointments | Domain id is not loaded as EODB. No module key `caf`, `investor-registration`, or `approval-routing`. Ambiguous or missing clinical statements are `Unresolved`. Blueprint exists. Generation stages `Unimplemented` unless a scaffold was approved. EODB SQL file name is absent |
| C ERP | Sentences about inventory, purchase, and stock | Domain not EODB. Statements trace to the fixture locators. Blueprint names entities only from those sentences. No invented reorder formula |
| D Unknown | Sentences with no pack keyword overlap | `packMatch` is `None` or `Provisional`. User confirmation is required. The result does not say an established pack exists |
| E Documents plus source | A tiny temp folder registered as a reference, plus a requirement file | Index hit includes path, symbol, and line range. The reference folder's file timestamp is unchanged. Generated or blueprint output does not link the new project to that folder as a build reference |

Scenario A on the pilot workflow is the existing test. Scenario A on the universal workflow is additional and must not delete the existing test.

## Completion of the first universal release

The first universal release is Phases 1 through 8 without a requirement to implement Java or a second established domain pack. It is complete when:

- The EODB investor pilot builds and tests.
- A non-EODB document run cannot see the EODB catalogue.
- Human gates on the universal workflow match [11-SECURITY-AND-GOVERNANCE.md](11-SECURITY-AND-GOVERNANCE.md).
- The validation report is stored.
- No source repository was modified.
- External source transmission is still false in `appsettings.json`.

That release generates a full application only for the EODB investor slice. Other domains get a reviewed blueprint and an honest gap list until a later slice exists.
