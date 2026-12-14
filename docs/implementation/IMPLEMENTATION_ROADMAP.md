# Implementation roadmap

Date: 11 December 2026

This roadmap is the one executed in this workspace. Later phases of a full multi-department generator are listed as future work, not as completed claims.

## Phase 0 — Discovery

Done. Reports:

- `docs/investigation/WORKSPACE_DISCOVERY_REPORT.md`
- `docs/investigation/EODB_COMMON_DOMAIN_ANALYSIS.md`

Facts that changed the design:

- The factory folder was empty. Source apps are separate Git repositories and stay in place.
- No architecture-proposal file was in the workspace.
- .NET SDK 10.0.401 is installed. Docker and PostgreSQL are not.
- TG-iPASS business behaviour is still procedure-shaped. Nivesh Mitra's CAF behaviour is in PostgreSQL functions that are not in Git. Meghalaya has procedure names and a small road-cutting script set.
- TTAP contains citizen uploads. Indexers must skip those folders.

## Phase 1 — Control plane and workspace

- Root `AGENTS.md`, `README.md`, `.gitignore`, `.env.example`.
- Control-plane notes grounded in the discovery report.
- Source manifest and module catalogue.
- Architecture decision records.

Exit: a new session can tell which folders are read-only references and which folder is the factory.

## Phase 2 — Platform host

- .NET 10 Web API, SQLite, health, Swagger, structured logging, problem responses.
- Optional Npgsql when a Postgres connection string is supplied.
- Docker Compose file for Postgres and pgvector, not used until Docker exists.
- AI provider interface, mock provider, OpenAI and Anthropic HTTP adapters.

Exit: `GET /health` and `GET /swagger` from `scripts/run-platform.ps1`.

## Phase 3 — Agent runtime

- Fifteen definitions in `execution-plane/agents/definitions/agents.json`.
- One runtime, orchestrator, task state machine, single retry, approval, ownership batches.
- Workflow `requirement-to-project`.

Exit: a test run reaches `WaitingForApproval` on the solution architect and does not write a project before approval.

## Phase 4 — Source and documents

- Roslyn syntax indexer, SQL and ASPX scanners, secret-line redaction, path jail.
- Document extractors and hybrid search with `index` versus `catalog` provenance.
- Limited read of real files when they are present (CFE BAL, CAF repository, CFE approvals controller).

Exit: search for department-approval symbols returns real paths, and returns an explicit "not indexed" catalogue hit when the body was not indexed.

## Phase 5 — Requirements

- Extract numbered and normative lines.
- Classify against the catalogue.
- Record gaps instead of inventing rules.
- Trace requirement, business rule, module, source path, generated component, and test id.

Exit: a sample SRS produces stable requirement ids and at least one gap or ambiguity when the text is vague.

## Phase 6 — Pilot generator

- After approval, write `{STATE}-EODB` with Domain, Application, Infrastructure, API, Razor page, SQL file, and one xunit test.
- `git init` in that folder. No commit and no remote.
- Secret scan of the output.
- `dotnet test` the generated solution from the factory test when the network can restore its packages.

Exit: the generated API and test project build. The README states that only investor application intake was generated.

## Explicitly not in this delivery

- Generating every department form found in Nivesh Mitra.
- Porting `General.cs` or Meghalaya `DataSet` procedures.
- Semantic Roslyn compilations of .NET Framework websites.
- Live pgvector search.
- A production identity provider, payment gateway, or NSWS client.
- Automatic deployment.

Those items need a new state's approved SRS and, for payments and NSWS, separate security review.

## Order of work after this delivery

1. Index a chosen subfolder of one state with a human present, and review redaction.
2. Ingest one real SRS, not a sample, and review the blueprint before approval.
3. Replace the pilot investor slice with the first module that the blueprint marked as in scope.
4. Add PostgreSQL only when Docker or a database host exists.
5. Turn on an external model only with `AI:AllowExternalSourceTransmission` still false, and read the audit log.
