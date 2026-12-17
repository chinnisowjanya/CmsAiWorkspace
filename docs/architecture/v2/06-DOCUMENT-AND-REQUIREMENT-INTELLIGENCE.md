# 06 — Document and requirement intelligence

Status: statement status, universal kind, and the EODB domain label are implemented on the pilot extraction path. Document classes, heading trees, and the universal review gate are not. See [PHASE-3-VERIFICATION.md](PHASE-3-VERIFICATION.md).
Date: 16 December 2026.

Document intelligence stays domain-neutral. Requirement intelligence stores what the document said, what the factory inferred, and what a person has accepted. Those are different records.

## Ingestion

`DocumentExtractor` remains the implementation for:

| Extension | Locator today |
|---|---|
| `.txt`, `.md` | `line {n}` |
| `.csv` | `row {n}` |
| `.docx` | `paragraph {n}` |
| `.xlsx` | `{sheet}!row {n}` |
| `.pdf` | `page {n}` |

The API allow-list matches those extensions (`DocumentsController`). Files are stored under `data/uploads/{projectIdN}/`. The maximum size is 20 MB.

Proposed additions, not implemented:

| Capability | Behaviour |
|---|---|
| Format check | Trust the extension, then reject a file whose content does not match that format. Today a mislabelled file fails inside the parser |
| Document class | `Requirement`, `DomainKnowledge`, `Reference`, or `Other`, chosen by the uploader and stored on the document. The extractor does not guess the industry |
| Version | Each upload is a `DocumentVersion` with SHA-256, file name, and locator basis. Replacing a file increments the version. `RequirementDocument` today is one row per upload with no hash and no version chain |
| Headings | When the format exposes headings (DOCX styles, Markdown ATX headings), store them as segment locators such as `heading "Scope" / paragraph 4`. PDF and plain text keep page or line locators. Do not invent headings |
| Provenance | Every statement keeps `SourceDocument` and `SourceLocator`, which `DraftRequirement` and `RequirementRecord` already have |

Domain knowledge uploads are not passed through the requirement extractor as if they were requirements. They are indexed as knowledge class `Domain` when Mode C is selected. Mixing them into `RequirementPipeline` would turn a policy manual into false requirements.

## Explicit extraction

`RequirementTextExtractor` keeps numbered `FR`, `BR`, `NFR`, and `REQ` lines, lines that contain shall, must, should, or will, and recommendation lines, with a minimum length of 20 characters. It drops duplicate text. It marks vague wording, and should or will without shall or must, as ambiguous.

On the pilot path, `StatementAssessor` then sets one status:

- A shall or must sentence, or another stated sentence, with a document name and a locator, is `Explicit`. The evidence quote is the sentence. The text is not rewritten.
- A sentence that names `the {actor} shall` or `the {actor} must` also produces an `Inferred` row. The row cites that sentence and records the actor word. It adds no duty, charge, or approval step.
- A recommendation sentence without shall or must is `Suggested`. It stays a proposal until `POST /api/projects/{projectId}/requirements/{requirementKey}/review` records `Accepted` or `Rejected`.
- Vague wording, should or will without shall or must, or a missing document name or locator, is `Unresolved`. The missing location is not replaced with an invented page or line.
- Catalogue classification is still `RequirementPipeline.Classify`. A module match can sit on an `Unresolved` row. Confidence is not a status. Universal kind is a separate field.

The solution-architect approval does not accept suggestions or clear unresolved rows. The pilot still generates after that single approval, including when an unresolved row is present. That limitation is recorded in [ADR-015](decisions/ADR-015-requirement-statement-status.md). If a document yields no extracted lines, the run still fails with the existing message that the factory will not invent requirements.

Confidence numbers from the extractor (0.86, 0.78, 0.7, 0.42, capped at 0.5 when ambiguous) stay heuristic scores. They are not probabilities and they are not approval.

## Statement status

| Status | Who may create it | Can it authorise generation? |
|---|---|---|
| `Explicit` | Extractor, from the document, when the sentence and its location are recorded | On the pilot workflow, yes, as the input the architect already uses. The universal workflow is not registered |
| `Inferred` | Rule `actor-named-in-statement`, which cites the explicit sentence | Only after `StatementReview` is `Accepted`. The status stays `Inferred` |
| `Suggested` | A recommendation sentence, or a model claim kept as a recommendation | Only after `StatementReview` is `Accepted`. The status stays `Suggested` |
| `Unresolved` | Extractor, when the sentence is ambiguous or has no location | It stays visible. The pilot approval does not delete it and does not treat it as accepted |

The model provider does not write requirement rows. ADR-004 stays. `StatementAssessor.FromModelClaim` refuses `Explicit` or `Inferred` when the quote is not in the supplied document text or the location is missing. A suggested model claim stays `Suggested` and unreviewed. The pilot pipeline does not call a model to assign status.

## Universal kinds

`IUniversalRequirementClassifier` assigns one kind from the sentence alone:

