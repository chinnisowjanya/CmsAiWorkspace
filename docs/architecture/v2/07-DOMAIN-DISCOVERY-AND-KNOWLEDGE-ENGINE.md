# 07 — Domain discovery and knowledge engine

Status: domain discovery, knowledge classes, filtered retrieval, and per-task context assembly are implemented. See [PHASE-5-VERIFICATION.md](PHASE-5-VERIFICATION.md) and [ADR-018](decisions/ADR-018-knowledge-and-context.md). The universal workflow is not.

The running detector names a domain from a fixed signal lexicon and resolves a pack only through `IDomainPackRegistry`. A high-confidence result stays unconfirmed until a person confirms it. The flow diagram below is the original proposal, including a path that loads a pack without confirmation. That path was not implemented.
Date: 16 December 2026.

## Phase 5 implementation

`KnowledgeClass` is `Document`, `Domain`, `Implementation`, or `Technology`. A chunk stored before the class existed has a null class. Search treats that null as `Implementation` and does not update the row. New source-index rows are stored as `Implementation`.

A search with no class, factory project, domain, technology, repository list, or confirmed-domain flag is the existing pilot search: implementation rows for the optional source project key, plus EODB catalogue notes with origin `catalog`. Document, domain, and technology rows are not scored on that path. The score formula and `DeterministicEmbedding` are unchanged. Catalogue notes are not indexed fragments. The hit says so, and the score is not a verified fact.

When a filter is set, it is applied before scoring:

| Filter | Rule |
|---|---|
| Document | Only chunks whose factory project id is the requested project. A document query without a project id returns no document rows |
| Domain | Only the requested pack id and version. The catalogue is added only for `eodb` `1.0.0`. `healthcare` does not receive it. A domain query that requires confirmation and has no pack id returns nothing |
| Implementation | When `repositoryKeys` is present, only those source project keys. An empty list returns no implementation rows |
| Technology | Only chunks with that technology id. They are not returned as domain rules |
| Superseded | `RecordState` `superseded` is omitted. Null and `active` remain |

`ContextAssembler` builds a bundle for one agent. The bundle is returned and is not written to the database. Its sections are requirement facts, evidence hits, exclusions, and conflicts. Suggested and inferred requirements are not approved facts. Unresolved requirements stay unresolved. Two snippets for the same symbol and path are both kept and listed as a conflict.

The character budget is `Context:MaxCharacters`, default 8000, also capped by the agent `maxInputCharacters`. Each fact or hit is measured with its citation fields. An item that does not fit is omitted whole. Estimated tokens are `ceil(characters / 4)`.

Agent classes are listed in [ADR-018](decisions/ADR-018-knowledge-and-context.md). `domain-discovery` receives documents only. `solution-architect` does not receive implementation rows. `platform.project-generator` does not either. The public assemble route uses the discovery row: only `Confirmed` plus pack `eodb` supplies domain knowledge. The pilot runtime may pass an explicit `eodb` scope because that workflow already resolves the pack. Its existing search calls are unchanged, and the model narrative still does not receive document or source text.

Document ingestion reads uploaded files for that project, skips secret markers, and stores the file name and locator. A later version of the same locator is marked `superseded` rather than deleted. A failed file is reported and does not remove rows that were already stored. `StoredPath` is not returned on a knowledge hit.

## Domain detection

`IDomainDetector.Detect` reads explicit statements and document names. It does not read reference source until a domain is confirmed, so an EODB index cannot pull a hospital document into `eodb`.

Inputs:

- Explicit statement texts and locators.
- Uploader-supplied domain id, if any. A supplied id is a preference, not a confirmation.
- The list of established pack ids. Today that list is empty in code. After the EODB manifest exists, the only established id is `eodb`.

Outputs (`DomainDetection`):

| Field | Meaning |
|---|---|
| `detectedDomainId` | Best id, or the user's id when they supplied one |
| `detectedSubdomain` | Short label taken from pack metadata or from a heading in the documents. Empty when unknown |
| `confidence` | 0 to 1, from the overlap rules below |
| `evidence` | Statement locators and the terms that matched |
| `alternatives` | Other ids with their scores |
| `packMatch` | `Established`, `Provisional`, or `None` |
| `confirmationRequired` | Whether the run must stop |

