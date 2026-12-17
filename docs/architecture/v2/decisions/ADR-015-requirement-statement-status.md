# ADR-015 — Requirement statement status

Status: **accepted**.
Date: 16 December 2026.
Related: ADR-012, ADR-004, ADR-005.

## What the code did before this change

`RequirementRecord` stored one `Classification` string from `RequirementPipeline.Classify`, plus `Ambiguous`, `GapReason`, `Confidence`, `SourceDocument`, and `SourceLocator`. There was no statement status. The extractor kept numbered lines and lines containing shall, must, should, or will. The model narration did not create requirement rows. Requirements are EF columns on `Requirements`. `EnsureCreated` does not add columns to an existing database. `001_factory.sql` creates only `knowledge_chunks`.

ADR-012 also asked for `UniversalKind` and `DomainClassification`, said a null status should be read as `Explicit`, said the first change would add no inference rule, and said human acceptance would turn an inferred row into an explicit requirement. Those four points are not what this increment does.

## Decision

`StatementStatus` is `Explicit`, `Inferred`, `Suggested`, or `Unresolved`. It is nullable. A missing value stays null.

- `Explicit` requires a document name, a locator, and the sentence itself. The stored text is that sentence.
- `Inferred` is produced only by rule `actor-named-in-statement`. The source sentence must already be `Explicit` and must contain `the {word} shall` or `the {word} must`. The new row quotes that sentence, points at its requirement key, and records the actor word. It does not add a duty, charge, or approval step.
- `Suggested` is a recommendation sentence in the document, or a model claim that `FromModelClaim` accepts as a recommendation. Review starts empty.
- `Unresolved` is vague wording, should or will without shall or must, a missing document name or locator, or a model claim of `Explicit` or `Inferred` that lacks a quote in the document. No page or line number is invented.
- `Confidence` and `Classification` do not set the status. `Classify` is unchanged.

`StatementReview` is `Accepted` or `Rejected`, and only for `Suggested` or `Inferred`. The review route does not change id, text, classification, status, or source. A later save of the same sentence, document, and locator keeps a prior accept or reject. A rejected row is not stored as accepted by that save.

`solution-architect` approval is unchanged. It does not call the review route. Unaccepted suggestions and inferences are left out of the blueprint module list, the source search taken from requirements, and the workflow `reject` scan. `Explicit` and `Unresolved` rows stay in those sets, which is the previous set of extracted sentences plus their existing gaps.

## Deviations from ADR-012

1. **Null is not Explicit.** ADR-012 said readers treat a null status as `Explicit` for pilot rows. This increment does not. A null status does not claim that a document stated the sentence.
2. **Acceptance does not rewrite the status.** ADR-012 said an accepted inference becomes an explicit requirement. That would claim the document stated the derived sentence. The status stays `Inferred` or `Suggested`. `StatementReview = Accepted` is the human decision.
3. **No universal kind and no domain-classification column.** ADR-012 added both. This increment keeps the pilot `Classification` string and does not call `Classify` as a universal classifier.
4. **One inference rule shipped.** ADR-012 deferred inference rules. The actor rule is the smallest evidence-backed deduction that the tests require. It cites the source statement.
5. **The pilot gate does not stop for unresolved rows.** ADR-012 said suggested and inferred rows are not eligible for generation until a requirement gate. The pilot has one gate, and the sample SRS already contains an ambiguous sentence that the pilot generates after approval. Adding a block would change that gate. Unresolved rows remain visible. Suggestions are not treated as approved requirements. The separate review route is the human action.
6. **No requirement-set version.** Replacing requirements still deletes and inserts the project rows. Review state for the same sentence is copied. Later approvals are not invalidated.
7. **Schema patch, not a migration history.** New databases receive the columns from `EnsureCreated`. Existing databases receive nullable text columns from `RequirementStatementSchema` and `002_requirement_statement_status.sql`. Rows are not deleted. `data/factory.db` was not reset by the tests.

## Consequences

The investor pilot still classifies `state-specific`, ambiguous, and `integration`, waits for one named approver, and generates `PILOT-EODB`. A suggestion cannot become an accepted requirement through that approval. The next increment should add universal kind only when a person asks for it.
