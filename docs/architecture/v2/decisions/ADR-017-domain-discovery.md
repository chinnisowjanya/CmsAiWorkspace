# ADR-017 — Domain discovery

Status: **accepted**.
Date: 16 December 2026.
Related: ADR-007, ADR-004, ADR-005, ADR-008, ADR-016.

## What the code did before this change

`DomainDiscovery:ConfirmationThreshold` and `DomainDiscovery:AlternativeMargin` were configuration only. Nothing read them to score a domain. `agents.json` had 15 specialists. `requirement-to-project` requires pack `eodb` `1.0.0` inside the requirement pipeline. `Find` for any other id returns null. There was no discovery result and no confirmation record.

## Decision

Domain discovery is a core service, `DomainDetector` and `DomainDiscoveryService`. It is not a method on `EodbDomainPack`.

The result keeps separate fields:

| Field | Values |
|---|---|
| `DiscoveryStatus` | `HighConfidence`, `Ambiguous`, `LowConfidence`, `Inconclusive` |
| `PackAvailability` | `Available`, `Unavailable`, `NotApplicable` |
| `ConfirmationStatus` | `Pending`, `Confirmed`, `Rejected`, `ReassessmentRequested` |

A high-confidence result is still `Pending` until a person confirms it. Ambiguous and low-confidence results do not select a domain on their own. Ambiguous leaves `DetectedDomainId` empty. Low confidence names the leading identified domain and does not bind it.

A domain is identified only when at least one strong phrase matches. One weak word does not identify a domain. Overlapping phrases count once. The same phrase in several places does not raise the score. The score is `min(1, strong phrases × 0.40 + weak phrases × 0.12)`. High confidence also needs at least two distinct signals, a score at or above the configured threshold, and a gap to the next identified domain at or above the configured margin. Those two numbers are `DomainDiscoveryOptions`. They are not literals inside the comparison.

Pack id, version, maturity, and slices come from `IDomainPackRegistry.Find`. The only registered pack is `eodb` `1.0.0`, maturity `Established`, slice `investor-application` `Implemented`. Banking, healthcare, ERP, education, and logistics can be identified and stay `Unavailable`. They are not created as packs and they are not replaced with `eodb`.

The signal list lives in `DomainSignalCatalog`. It is not a domain pack, it is not loaded by `DomainPackLoader`, and it does not authorize generation.

Confirmation is `POST /api/projects/{projectId}/domain-discovery/{discoveryId}/confirm`. The selected id must be an identified candidate in that result, and `Find` must return a pack. The version is taken from the registry. The supplied actor name is stored. `IdentityVerified` is false. The audit actor is the constant `domain-discovery`. Confirming the same pack again does not change the timestamp. A later assessment does not replace a `Confirmed` or `Rejected` row. Reassessment clears the current flag and opens a new pending result. Confirming an older id returns HTTP 400.

`requirement-to-project` does not call discovery. Its step list, the 13-module catalogue, statement status, universal kind, domain labels, the review route, and the `solution-architect` approval are unchanged. Discovery does not call `IProjectGenerator`.

The catalog now has 16 specialists. Health checks that the file's ids are unique and match the configured handler set. `platform.project-generator` remains a system step, not one of the 16.

## Deviations from ADR-007 and document 07

1. **Confirmation is always required before a domain is bound.** Document 07 loads a pack without a person when confidence is high. That path belongs to `universal-document-to-project`, which is not registered. This phase never binds a domain automatically.
2. **Unsupported domains have a signal lexicon.** Document 07 scores established packs only. That cannot name banking when no banking pack exists. The lexicon is core data, not a second pack registry.
3. **The project row has no domain column.** ADR-008 was not implemented. The discovery row is the project's discovery decision. `FactoryProject` is unchanged.
4. **`ApproveAsync` does not confirm a domain.** The architect gate remains the generation approval. Domain confirmation is its own route so an architect approval cannot bind a domain.
5. **The stored decision is `Confirmed` or `Rejected`.** Document 07 also names `Corrected`. Selecting another identified candidate stores `ConfirmedDomainId` beside the original `DetectedDomainId`.
6. **No `detect_domain` MCP tool.** The agent has no tools. Its handler returns the discovery service result. It cannot call the generator through the tool list.
7. **The model does not score the domain.** The detector is deterministic. Agent narration does not receive document text and does not change the result. `AI:AllowExternalSourceTransmission` is unchanged.

## Consequences

A hospital description can be high confidence and still have no pack. Confirming it fails and does not generate. The investor pilot still generates `PILOT-EODB` only through `requirement-to-project` and the architect approval. The next roadmap phase is knowledge and context. It is not started here.