Scoring for `eodb`, once the pack is loadable:

- Overlap between statement tokens and the pack's module keywords, using the same keyword rules as `ModuleCatalog.Match` (phrase contains, single word on a boundary).
- Confidence is the best module score already computed by the catalogue (`hits / 2`, capped at 1). This reuses a known heuristic. It is not a trained classifier.
- If the user supplied a different domain id, that id is an alternative even when its pack is missing, and confirmation is required.

Proposed defaults, configuration keys, not measured accuracy:

- `DomainDiscovery:ConfirmationThreshold` default `0.75`.
- `DomainDiscovery:AlternativeMargin` default `0.10`.

Confirmation is required when any of these is true:

- Confidence is below the threshold.
- The next alternative is within the margin.
- `packMatch` is not `Established`.
- The user supplied an id that differs from the detected id.
- The user supplied no id and the detector's best id is null.

When confirmation is required, `domain-discovery` returns `RequiresApproval = true`. The task waits. `ApproveAsync` stores the approver on a domain-confirmation record and sets the project's confirmed domain. A comment may correct the domain id. An empty approver is rejected, as it is today.

When the user corrects the id to a value with no pack, `packMatch` becomes `Provisional`. The run continues with a provisional model. It does not load `eodb`.

### Discovery flow

```mermaid
flowchart TD
  start[Explicit statements]
  score[Score established packs]
  decision{"Confirmation required"}
  wait[Wait for a named person]
  pack[Load that pack only]
  provisional[Store a provisional model]
  start --> score --> decision
  decision -->|no| pack
  decision -->|yes| wait
  wait -->|established id| pack
  wait -->|unknown id| provisional
```

Ambiguous detection does not guess. The wait state is the clarification.

## Subdomain

For `eodb`, subdomain is optional and comes from matched module keys (for example several statements matching `cfe-cfo`). It is a label on the detection record, not a second pack. The investigation's state-specific variation stays in the EODB pack notes. The core does not create a Telangana pack or an Uttar Pradesh pack.

For a provisional domain, subdomain is empty unless the user types one at confirmation.

## Knowledge classes

Retrieval and storage distinguish four classes. A row belongs to one class.

| Class | Examples | Origin values |
|---|---|---|
| `Document` | Uploaded SRS text, kept with project id and locator | `document` |
| `Domain` | Pack glossary, module notes, investigation passages that the pack indexes | `catalog` for module notes |
| `Implementation` | Indexed source symbols | `index` |
| `Technology` | Pack coding constraints and the approved blueprint | `technology` |

`SearchHit.Origin` today is `index` or `catalog`. Those values remain. `KnowledgeClass` is an additional field. Catalogue hits stay notes. The existing test that expects `origin: catalog` for department approval continues to apply on the EODB pilot.

A catalogue note is not verified implementation evidence. An index hit is a stored fragment and must keep project key, path, symbol, and line range when the indexer stored them (`SearchHit` already has these properties). `GitCommit` is copied from the manifest entry, which is a recorded commit, not a live `git rev-parse` on each search.

## RAG

The running filters and the context bundle are described in the Phase 5 implementation section above. Deviations are in [ADR-018](decisions/ADR-018-knowledge-and-context.md). The design rules below remain the target.

Retrieval is `HybridKnowledgeSearch`, extended with filters that are applied before scoring:

| Filter | Rule |
|---|---|
| Factory project | `Document` chunks only for this project id |
| Confirmed domain | `Domain` chunks only for this pack id and version |
| Registered repositories | `Implementation` chunks only for source keys registered on this project |
| Technology pack | `Technology` chunks only for the selected pack |
| Limit | The caller's `KnowledgeQuery.Limit`, default 20 |

The score formula stays `0.6 * keyword + 0.4 * cosine`, plus `0.35` when the query contains the symbol, drop below `0.15`. Embeddings stay `DeterministicEmbedding` with 64 dimensions. An external embedding API is not introduced.

Document chunks are stored by `KnowledgeIngestionService` for the current factory project, using the upload file name and the extractor locator. `StoredPath` is not copied onto the chunk. Requirement rows remain a separate fact list in the context bundle. The public context route returns no implementation hits unless the caller supplies repository keys. The pilot search calls do not use that filter.

