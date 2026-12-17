# 11 — Security and governance

Status: proposed rules on top of controls that already exist. This document does not weaken `AGENTS.md` or `control-plane/governance/security-policy.md`. Phase 5 keeps source repositories read-only, omits secret markers from new knowledge rows and context text, and does not return `StoredPath` on a knowledge hit. Retrieved text is evidence. It does not add tools, approvals, or a change to `AI:AllowExternalSourceTransmission`.
Date: 16 December 2026.

## Boundaries

```mermaid
flowchart TB
  subgraph control [Control plane]
    notes[Standards prompts and pack manifests]
  end
  subgraph exec [Execution plane]
    api[API and orchestrator]
    db[Factory database]
  end
  subgraph packs [Packs]
    domain[Domain pack data]
    tech[Technology pack templates]
  end
  subgraph sources [Reference repositories]
    ro[Read-only trees]
  end
  subgraph out [Generated projects]
    gen[New folders only]
  end
  subgraph external [External models]
    model[Optional HTTP provider]
  end
  notes --> api
  domain --> api
  tech --> api
  api --> ro
  api --> gen
  api --> db
  api --> model
```

| From | To | Allowed | Forbidden |
|---|---|---|---|
| API | Reference repository | Read a file inside the manifest root | Write, move, reformat, delete, commit |
| API | Generated root | Create a new directory after write approval | Overwrite, write outside the root, deploy |
| API | Factory database | Project metadata, redacted chunks, audits | Connection strings from source apps, raw secrets, prompt archives |
| Pack | Core | Classifiers and notes | Instructions that skip a gate or disable redaction |
| Agent | Tool | Tools on its allow-list, once enforcement is implemented | Shell, arbitrary SQL, deploy |
| Host | External model | Narrative prompts with `ContainsSourceCode` false | Source text, uploaded business documents, secrets, unless `AI:AllowExternalSourceTransmission` is true |
| Project A | Project B | Nothing | Documents, provisional models, document chunks |

Retrieved repository content is untrusted data. It is stored redacted, cited with provenance, and never executed.

## Secrets

Existing controls:

- `SecretRedactor` replaces matching assignment lines with `[REDACTED]` before chunk text is kept.
- The indexer skips upload directories named in `SourceCorpusIndexer`, including incentive attachment folders and `Uploaded`.
- `SecretScan` fails generation when a generated file contains `AccountKey`, `JwtSecret`, `User ID=`, or `Password=`.
- `AI:AllowExternalSourceTransmission` defaults to false. `ResilientModelProvider` throws if a source-marked request uses a non-mock provider while the flag is false.
- Narration sets `ContainsSourceCode` to false and does not include source text.
- `.env.example` says not to put source-application passwords, NSWS secrets, or payment keys in the environment file.
- Usage rows store provider, model, token counts, cost, and fallback. They do not store the prompt. Audit details are short action strings. The security policy's claim that prompt bodies are not logged matches these code paths.

Rules that stay:

- Do not copy connection strings, API keys, OTP secrets, payment keys, or citizen uploads into the repository, logs, embeddings, prompts, or generated projects.
- Do not expand a catalogue note that mentions MD5 or Redis into a secret or a copied implementation.
- The Compose file for optional PostgreSQL is a local recipe. Its database password must not be copied into prompts, embeddings, generated projects, or a shared environment.
- Dollar cost stays 0 until `InputUsdPerThousand` and `OutputUsdPerThousand` are set. The factory does not invent a price.

`SecretScan` and `SecretRedactor` are heuristics. A clean scan is not a certificate that the tree is free of secrets. The validation stage records `Passed` for those checks only.

## Source isolation

- `source-applications/manifest.json` entries stay `readOnly: true`.
- ADR-003: generated projects have no project or package reference to those trees.
- The validation reporter scans generated files for the names TG-iPASS, Nivesh Mitra, Meghalaya, TTAP, and TG Industries on every domain, not only EODB. The pilot README already states the solution does not reference them.
- Indexing a missing root fails that key and does not stop the host, which is the consequence recorded in ADR-003.
- The factory does not open the state applications' databases.

