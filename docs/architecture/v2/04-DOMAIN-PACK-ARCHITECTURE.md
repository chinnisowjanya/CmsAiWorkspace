# 04 — Domain pack architecture

Status: the `eodb` pack and loader are implemented. Domain labels are separate from universal kind. Other domain packs are not. See [ADR-014](decisions/ADR-014-phase-1-domain-pack-foundation.md) and [ADR-016](decisions/ADR-016-universal-kind-and-domain-classification.md).
Date: 16 December 2026.

A domain pack is versioned data plus a small classifier the host can call. It is not a service and not a generated application. Packs do not reference each other. A run loads one confirmed pack, or a provisional model, and does not load the others.

## Pack identity

```text
domainId:    eodb
version:     1.0.0
maturity:    established
displayName: Ease of Doing Business / Single Window
```

`established` for `eodb` means the investigation and the catalogue are already in the repository and were the evidence base for the pilot. It does not mean every EODB module is implemented by the generator. The generator slice remains `investor-application`.

No other `domainId` is established. The names banking, healthcare, erp, education, logistics, insurance, retail, and manufacturing are reserved as ids a detector may **propose**. Until a person authors a pack and sets `maturity` to `established`, a proposal creates a provisional model with `PackMatch.Provisional` or `PackMatch.None`. The system must not present a provisional model as an expert pack.

`custom` is not a prebuilt pack. It is the provisional model for a project whose user-supplied domain id has no manifest.

## Manifest contract

The manifest is `domains/eodb/pack.json`. It stores paths. It does not copy the catalogue. `Program.cs` still loads the catalogue by `Factory:ModuleCatalogPath` and checks that the pack path is that same file.

`IDomainPackRegistry.Find(domainId, version)`:

1. If `version` is null, return the highest loaded version for that id.
2. If no manifest was loaded for that id, return null. The loader does not fall back to the catalogue file, and it does not return `eodb` for another id.
3. A manifest whose id is not `eodb` fails at load time. Phase 1 does not keep a silent EODB fallback when `pack.json` is missing. That fallback was described in an earlier draft of this section and was rejected in ADR-014.

| Field | Required | EODB value |
|---|---|---|
| `domainId` | yes | `eodb` |
| `version` | yes | `1.0.0` |
| `maturity` | yes | `established` |
| `glossaryPaths` | no | `control-plane/domain/sws-domain-glossary.md` |
| `moduleCatalogPath` | yes for EODB | `knowledge-base/eodb-module-catalog.json` |
| `domainNotes` | no | `control-plane/domain/*.md` and the two investigation reports |
| `referenceManifestPath` | no | `source-applications/manifest.json` |
| `classifications` | yes | The labels `Classify` can return that are domain labels |
| `slices` | yes | `investor-application` implemented; other catalogue keys listed and not generated |
| `forbiddenGeneratedNames` | yes | TG-iPASS, Nivesh Mitra, Meghalaya, TTAP, TG Industries |

The manifest stores paths. It does not copy the catalogue. `Factory:ModuleCatalogPath` and `Factory:SourceManifestPath` still load the same files for the pilot.

## What a pack may contain

| Content | EODB today | Rule |
|---|---|---|
| Metadata | `domains/eodb/pack.json` | Paths only. The catalogue file stays in `knowledge-base/` |
| Glossary | `sws-domain-glossary.md` | Preserve text |
| Terminology and entities | `eodb-domain-model.md` | The pilot entity is investor application |
| Module catalogue | 13 modules in `eodb-module-catalog.json` | Keyword match stays pack-local |
| Sources on each module | `projectKey`, `path`, `symbol`, `note` | Notes are `catalog` hits |
| Commonality | `common`, `partial`, `state-specific` | Used by the EODB classifier |
| Business processes | `common-business-processes.md` | Domain knowledge, not requirements |
| State variation | `state-specific-variation.md` | Belongs in the new project's configuration |
| Validation hints | Gap text in `RequirementPipeline.GapReason` | State-specific matches stay cite-only |
| Prompts | `control-plane/prompts/*` | Not loaded by the runtime today |
| Reference index policy | Indexer skip list and read-only manifest | Pack does not widen the skip list |

Regulatory text is included only when it is already in the investigation or in a document the user supplied. This specification adds none.

## Domain classification contract

Universal kind and domain classification are different fields. See [06-DOCUMENT-AND-REQUIREMENT-INTELLIGENCE.md](06-DOCUMENT-AND-REQUIREMENT-INTELLIGENCE.md).

The EODB pack owns these domain labels, matching `RequirementPipeline.Classify` and `control-plane/requirements/requirement-classification.md`:

