# Phase 5 verification — knowledge, retrieval, and context

Date: 16 December 2026.
Command: `.\scripts\build.ps1` from the factory root.
Decision: [ADR-018](decisions/ADR-018-knowledge-and-context.md).
This file does not replace the Phase 1 baseline or [PHASE-2](PHASE-2-VERIFICATION.md) through [PHASE-4](PHASE-4-VERIFICATION.md).

## Baseline

Recorded before the code change. Restore was up to date. Build succeeded with 0 warnings and 0 errors in about 7.0 seconds. Tests: 44 passed, 0 failed, 0 skipped, about 37 seconds.

## Final result

| Step | Result |
|---|---|
| Restore | Succeeded. Projects were up to date |
| Build | Succeeded. 0 warnings, 0 errors. About 8.5 seconds |
| Test | 51 passed, 0 failed, 0 skipped. About 45 seconds |

The 51 tests include the previous 44 and 7 new knowledge tests. `Requirement_run_waits_for_approval_then_generates_a_project` passed, including `dotnet test` on the generated `PILOT-EODB` solution in the test output directory.

## Files created

- `execution-plane/shared/EodbFactory.Domain/KnowledgeClass.cs`
- `execution-plane/shared/EodbFactory.Domain/KnowledgeText.cs`
- `execution-plane/shared/EodbFactory.Domain/KnowledgeContext.cs`
- `execution-plane/knowledge-engine/KnowledgeScope.cs`
- `execution-plane/context-assembly/ContextAssembler.cs`
- `execution-plane/context-assembly/KnowledgeIngestionService.cs`
- `execution-plane/infrastructure/KnowledgeChunkSchema.cs`
- `infrastructure/database/005_knowledge_classes.sql`
- `execution-plane/platform-api/Controllers/KnowledgeContextController.cs`
- `execution-plane/tests/KnowledgeArchitectureTests.cs`
- `docs/architecture/v2/decisions/ADR-018-knowledge-and-context.md`

## Files modified

- `KnowledgeChunk`, `KnowledgeQuery`, and `SearchHit` in the domain assembly
- `HybridKnowledgeSearch`, `SourceCorpusIndexer`, `FactoryStore`, `FactoryDbContext`
- `AgentRuntime`, `McpHost`, the knowledge search action, `Program.cs`, `appsettings.json`
- `EodbFactory.Application.csproj` compiles `context-assembly`
- The pilot test now checks the architect and generator context sections
- Architecture documents listed in the status file. Phase 1–4 verification files were not overwritten

## Four knowledge classes

| Class | What it holds | How it is stored |
|---|---|---|
| Document | Uploaded project text | Factory project id, file name, locator, content hash. Not `StoredPath` |
| Domain | Pack text, plus catalogue notes at query time | Pack id and version. Only `eodb` `1.0.0` can be registered. Catalogue notes are not rows |
| Implementation | Source symbols | Source project key, relative path, symbol, line range, commit when the indexer has one. A null class on an old row means this class |
| Technology | Framework guidance | Technology id and optional version. No pack file is required or registered |

Optional provenance stays null when the source does not have it. The register response and search hit do not invent a commit, page, or line. A physical path on a chunk is reduced to the file name before it is returned.

## Retrieval

`KnowledgeScope` filters before scoring. The score remains `0.6 * keyword + 0.4 * cosine`, plus `0.35` when the query contains the symbol, and hits below `0.15` are dropped. Embeddings remain the local 64-dimension hash. Each hit carries class, origin, retrieval method (`keyword`, `embedding`, `hybrid`, or `catalog`), score, and a reason that says the score is not a verified fact.

A query with no scope fields still returns implementation rows and EODB catalogue notes. That is the pilot path. Document, domain, and technology rows are not scored on it.

| Requested scope | Result |
|---|---|
| Document plus factory project | That project's document rows only |
| Domain `eodb` `1.0.0` | EODB catalogue notes and matching domain rows |
| Domain `healthcare` | No EODB catalogue and no EODB domain rows |
| Domain with confirmation required and no pack id | No domain rows and no catalogue |
| Technology id | Only that technology. Not labeled as a domain rule |
| Repository keys | Implementation rows for those keys. An empty list returns none |
| `RecordState` `superseded` | Omitted when an active row exists |

Origin `catalog` is still a catalogue note. Origin `index` is still a stored fragment.

## RAG

The search returns structured hits. It does not summarize them into a narrative. Empty text returns no hits. A query that matches nothing returns an empty list rather than a made-up citation. Duplicate path, symbol, and snippet collapse to the higher score. Two different snippets for the same symbol stay as separate hits so a later step can report the conflict.

## Context bundle

`IContextAssembler` builds one bundle per call. Fields: id, task id, agent id, project id, domain pack id and version when in scope, technology id when selected, requirement references, approved facts, unresolved facts, not-approved facts, evidence, exclusions, conflicts, permitted classes, budget, used characters, estimated tokens, and the timestamp.

The bundle is not inserted into a table and is not sent to the model. `NarrateAsync` still uses a fixed prompt with `ContainsSourceCode` false. `AI:AllowExternalSourceTransmission` remains false.

