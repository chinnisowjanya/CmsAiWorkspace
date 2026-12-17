# ADR-018 — Knowledge classes, retrieval, and context assembly

Status: **accepted**.
Date: 16 December 2026.
Related: ADR-010, ADR-002, ADR-004, ADR-008, ADR-017.

## What the code did before this change

`HybridKnowledgeSearch` scored every chunk for an optional source `projectKey`, then added EODB catalogue notes. `KnowledgeQuery` had text, project key, and limit. `KnowledgeChunk` had no class, factory project, domain, or technology fields. Context for an agent was the handler's own JSON. There was no per-task bundle.

## Decision

Retrieval and context assembly are universal core services. They do not add a domain pack, a technology-pack registry, a workflow, or an agent.

`KnowledgeClass` has four values: `Document`, `Domain`, `Implementation`, and `Technology`. A stored null class is implementation evidence. It is not rewritten in place.

`HybridKnowledgeSearch` keeps the score `0.6 * keyword + 0.4 * cosine`, the symbol bonus `0.35`, the drop below `0.15`, and the 64-dimension `DeterministicEmbedding`. Filters run before scoring when the query sets a class, factory project, domain, technology, source, document, requirement, repository list, or confirmed-domain flag. Catalogue notes stay origin `catalog`, class `Domain`, pack `eodb` `1.0.0`. They are not chunk rows. A query for another pack, or a domain query that requires confirmation and has no pack id, does not add those notes.

`ContextAssembler` builds one bundle for one agent and one project. It is not stored. The budget is `Context:MaxCharacters`, default 8000, and it is also capped by the agent's `maxInputCharacters`. Size is character length of each fact or hit, including its citation fields. Estimated tokens are `ceil(characters / 4)`. An item that does not fit is omitted whole. The score is recorded and is not treated as a verified fact. Conflicting snippets for the same symbol and path are both kept and reported.

The text register API accepts document, domain, and technology items. Implementation rows are written only by the source indexer. Domain text is accepted only for a pack `IDomainPackRegistry.Find` returns. Today that is `eodb` `1.0.0`. Secret markers match `SecretScan`: `AccountKey`, `JwtSecret`, `User ID=`, and `Password=`. Those items are not stored. Document rows use the upload file name and locator, not `StoredPath`.

## Agent knowledge classes

| Agent | Classes |
|---|---|
| `requirement-extraction`, `domain-discovery` | Document |
| `business-analyst` | Document, Domain |
| `domain-intelligence` | Domain |
| `source-discovery` | Implementation, Domain |
| `reusable-module` | Document, Domain |
| `solution-architect` | Document, Domain, Technology |
| `database-architect`, `workflow-developer`, `documentation`, `qa-testing` | Document, Technology |
| `backend-developer`, `frontend-developer`, `api-integration`, `security-review`, `devops` | Technology |
| `platform.project-generator` | Document, Technology |

No agent receives all four classes. The public assemble route does not use the pilot EODB scope. Domain evidence is included only when the current discovery row is `Confirmed` for pack `eodb`. A missing confirmation, and a confirmed pack that is not `eodb`, do not retrieve EODB knowledge. The pilot runtime sets that scope only because `requirement-to-project` already resolves `eodb` `1.0.0`. Its two existing search calls stay unfiltered.

## Deviations from ADR-010

1. **The unfiltered search stays the pilot path.** A query with no isolation field still returns implementation rows and EODB catalogue notes. Document, domain, and technology rows are not scored on that path, so ingested documents do not change the architect blueprint provenance.
2. **Null class means implementation.** Existing chunk rows are not updated. New index rows are stored as `Implementation`.
3. **Bundles are not persisted.** ADR-010 already said the bundle is not a second store. There is no GET-by-id. The assemble response is the inspection.
4. **There is no technology-pack registry and no repository-registration table.** Technology knowledge is text plus a technology id. The public assembler treats a missing repository list as no authorized repositories, so implementation hits are empty. The pilot agent path does not apply that empty list.
5. **FactoryProject still has no mode, domain, or technology columns.** Domain scope is the discovery row. That is ADR-008, which remains unimplemented.
6. **Catalogue notes stay synthesized.** They are not inserted as chunks. `pgvector` stays unused.
7. **The size estimate is `ceil(characters / 4)`.** It is not a provider tokenizer, and the core does not hardcode a model context window.
8. **The assembler asks each permitted class separately, with a limit of 12 hits, and then applies the character budget.**

## What this decision does not do

It does not register `universal-document-to-project`, a second domain pack, or a technology pack. It does not change `ProjectGenerator`, the investor admission gate, the workflow step list, or the `solution-architect` approval. Phase 6 is not started.
