# ADR-016 — Universal kind and domain classification

Status: **accepted**.
Date: 16 December 2026.
Related: ADR-012, ADR-004, ADR-015.

## What the code did before this change

`RequirementRecord.Classification` was one string from `RequirementPipeline.Classify`. That string mixed domain-neutral labels (`non-functional`, `integration`) with EODB labels (`common-eodb`, `state-specific`, `department-specific`, `new-functionality`). `EodbDomainPack.Classify` returned that same string as its domain label. Statement status was already a separate nullable field. There was no universal kind.

ADR-012 names `UniversalKind` and `DomainClassification`. It does not list the kind values. Those eight names are in [06-DOCUMENT-AND-REQUIREMENT-INTELLIGENCE.md](../06-DOCUMENT-AND-REQUIREMENT-INTELLIGENCE.md). This increment uses that list and does not add kinds.

## Decision

A requirement keeps these dimensions separate:

| Dimension | Stored as | Meaning |
|---|---|---|
| Statement status | `StatementStatus` | How the sentence is supported. Unchanged from ADR-015 |
| Universal kind | `UniversalKind` | What kind of requirement it is, with no EODB module name |
| Domain classification | `DomainPackId`, `DomainPackVersion`, `DomainLabel` | Which loaded pack labelled it, and that pack's label |
| Module | `ModuleKey` | The catalogue module the pilot already stored |
| Pilot classification | `Classification` | The existing `Classify` string, unchanged |
| Confidence | `Confidence` | The extractor score. It does not set kind or status |
| Review | `StatementReview` | Human accept or reject of a suggestion or inference |

`UniversalKind` is `NonFunctional`, `Integration`, `Security`, `Data`, `Workflow`, `BusinessRule`, `Functional`, or `Unknown`. Names are exact Pascal case. A number, a lowercase name, or a name outside the list fails to read. A missing value stays null. Null is not `Functional` and not `Unknown`.

`UniversalKindAssessor` reads the sentence and, when present, the line marker `FR`, `BR`, `NFR`, or `REQ`. It does not read module identifiers, catalogue names, investor registration, department rules, NSWS, DigiLocker, payment gateway, or SMS. Check order is the order in document 06.

The pilot pipeline calls `IDomainPackRegistry.Require("eodb", "1.0.0")` and then `IDomainPack.Classify`. A missing pack throws. `Find` for another id returns null and does not call the EODB pack.

`EodbDomainPack.Classify` returns a label only when a catalogue module scores at least 0.2:

- `state-specific` when that module's commonality is `state-specific`
- `department-specific` only for keys `department-service-catalogue` or `scrutiny-query` when the text contains "department"
- otherwise `common-eodb`

When no module scores at least 0.2, the pack returns null. `DomainLabel` stays null. The requirement is kept. The pilot `Classification` string can still be `new-functionality`. That string is not copied into `DomainLabel` and is not a universal kind.

`ModuleKey` is still `best?.Module.Key` from the same catalogue match the pilot used. The investor generator still reads blueprint modules from that key for generation-input rows.

## Deviations from ADR-012 and document 06

1. **`BusinessRule` is narrow.** Document 06 says a shall or must line that constrains a decision. Applying that to every obligation would make `Functional` unreachable. `BusinessRule` is a `BR` line marker or the phrase "business rule". Other shall or must sentences are `Functional` after the earlier kinds.
2. **No match is unclassified, not `new-functionality`, on the domain fields.** Document 04 lists `new-functionality` as an EODB label when no module scores 0.2. The pilot `Classification` string still uses that word. `DomainLabel` is null. The pack does not invent a module name.
3. **`Classify` stays the pilot string.** It still treats payment gateway, NSWS, DigiLocker, and SMS as `integration`. Universal kind `Integration` does not. The pack no longer calls `Classify`, so a domain label is never `integration` or `non-functional`.
4. **Priority and implementation state are not fields.** The current record has neither. This increment does not add them.
5. **No `IUniversalRequirementClassifier` type.** The assessor is a static method used by the pipeline and by `classify_requirements`. A new interface would not change the pilot.
6. **The universal workflow is not registered.** Kinds are written on `requirement-to-project`. Domain discovery is not called. The pipeline still requires the EODB pack by id.
7. **Inferred actor rows are not submitted to the pack.** They keep `UniversalKind` `Unknown` and null domain fields. Their evidence key still points at the explicit sentence.
8. **Null statement status is still not `Explicit`.** ADR-015 stands. Acceptance still does not rewrite status.
9. **Schema patch `003`, not a migration history.** Nullable text columns `UniversalKind`, `DomainPackId`, `DomainPackVersion`, and `DomainLabel`. Existing rows stay null. Rows are not updated and are not deleted.

## Consequences

The investor pilot still classifies `state-specific`, ambiguous, and `integration`, waits for one `solution-architect` approval, and generates `PILOT-EODB`. A DigiLocker sentence can be pilot classification `integration` and universal kind `Functional`. A payment-gateway sentence can be pilot classification `integration`, domain label `common-eodb`, module `payments`, and universal kind `Functional`. The next increment is domain discovery, and it is not started here.