| Label | When |
|---|---|
| `new-functionality` | No module scores at least 0.2 |
| `state-specific` | Best module commonality is `state-specific` (`road-cutting` is the module with that commonality) |
| `department-specific` | Text contains "department" and the key is `department-service-catalogue` or `scrutiny-query`. Those keys are absent, so the branch does not fire. The pack keeps the rule and does not invent the missing modules |
| `common-eodb` | A module matched and no earlier domain rule applied |

`non-functional` and `integration` are not domain labels in the running pack. `EodbDomainPack.Classify` returns `common-eodb`, `state-specific`, or `department-specific`, or null when no module scores at least 0.2. It does not return `new-functionality`. The pilot `Classification` string still uses `new-functionality`, `non-functional`, and `integration`, including payment gateway, NSWS, DigiLocker, and SMS. Universal kind `Integration` uses the domain-neutral stem `integrat` and the phrase "external system". A payment-gateway sentence can keep pilot classification `integration`, domain label `common-eodb`, and module `payments`. See [ADR-016](decisions/ADR-016-universal-kind-and-domain-classification.md).

## Loading and versioning

`IDomainPackRegistry.Find(domainId, version)` as implemented:

1. If `version` is null or empty, return the highest loaded `major.minor.patch` for that id.
2. If that id was not loaded, return null. `Require` throws and, for any id other than `eodb`, says the EODB pack is not a substitute.
3. There is no fallback that reads `knowledge-base/eodb-module-catalog.json` when `pack.json` is missing. A missing manifest fails startup because `Program.cs` calls `Require("eodb", "1.0.0")`.
4. A file whose `domainId` is not `eodb` fails the load. It is not stored as an empty pack.

Pack version is a three-part numeric version. The same id and version twice fails the load. Two different versions of `eodb` can load together; production ships `1.0.0` only. A later pack version does not silently reclassify an approved project. `FactoryProject` does not yet store a confirmed pack version. Each requirement row stores `DomainPackId` and `DomainPackVersion` for the pack that labelled that row.

Module types in the core are `DomainModule`, with the same fields as `EodbModule` (`Key`, `Name`, `Commonality`, `Keywords`, `Sources`). `EodbModule` can remain as a deserializer for the current JSON. The registry adapts it.

## Isolation

- `IModuleCatalog` is not injected into the universal requirement path.
- Search origin `catalog` is produced only from the confirmed pack's modules.
- Reference repository keys on a module are searchable only when that repository is registered on the factory project (Mode B or C) or when the workflow is the EODB pilot, which keeps today's global catalogue search so `Catalogue_matches_department_approval_without_inventing_a_body` still passes.
- Two packs are never merged to raise a keyword score.

## Provisional model

When `Find` returns null, `IDomainDetector` still returns a proposed `detectedDomainId`, confidence, evidence quotes, and alternatives. The host stores:

| Field | Meaning |
|---|---|
| `packMatch` | `None` or `Provisional` |
| `confirmedBy` | Empty until a person confirms or corrects the id |
| `terms` | Words taken from explicit statements, marked `Suggested` |
| `entities` | Nouns the extractor can point at in a sentence, marked `Suggested` |
| `processes` | Workflow statements, marked `Suggested` |
| `missing` | A fixed statement: no established pack is loaded |

Suggested terms are not business rules. They do not enter the approved requirement set until the requirement-review gate accepts them. The model must not grow entities that have no locator in the uploaded documents.

## EODB migration without rewriting knowledge

Preserve, by reference:

- Catalogue JSON, including notes that say a PostgreSQL function body is not in Git.
- Investigation reports and their dates.
- Commonality and reusability judgements in `EODB_COMMON_DOMAIN_ANALYSIS.md`.
- The pilot domain model: investor name, email, mobile, unit name, status, state code.
- The rule that fee schedules and department lists are not generated from catalogue names.

Do not delete `control-plane/domain` or `knowledge-base`. Do not rewrite notes to sound like a generic government framework. State-specific behaviour stays in the generated project's configuration, which is the rule already stated in `AGENTS.md` and `eodb-domain-model.md`.

## How a future pack would be added

This is the procedure, not an authorisation to add one now.

1. Add `domains/{id}/pack.json` with `maturity: draft` until a person reviews it.
2. Put glossary and modules in that folder. Do not import the EODB catalogue.
3. Register reference repositories only if that industry's source is available and read-only.
4. Set `maturity: established` only after review.
5. Add a detector fixture test that a sample from that industry does not receive `common-eodb`.

Until step 4, discovery may propose the id and must set `PackMatch` to `Provisional`.
