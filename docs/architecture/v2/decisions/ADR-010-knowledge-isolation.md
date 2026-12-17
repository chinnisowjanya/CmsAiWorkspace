# ADR-010 — Knowledge classes and retrieval isolation

Status: **implemented**. Deviations and the running rules are in [ADR-018](ADR-018-knowledge-and-context.md). The text below is the original proposal.
Date: 16 December 2026.
Related: ADR-002 and ADR-004 stay accepted.

## Current decision

`HybridKnowledgeSearch` scores every chunk for the optional source `projectKey`, then adds EODB catalogue notes. Origin is `index` or `catalog`. Embeddings are a 64-dimension local hash. Document text is not chunked. A search without `projectKey` scans all indexed source projects. Catalogue match always uses the EODB module list.

## New requirement or limitation

Document knowledge, domain knowledge, implementation knowledge, and technology knowledge must not be mixed across factory projects or domains. A healthcare run must not retrieve EODB catalogue notes. An index hit must keep path, symbol, and line range. Catalogue notes stay notes.

## Proposed alternative

Add `KnowledgeClass` with values `Document`, `Domain`, `Implementation`, and `Technology`. Filter before scoring. Implementation search on the universal path is limited to repository keys registered on that factory project. Domain search uses the confirmed pack only. Mode A returns no implementation hits. The score formula and `DeterministicEmbedding` stay. pgvector stays optional and off.

Context assembly builds a per-task bundle from those filtered hits plus approved requirements. The bundle is not a second store and is not a cache of model answers. Pack manifests may be cached in memory like `ModuleCatalog`.

## Technical justification

The current index is safe enough for one EODB corpus and unsafe as a global memory for every future project. Filters use columns the store can already query. A new database would violate the brief's constraint against new infrastructure.

## Cost and complexity

Medium. Query changes are easy to get wrong and hide pilot hits. The pilot path keeps the current search call so `Catalogue_matches_department_approval_without_inventing_a_body` still sees origin `catalog`.

## Migration impact

Existing chunks are class `Implementation` with a null factory project id. Catalogue hits are not rows. No reindex is required for the pilot. Document chunks appear only when Mode C or document indexing is implemented.

## Timing

Required before Phase 5. Detection can ship before filters if the universal requirement path already avoids `ModuleCatalog`. Filters are still required before a cross-domain pilot is called done.
