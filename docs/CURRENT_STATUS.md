# Current status — EODB Domain-Specific AI Software Factory

**As of 14 December 2026.** This is a snapshot of the factory task. The evidence behind it is the 11 December 2026 test run recorded in `docs/implementation/IMPLEMENTATION_LEDGER.md`. No later code change has been made. The factory folder is not a Git repository.

## Where the task stands

Phases 0 through 6 of `docs/implementation/IMPLEMENTATION_ROADMAP.md` are in place for a **local pilot**, not for a full state Single Window System.

A person can upload requirement text, run the `requirement-to-project` workflow, approve the solution architect by name, and receive a new .NET 10 solution that implements **investor application intake only**. The new solution does not reference TG-iPASS, Nivesh Mitra, Meghalaya, TTAP, or TG Industries.

`generated-projects/` currently contains only `.gitkeep`. The pilot solution from the test run was written to a temporary folder and was not kept here.

## Last verification

| Check | Result |
|---|---|
| Command | `dotnet test execution-plane/EodbFactory.slnx` |
| SDK | .NET 10.0.401 |
| Date | 11 December 2026 |
| Result | 10 passed, 0 failed, about 17 seconds |
| Included | Approval gate, catalogue search, index of three real source files, and `dotnet test` of a generated `PILOT-EODB` solution |

That run is the last automated proof. It has not been repeated on 14 December.

## Phase snapshot

| Phase | State on 14 December 2026 |
|---|---|
| 0 Workspace discovery | Done. Six source repositories identified and left in place. |
| 1 Control plane | Done as written rules and a module catalogue. Prompt files are not loaded by the runtime. |
| 2 Platform API | Done on SQLite. Swagger and `/health` are registered. Docker Compose for PostgreSQL was not started. |
| 3 Agent runtime | Done. Fifteen definitions, one runtime, named approval before file writes. |
| 4 Source and document intelligence | Done for C# syntax, SQL names, ASPX directives, and Markdown in the automated test. PDF, DOCX, and XLSX compile and were not the file used in that test. |
| 5 Requirement pipeline | Done for numbered and normative sentences, classification, gaps, and trace links. |
| 6 Project generation | Done for the investor slice. Department forms, CAF, fees, payments, NSWS, and approval routers are listed when matched and are not generated. |

## What is usable today

- Read the investigation: `docs/investigation/WORKSPACE_DISCOVERY_REPORT.md` and `docs/investigation/EODB_COMMON_DOMAIN_ANALYSIS.md`.
- Read the design: `docs/architecture/SYSTEM_ARCHITECTURE.md` and `docs/decisions/`.
- Start the host: `.\scripts\build.ps1` then `.\scripts\run-platform.ps1` (`http://localhost:5088`).
- Search department-wise approval without an index. Hits are labelled `catalog` and cite `insertDepartmentProcess` (TG-iPASS) and `SaveDeptWiseWizardAsync` (Nivesh Mitra).
- Index selected files with `POST /api/source-projects/index`. Those hits are labelled `index`.
- Upload a txt, md, csv, docx, xlsx, or pdf requirement file and run `requirement-to-project`.

Source roots in `source-applications/manifest.json` remain read-only. `D:\TGIPASS\UPSWS3.0` is Uttar Pradesh Nivesh Mitra. TG-iPASS is `D:\TGIPASSV1`.

## What this task does not deliver yet

- A complete, independently deployable Single Window for a new state.
- Semantic compilation of the .NET Framework websites. `General.cs` above 1 MB is signatures only.
- Nivesh Mitra PostgreSQL function bodies. They are not in Git.
- A running pgvector database. `infrastructure/database/001_factory.sql` is a script. Docker is not part of the verified setup.
- External model calls. The default provider is Mock. OpenAI and Anthropic adapters exist and were not used in the test run.
- Enforcement of each agent's `allowedTools` list as a sandbox. MCP schemas are `{ "type": "object" }`.
- A factory Git history, a commit inside a generated project, or any deployment.

A sample SRS from the test suite is under `data/uploads/` (gitignored). It is the pilot text, not a state's real SRS.

## Decisions still waiting on a person

1. Bring one real SRS and review the blueprint before approval.
2. Name the first module after investor intake that may be generated.
3. Allow or refuse external model calls. Leave `AI:AllowExternalSourceTransmission` false until that review.
4. Add PostgreSQL only if hybrid search must leave the local SQLite file.

## Where to read next

| Question | Document |
|---|---|
| What was tested, and what is unfinished | `docs/implementation/IMPLEMENTATION_LEDGER.md` |
| Planned phases and explicit non-goals | `docs/implementation/IMPLEMENTATION_ROADMAP.md` |
| How to run and reset | `docs/operations/local-development.md` |
| Why the shape is a .NET 10 monolith on SQLite | `docs/decisions/` |
