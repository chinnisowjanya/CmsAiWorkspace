# ADR-006 — Universal core, domain packs, and technology packs

Status: **accepted** for the domain-pack split. The technology-pack registry from this ADR is not implemented. See [ADR-014](ADR-014-phase-1-domain-pack-foundation.md).
Date: 16 December 2026. Accepted for Phase 1 on 16 December 2026.
Supersedes: none. ADR-001 through ADR-005 stay accepted.

## Current decision

The host is one .NET 10 process. Business behaviour is EODB: `ModuleCatalog` loads `knowledge-base/eodb-module-catalog.json`, `RequirementPipeline.Classify` emits labels such as `common-eodb`, and `ProjectGenerator` writes an investor-application solution. There is no pack type.

## New requirement or limitation

The same host must accept documents from other industries without loading EODB rules, and must allow more than one output stack later without a second orchestrator. The investor slice must keep working.

## Proposed alternative

Keep the host. Add `IDomainPack` and `ITechnologyPack` as in-process data. `eodb` is the first domain pack and references the existing catalogue and domain notes. `dotnet` is the first technology pack and wraps the existing generator as slice `investor-application`. Other industries and stacks are not packs until they are authored.

## Technical justification

The orchestration, extraction, indexing, and provider code is already domain-neutral or close to it. The coupling is the single catalogue and the investor handlers. A pack boundary removes that coupling without a new service, which would contradict ADR-001.

## Cost and complexity

Medium. New interfaces and one manifest per existing body of knowledge. No new infrastructure. Risk of a second copy of the catalogue if the manifest embeds JSON instead of a path. The manifest stores a path.

## Migration impact

Pilot workflow calls the EODB adapter and the current generator. Universal workflow calls the registry and gets null for unknown domains. No source repository changes. No move of `control-plane/domain` in the first step.

## Timing

Required before Phase 1. The domain-pack registry and the `eodb` manifest were implemented on 16 December 2026. `ITechnologyPack` was not.