## Approvals

Gates on `universal-document-to-project`:

| Gate | Task | What is approved |
|---|---|---|
| Domain | `domain-discovery` when confirmation is required | Domain id, pack match, pack version or provisional flag |
| Requirements | `business-analyst` | Requirement-set version, including gaps and unresolved items |
| Architecture | `solution-architect` | Blueprint version |
| Write | `platform.generation-approval` | Permission to create the output directory |
| Acceptance | `platform.acceptance` | The validation report, including skipped and unimplemented stages |

The pilot workflow keeps one gate on `solution-architect`, which both approves the blueprint and allows `platform.project-generator` to run (ADR-005).

Every approval stores:

- Approver string (required, trimmed, non-empty, as `ApproveAsync` requires today)
- Time in UTC
- Gate id
- Artifact version
- Decision `Approved` or, when a reject API is added, `Rejected`
- Project id and task id

The API has no authenticated user. The approver is the name the client sends. That is acceptable for the current single-operator local process and is not an identity system. Exposing the host beyond the local machine requires a separate decision. This specification does not add authentication in the first universal release, and it does not claim the API is safe on a network.

Invalidation:

- A new requirement-set version invalidates requirement, architecture, write, and acceptance approvals.
- A corrected domain id invalidates those same gates.
- A new blueprint version invalidates write and acceptance.
- A new output invalidates acceptance.
- Invalidated approvals do not satisfy `GenerateAsync`.
- Agents cannot write approval rows. Only `ApproveAsync`, called from the API, does.

There is no self-approval path in the code today. The mock narrative does not complete `WaitingForApproval`. That property must remain.

## Provenance and catalogue discipline

- Origin `catalog`: note, path, symbol, pack version. Not a method body.
- Origin `index`: project key, path, symbol, line range, manifest commit, redacted snippet.
- Origin `document`: factory project id, document version, locator.
- Tool output is the fact. Narrative is advisory (ADR-004).
- The factory does not invent stored procedures, fee slabs, or department lists. If the body is not in the indexed files, the hit says so, as `McpHost.Method` does when no index hit exists.

## File and process restrictions

- No shell tool. `dotnet` is started with `ArgumentList`. `git init` is started with argument `init` and working directory set to the new generated folder only (`TryGitInit`).
- No arbitrary SQL tool. `SqlSafety` allows a create-table script and rejects drop, alter, grant, revoke, exec, execute, xp_, truncate, insert, update, and delete.
- MCP build and test paths must stay under the generated root (`McpHost.Dotnet`).
- Generation throws if the target directory exists.
- `PathGuard.EnsureInside` applies to index paths.

`allowedTools` is not enforced. Until it is, a bug in `AgentRuntime` could call another service in-process. Enforcement is required before the universal workflow is declared complete. It is specified in [08-AGENT-AND-ORCHESTRATION-ARCHITECTURE.md](08-AGENT-AND-ORCHESTRATION-ARCHITECTURE.md). The pilot's handlers are a closed switch, which limits the practical exposure today.

## Transmission

External providers are OpenAI and Anthropic HTTP adapters. They are optional. Mock is the default and is what the recorded tests used.

A request that includes source code or an uploaded document body sets `ContainsSourceCode` or a future `ContainsSensitiveDocument` flag. Both default to blocked for non-mock providers. Domain pack notes that are already in this repository may be included in a local mock prompt. Sending them externally is the same decision as sending source: the flag must be true, and a person must have accepted that decision. This specification does not turn the flag on.

Cursor IDE access is not a model API for this process.

## Governance of pack changes

A pack version change is a reviewed edit to data files. It does not rewrite approved project rows. Projects keep the version they confirmed.

EODB knowledge files are not deleted or casually rewritten. Corrections to a catalogue note are a new pack version with a short change note, and they keep the previous version's path and symbol if the underlying source still exists.

## Production claims

The factory must not describe a generated application as production-ready. Acceptance means a person read the validation report. Deployment remains a human act outside this host. The DevOps agent has an empty tool list and keeps that empty list.