Suggested and inferred requirements are withheld from the generator's approved facts. Unresolved requirements stay in the unresolved section. A secret marker in requirement text is replaced with `[redacted]` before it enters the bundle.

## Context budget

`Context:MaxCharacters` defaults to 8000. The assembler also caps at the agent's `maxInputCharacters`. Neither value is a model window. Measurement is the character length of the fact or hit plus its citation fields. Estimated tokens are `ceil(characters / 4)`. An item that does not fit is dropped with its citation, and the exclusion count records the reason `budget`. Conflicting hits are ordered ahead of unique hits so both sides survive when the budget allows. The assembler then keeps at most 12 hits from each permitted class before that budget.

## Agent access

The 16 specialists remain the catalog in `agents.json`. No agent is added. Classes are in ADR-018. `domain-discovery` is documents only. `solution-architect` is documents, confirmed domain, and selected technology. `platform.project-generator` is documents and technology. The pilot runtime may label domain scope as `eodb` `1.0.0` because that workflow already requires the pack. The public `POST /context` route does not. It reads the discovery row.

Tool permissions in `agents.json` are unchanged. Agents do not receive a query that reads the knowledge table without a class filter.

## API and MCP

| Call | Behavior |
|---|---|
| `POST /api/projects/{id}/knowledge` | Register document, domain, or technology text |
| `POST /api/projects/{id}/knowledge/documents` | Index uploaded documents for that project |
| `GET /api/knowledge/search` | Existing query, plus optional scope fields |
| `POST /api/projects/{id}/context` | Assemble and return one bundle |
| `search_source_code` | Same optional scope fields. No new tool name |

There is no SQL tool and no shell tool on these routes. An unknown class or an unknown agent returns HTTP 400. Implementation text cannot be registered through the text API.

## Database

Patch `005_knowledge_classes` adds nullable text columns on `Chunks` for SQLite and PostgreSQL. Startup applies it after patches 002, 003, and 004. `EnsureCreated` is not the migration. Tests cover a fresh SQLite database and a database shaped like Phase 4: an existing requirement and an existing chunk remain readable, and the old chunk's class stays null. PostgreSQL SQL text uses `ADD COLUMN IF NOT EXISTS` and does not drop tables. `data/factory.db` was not present and was not created by the test run.

## Security and isolation

- Project A's document text is not returned for project B.
- Healthcare and an unconfirmed domain do not receive EODB catalogue notes.
- Technology `dotnet` does not return a `java` row.
- An empty repository list returns no implementation hits.
- `Password=` text is rejected at registration and redacted in a bundle. The tests do not find the secret in the response.
- Search and context JSON for ingested documents do not contain `StoredPath`.
- Source indexing still writes relative paths and the implementation class. The six reference roots were not modified.
- Retrieved text is copied into evidence fields. It is not parsed as tool permissions, approval rules, or configuration.

## EODB pilot

`requirement-to-project` still has the same steps and one approval at `solution-architect`. The architect and generator outputs now include a `context` object. The architect's permitted classes include document, domain, and technology, and they do not include implementation. The unresolved fee sentence stays unresolved. The generator's permitted classes do not include implementation. The generated project tests passed. `generated-projects` in this repository still contains only `.gitkeep` from 11 December 2026. The test writes its project under a temporary directory.

## Source repositories

Status and `rev-parse` only. Working trees are clean. This phase did not write to them.

| Repository | Path | HEAD |
|---|---|---|
| TG-iPASS | `D:\TGIPASSV1` | `9457a31` |
| Nivesh Mitra API | `D:\UPSWSAPI` | `09b41dd4` |
| Meghalaya | `D:\MIPA` | `89e29a54` |
| TTAP | `D:\TTAPV1` | `45d456f` |
| TG Industries | `D:\TGIndustries` | `39d0865` |
| Nivesh Mitra web | `D:\TGIPASS\UPSWS3.0` | `620ab448e` |

TG-iPASS HEAD differs from the `f216886` recorded in Phase 4. The working tree is clean. This phase did not check out, pull, or commit that repository.

## Known limitations

- The unfiltered search remains the pilot index-plus-catalogue path. Isolation starts when a scope field is set.
- There is no repository-registration table and no technology-pack registry. `FactoryProject` still has no domain or technology column.
- Context bundles are not stored, so there is no later GET by bundle id.
- Token estimates are `ceil(characters / 4)`, not a provider tokenizer.
- Secret detection uses the existing four markers. It is not a general sensitive-data scanner.
- `pgvector` is unused.
- The assembler retrieves at most 12 hits per class before the character budget.

## Deviations from ADR-010

Recorded in ADR-018. The important ones: the pilot search stays unfiltered; a null class means implementation and old rows are not rewritten; bundles are not stored; technology and repository scope do not require new registries; catalogue notes stay synthesized; the size estimate is character-based.

## Recommended next phase

Phase 6, the technology-pack framework, with `ProjectGenerator` output unchanged. Do not start it from this result. Do not register another domain pack, do not add `universal-document-to-project`, and do not start cross-domain generation until that work is explicitly approved.
