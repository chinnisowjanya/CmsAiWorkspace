# ADR-012 — Requirement statement status

Status: **implemented** for statement status, universal kind, and domain classification. Legacy null status is not `Explicit`. The pilot `Classification` string remains. Deviations are [ADR-015](ADR-015-requirement-statement-status.md) and [ADR-016](ADR-016-universal-kind-and-domain-classification.md).
Date: 16 December 2026.
Related: ADR-004 stays accepted.

## Current decision

`RequirementTextExtractor` stores numbered and normative lines. `RequirementRecord.Classification` is one string from `RequirementPipeline.Classify`: `non-functional`, `integration`, `new-functionality`, `state-specific`, `department-specific`, or `common-eodb`. `Ambiguous` and `GapReason` mark weak text. The pipeline throws if nothing was extracted. The model does not create requirement rows. There is no explicit, inferred, suggested, or unresolved status.

`department-specific` does not fire because module keys `department-service-catalogue` and `scrutiny-query` are not in the catalogue.

## New requirement or limitation

An inference or a model suggestion must not become an approved business requirement. Universal kinds must not include EODB product names such as NSWS and DigiLocker. The pilot test still expects classifications `state-specific`, ambiguous, and `integration` on the sample SRS.

## Proposed alternative

Add `StatementStatus`: `Explicit`, `Inferred`, `Suggested`, `Unresolved`. Add `UniversalKind` for the domain-neutral label and `DomainClassification` for the pack label. Keep `Classification` populated by the current `Classify` method on the pilot path so the existing assertions hold.

Suggested and inferred rows are not eligible for generation until a person accepts them at the requirement gate. The extractor's empty result still fails the run. No new inference rules are added in the first change. The status field is ready so a later rule must set `Inferred` and cite source statement ids.

EODB labels and the `nsws` / `digilocker` integration branch stay in the EODB pack. The universal integration kind uses domain-neutral wording.

## Technical justification

One classification string cannot represent both "this sentence is a non-functional requirement" and "this sentence matched an EODB module" without forcing every domain through the EODB list. A second field is smaller than a new requirements product.

## Cost and complexity

Medium. Two writers of classification must be tested so the pilot string does not change. UI is only the JSON API today, so the extra fields are visible on GET.

## Migration impact

Old rows have null status. Readers treat null as `Explicit` for pilot rows that already passed extraction. Universal workflow writes the new fields from the start.

## Timing

Required before Phase 3. The EODB keyword move can ship in the same phase as the pack adapter.