PostgreSQL `vector(64)` in `001_factory.sql` remains optional. The running search does not require it (ADR-002).

### Context preparation

Context preparation is `IContextAssembler`. This specification uses that name for the step sometimes called CAG. The acronym is not a second retrieval system and it is not a cache of model outputs.

What is assembled for one agent task:

| Piece | Included when | Bound |
|---|---|---|
| Explicit statements in scope | Always for that project | The task's `maxInputCharacters` from the agent definition, default 100000 or 200000 as in `agents.json` |
| Accepted inferences | Only after requirement review | Same bound |
| Suggested items | Only for the business-analyst and architect, labelled suggested | Excluded from generation |
| Pack slice | Modules that matched the statements, not every module in the pack | Matched modules only |
| Approved blueprint | Tasks that depend on `solution-architect` | The blueprint JSON |
| Technology constraints | Generation and architecture tasks | The pack's slice list and framework id |
| Retrieved hits | When the task's knowledge scope asks for them | `Limit` on the query, 20 hits in discovery today |
| Prior approvals | Gate tasks | Approver, time, artifact version |

What is cached or preloaded:

| Item | Lifetime |
|---|---|
| Pack manifest and module list | Process singleton, same as `ModuleCatalog` today, keyed by pack id and version |
| Chunk embeddings | Rows in `KnowledgeChunk.EmbeddingJson`, already stored |
| Context bundle | Not stored as a reusable cache in the first release. It is built per task. If a later release stores it, the row is keyed by project id, task id, requirement-set version, and pack version, and it is discarded when any of those change |

What is not cached:

- Model narratives.
- Another project's documents.
- Full source files. Chunks are already capped at 4000 characters in the indexer and in `FactoryDbContext`.
- Unconfirmed pack content.

Retrieved text is evidence inside the bundle. The system prompt for narration stays the rule that structured tool output is authoritative. Retrieved text cannot change `AllowExternalSourceTransmission`, cannot approve a task, and cannot add a tool.

```mermaid
flowchart LR
  subgraph sources [Knowledge sources]
    docs[Project documents]
    pack[Confirmed domain pack]
    src[Registered repositories]
    tech[Technology pack]
  end
  subgraph retrieve [Retrieval]
    filter[Filter by class project domain and repository]
    hybrid[Keyword plus local embedding]
  end
  subgraph assemble [Context assembly]
    bundle[Context bundle for one task]
  end
  docs --> filter
  pack --> filter
  src --> filter
  tech --> filter
  filter --> hybrid --> bundle
```

## Structured domain knowledge

Structured records are preferred over semantic search when the fact is a key, a path, or a rule the pack already stores.

| Fact | Structured source | Do not answer from similarity alone |
|---|---|---|
| Module key and commonality | Pack catalogue | Yes |
| Source path and symbol on a module | Catalogue `sources` | Yes, and mark origin `catalog` |
| Method body | Index chunk with line range | If no index hit, return the existing message that catalogue notes are not source code (`McpHost.Method`) |
| Requirement classification | Universal classifier and pack classifier | Yes |
| Fee formula, department list, clinical protocol | Only an explicit statement or a verified source body | If absent, record a gap. Do not retrieve a neighbouring chunk and treat it as the formula |
| Approved decision | Approval and blueprint rows | Yes |

Hybrid search is for finding candidate chunks. The agent output cites the hit fields. It does not paraphrase a hit into a new business rule.

## Provenance

Every hit exposed to an agent or written into `docs/provenance.json` includes the fields `SearchHit` already has: origin, project key, path, symbol, line range, git commit, snippet, score. Domain pack hits add pack id and pack version. Document hits add document version id and locator.

`source-discovery` on the universal workflow returns an empty hit list in Mode A. That is success, not a failure. The pilot workflow may still search the catalogue, because that is what `Catalogue_matches_department_approval_without_inventing_a_body` and the architect's catalogue-backed blueprint depend on.

## Isolation checklist

- Mode A and a non-EODB domain: no call to `ModuleCatalog.Match`.
- Mode B: implementation search limited to registered keys.
- EODB pilot workflow: unchanged catalogue behaviour.
- Knowledge class `Document` is never returned for a different factory project id.
