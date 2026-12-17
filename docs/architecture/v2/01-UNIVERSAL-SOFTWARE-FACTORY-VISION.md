# 01 — Universal software factory vision

Status: proposed. Not implemented.
Date: 16 December 2026.
Baseline: [00-CURRENT-STATE-ASSESSMENT.md](00-CURRENT-STATE-ASSESSMENT.md).

## Product

The Universal AI Software Factory is the same local engineering platform as the EODB factory, extended so that business documents from more than one industry can produce an independent software project. The EODB factory remains the first domain pack and the working pilot. It is not retired by this vision.

A universal factory, in this specification, means:

- The orchestration host, document extraction, requirement statements, retrieval, approval, audit, and generation orchestration do not contain an industry's business rules.
- Industry rules, glossaries, module catalogues, and reference indexes live in a domain pack.
- Language, framework, templates, and build commands live in a technology pack.
- A project binds one domain (or a provisional domain model) and one technology pack.
- People approve domain confirmation when it is uncertain, the requirement set, the architecture, the file write, and the validation report.
- The factory reports what was generated and which checks passed. Generation is not acceptance, and acceptance is not a production release.

## Objective

Input documents and, when supplied, reference material. Output a new project that can be built and tested on the selected stack, containing the artifacts that the approved blueprint and the technology pack actually know how to emit:

- Business domain model
- Requirements and traceability
- Solution architecture
- Database schema
- Backend APIs
- Frontend application
- Business workflows
- Integrations
- Authentication and authorization
- Unit tests and, when the pack supports them, integration tests
- Technical documentation
- Build and run instructions

If the pack cannot emit one of those artifacts, the validation report says `Unimplemented` or `Skipped`. The README of the generated project states the implemented slice. The factory does not fill the gap by inventing fee schedules, clinical rules, ledger rules, or department lists.

## Scope of v2.0

In scope for the architecture, and in scope for later implementation only after human approval of the ADRs in [15-ARCHITECTURE-DECISIONS.md](15-ARCHITECTURE-DECISIONS.md):

- A domain-neutral core inside the current .NET 10 host.
- A domain pack contract, with EODB as the first pack, backed by the files that already exist.
- A technology pack contract, with `dotnet` as the only pack whose maturity is pilot.
- Operating modes for documents, optional reference source, and optional domain knowledge.
- Domain discovery with confidence, evidence, and confirmation.
- Statement status so that an inference cannot become an approved requirement by itself.
- Retrieval scoped by knowledge class, domain, and project.
- A second workflow, `universal-document-to-project`, with the gates below.
- Preservation of workflow `requirement-to-project` and test `Requirement_run_waits_for_approval_then_generates_a_project`.

Out of scope for the first universal release:

- Authoring complete expert packs for banking, healthcare, ERP, education, logistics, insurance, retail, or manufacturing. Those names are examples of domains the mechanism must accept. They are not packs in this repository.
- Implementing Java, Python, Angular, or React generators.
- Replacing SQLite, splitting the host into microservices, or requiring Kubernetes.
- Deploying to a government or any other production environment.
- A multi-tenant SaaS product. Isolation rules are specified so a later tenant key has a place to go. The first release stays a single local deployment.
- Semantic compilation of the existing .NET Framework websites.
- Inventing stored procedures, fee slabs, or regulatory obligations that are not in the supplied documents or in the verified EODB investigation.

## Operating modes

Mode is a property of the factory project. It is not inferred silently from whichever files happen to be on disk.

### Mode A — `DocumentsOnly`

Input is SRS, FRS, BRS, BRD, or other business documents. The factory extracts explicit statements, discovers a domain, builds a provisional model when no pack exists, flags gaps, plans an architecture, and generates only after the write is approved.

Reference repositories are not required. The EODB catalogue is not searched unless the confirmed domain is `eodb`. The current code does the opposite: `RequirementPipeline` always calls `IModuleCatalog`. That coupling is a migration defect recorded in [13-MIGRATION-PLAN-EODB-TO-UNIVERSAL.md](13-MIGRATION-PLAN-EODB-TO-UNIVERSAL.md).

### Mode B — `DocumentsAndSource`

Mode A plus reference repositories registered on this factory project. The indexer may read those roots. Hits keep project key, path, symbol, and line range when the parser produced them. The new project does not reference those repositories at build time or run time (ADR-003).

The six paths in `source-applications/manifest.json` are eligible references for an EODB project. They are not automatically attached to a healthcare or ERP project.

### Mode C — `DocumentsDomainAndSource`

Mode B plus domain knowledge documents (manuals, policies, architecture notes) uploaded or selected as domain knowledge, distinct from requirement documents. Their provenance and approval status stay separate from requirement statements and from indexed source.

For EODB, Mode C is how the existing investigation reports and module catalogue are used: they are domain knowledge with a recorded evidence base, not requirement text and not method bodies.

## Definitions used by later documents

| Term | Definition |
|---|---|
| Universal core | Services in the host that every domain uses. They do not contain EODB business rules. |
| Domain pack | Versioned data and classifiers for one industry. `eodb` is the only pack with source material in this repository. |
| Provisional domain model | Entities, terms, and processes extracted from the project's own documents when no established pack exists. It is labelled provisional. |
| Technology pack | Versioned templates and commands for one stack. `dotnet` is the only pack with an implementation, and that implementation is the investor slice. |
| Established pack | A pack whose manifest says `maturity: established` and whose content was reviewed. A provisional model is not an established pack. |
| Approved requirement | A statement a person accepted. On the pilot workflow, explicit extracted sentences follow today's pipeline. Suggested and inferred statements are not approved until a person accepts them. |
| Implemented slice | The behaviour the generator actually wrote. Today that string is `investor-application`. |
| Accepted run | A person accepted the validation report. This is not a production release. |

## Human decisions the product requires

On `universal-document-to-project`:

1. Domain confirmation when confidence is low, alternatives are close, or no established pack exists.
2. Review of requirements, business rules, and gaps as one requirement-set approval.
3. Architecture approval.
4. A named person's approval before files are written. On this new workflow that approval is separate from architecture approval.
5. Acceptance of the validation report after build and test results are recorded.

On `requirement-to-project`:

- The single named approval of `solution-architect` remains the gate that authorises the investor-application write (ADR-005). This vision does not change that test.

Agents do not approve their own output. A model narrative does not approve a gate.

## Success for a cross-domain run

A healthcare or ERP document set is successful in the first universal release when:

- The detected domain is not forced to `eodb`.
- No EODB module key is stored as a healthcare or ERP business rule.
- Explicit statements keep their document locators.
- Missing and ambiguous statements stay unresolved.
- The architecture blueprint lists assumptions as assumptions.
- Any file write is limited to what the approved technology pack can emit, and the validation report names every stage it did not run.
- The output directory does not reference the six EODB products.

A successful EODB run is the existing pilot plus, when the universal workflow is used, retrieval that still cites catalogue notes as `catalog` and indexed symbols as `index`.

## Non-goals carried forward

These remain non-goals because the evidence has not changed:

- Copying TG-iPASS `General.cs`, Nivesh Mitra PostgreSQL function bodies, or Meghalaya `DataSet` procedures into a new product.
- Generating a full state Single Window, a hospital information system, or an ERP suite from the investor template.
- Marking a module implemented because its name appears in a blueprint.