| Kind | Deterministic signals already close to the code |
|---|---|
| `NonFunctional` | The current non-functional branch: non-functional, response time, availability, `nfr` prefix, or both "respond" and "second" |
| `Integration` | The stem `integrat`, or the phrase "external system". The words `nsws` and `digilocker` are not universal signals |
| `Security` | Authentication, authorization, audit, encryption, or personally identifiable data, when those words are in the sentence |
| `Data` | The sentence names a field, record, or report the system must store |
| `Workflow` | The sentence names a status change, approval, or routing step |
| `BusinessRule` | A numbered `BR` line, or a shall/must line that constrains a decision |
| `Functional` | Other explicit shall/must behaviour |
| `Unknown` | Should/will lines and anything the rules do not recognise |

A sentence can have one universal kind and one domain classification. The running assessor is `UniversalKindAssessor`. `BusinessRule` is a `BR` marker or the phrase "business rule". Other shall or must sentences that miss the earlier rows are `Functional`. The EODB domain labels written by the pack are `common-eodb`, `state-specific`, and `department-specific`. When no module scores at least 0.2, `DomainLabel` is null. The pilot string can still be `new-functionality`. The pilot path requires pack `eodb` `1.0.0` and does not discover a domain.

Order of work on the universal workflow, which is not registered:

1. Extract explicit statements and assign universal kind. Do not call `IModuleCatalog`.
2. Discover and confirm the domain.
3. If a pack exists, the pack classifier sets the domain classification and module key.
4. If no pack exists, module key stays empty and domain classification stays empty. Gaps say that no established pack matched.

## Actors, use cases, workflows, data, integrations

The current pipeline does not extract actors or use cases as columns. The universal path adds them only as structured annotations when a deterministic pattern matches, each annotation pointing at a statement id:

| Annotation | Pattern | Status |
|---|---|---|
| Actor | "As a {role}" or "the {role} shall" when role is a short noun phrase in the sentence | `Inferred`, pending review |
| Workflow status | A quoted status or the pilot's existing `reject` scan | The `reject` scan in `AgentRuntime.Workflow` is a pilot heuristic. Universal workflow stores it as `Suggested` until review |
| Integration | Universal kind `Integration` | Explicit if the sentence is explicit |
| Data field | A shall/must sentence that lists field names | `Inferred` list attached to that statement, not a new requirement per field |

If the pattern does not match, the annotation is absent. The factory does not fill actors from a domain pack's glossary unless the glossary term appears in the statement. Pack entities are candidates for the architect, labelled with the pack version, and they are not extra requirements.

## Duplicates, conflicts, and gaps

| Check | Rule |
|---|---|
| Duplicate | Exact text dedupe already exists. A second check flags two explicit statements whose normalised text is equal after removing the requirement number. Near-duplicates are `Unresolved` pairs, not automatic merges |
| Conflict | Two explicit statements that assign different obligatory values to the same named field or status. The pair is `Unresolved`. The factory does not pick a winner |
| Gap | Existing `GapReason` for ambiguity, no module match, and state-specific cite-only. Universal path adds: no established pack, missing actor when a workflow has none, missing data fields when a statement says "capture the details" without listing them |
| Missing information | Stored as gap text on the statement. Generation may proceed only for slices whose inputs are present. The investor slice does not become the fallback |

`Ambiguous` remains a boolean for the vague-wording regex. Universal status `Unresolved` includes that case.

## Traceability

`TraceLink` already has requirement key, business rule key, module key, source project, source path, symbol, generated component, and test case key.

Rules that stay:

- A shall or must statement may have `BR-{requirementKey}` and `TC-{requirementKey}`, as the pipeline does now.
- Catalogue sources are trace links with path and symbol and no line range. They are notes.
- Index hits used in a blueprint are copied onto the blueprint provenance list with origin `index` or `catalog`, as `SolutionBlueprint.Provenance` does today.
- Generated component names are written only for artifacts the generator actually created. The pilot test component is the investor API. Linking every catalogue module to a generated component is forbidden.

Proposed link fields, not in the entity yet: `statementStatus`, `documentVersionId`, and `packVersion`.

## Requirement review gate

On `universal-document-to-project`, the business-analyst task ends in `WaitingForApproval` after it writes the requirement set, the gap list, and any unresolved conflicts. Approval records the approver, the time, and the requirement-set version. Until that approval, the architect may draft and may not be approved for generation.

The pilot workflow does not add this gate.

Replacing requirements through `SaveRequirementsAsync` (delete and insert) bumps the requirement-set version and invalidates later approvals whose version does not match. That invalidation is not implemented. It is specified in [11-SECURITY-AND-GOVERNANCE.md](11-SECURITY-AND-GOVERNANCE.md).

## What remains intentionally unimplemented

- A model that "reads" a PDF and emits requirements the extractor did not find.
- Clinical, banking, or ERP taxonomies inside the extractor.
- Heading extraction from scanned PDFs. PdfPig page text is the current PDF behaviour. Scanned pages without text yield no statements, and the run fails closed.
