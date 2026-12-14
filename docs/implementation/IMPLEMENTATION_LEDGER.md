# Implementation ledger

The task snapshot is `docs/CURRENT_STATUS.md` (14 December 2026). This file is the 11 December test record.

Date of this entry: 11 December 2026.

`dotnet test execution-plane/EodbFactory.slnx` passed: 10 tests, 0 failed, about 17 seconds, .NET SDK 10.0.401. The run includes generation of a `PILOT-EODB` solution and `dotnet test` of that solution. It also indexes three real files when `D:\MIPA`, `D:\UPSWSAPI`, and `D:\TGIPASSV1` are present, which they were on this machine.

## What that run proved

- Task states reject an illegal jump from Created to Running.
- The C# indexer redacts a password assignment and keeps the method name.
- The SQL scanner reads `USP_INSCFEDEPARTMENTAPPROVALS`.
- Numbered requirements are kept, and "reasonable" is marked ambiguous.
- Catalogue search for department-wise approval returns `insertDepartmentProcess` and `SaveDeptWiseWizardAsync` with `origin: catalog`.
- Overlapping ownership prefixes are not batched together.
- A path that escapes the root is rejected.
- `/health` succeeds, `/api/agents` returns 15 definitions, and MCP `tools/list` includes `search_source_code`.
- A sample SRS stops at `WaitingForApproval`, writes no project, and after approver `Reviewer` finishes `Completed`. The generated `Pilot.Api` program exists, the README says the solution does not reference TG-iPASS, and the requirements include `state-specific`, ambiguous, and `integration`.
- Index hits for `InsertCFEDepartmentApprovals` and `SaveDeptWiseWizardAsync` come back with `origin: index`.

## Phase status

| Phase | Status | Evidence |
|---|---|---|
| 0 Discovery | Done | `docs/investigation/WORKSPACE_DISCOVERY_REPORT.md`, `docs/investigation/EODB_COMMON_DOMAIN_ANALYSIS.md` |
| 1 Control plane | Done as notes grounded in those reports | `control-plane/`, `AGENTS.md`, `README.md`, `.env.example` |
| 2 Platform host | Done for local SQLite | API project builds. Health check opens the database. Swagger is registered. |
| 3 Agent runtime | Done | Fifteen definitions, one runtime, approval gate covered by the test above |
| 4 Source and documents | Done for syntax indexing and the formats in the document project | Real-file index test passed. PDF, DOCX, and XLSX compile; the automated test uploaded Markdown |
| 5 Requirements | Done for the extractor and classifier described in `control-plane/requirements/` | Sample SRS classifications asserted |
| 6 Generation | Done for the investor-application pilot only | Generated solution tests passed |

## Decisions recorded in code

- .NET 10 modular monolith. Solution file is `execution-plane/EodbFactory.slnx`.
- SQLite is the default. `SQLitePCLRaw.lib.e_sqlite3` is pinned to 2.1.14 so the 2.1.11 advisory is not restored. PostgreSQL is selected only when the connection string contains `Host=`. Docker is not installed here, so Compose was not started.
- Source trees are not copied. `source-applications/manifest.json` points at the six repositories.
- Tool JSON is the fact. The model adds `narrative`. Default provider is Mock. OpenAI and Anthropic are HTTP adapters, not SDKs.
- Files are written only after a named approval. There is no deploy tool.
- A batch may hold two non-overlapping tasks. They run one after another, not with `Task.WhenAll`.
- Embeddings are a 64-dimension stable hash. They are not a hosted embedding model.
- PDF uses the NuGet id `PdfPig` 0.1.16. `UglyToad.PdfPig` 0.1.10 is not a stable package.
- `OpenTelemetry.Api` is pinned to 1.15.3. Versions before that are in GHSA-g94r-2vxg-569j. The restore after the pin reported no NU1902 or NU1903 warning.

## Not done

- The generator does not build department forms, CAF questionnaires, fee engines, payment clients, NSWS, or approval routers. Those names can appear in `docs/blueprint.json` and stay unimplemented.
- Roslyn here is syntax only. .NET Framework websites are not semantically compiled. `General.cs` is signature-only above 1 MB.
- Nivesh Mitra PostgreSQL function bodies are not in the workspace, so they cannot be retrieved.
- pgvector is a SQL script, not a running database.
- Prompt files under `control-plane/prompts/` are instructions. The runtime does not load them. Its narration prompt is the short string in `AgentRuntime`.
- MCP input schemas are `{ "type": "object" }`. Tools check required fields in code.
- `allowedTools` on an agent definition is policy text. The runtime does not start a separate sandbox that hides the other tools.
- External model calls were not part of the test run. Cost rates stay 0 so no price is invented.
- The factory folder is not itself a Git repository. Generated projects run `git init` and do not commit.
- No component here is cleared for a government production deployment.

## Next human decisions

1. Choose one real SRS and review the blueprint before approving it.
2. Choose the first module beyond investor intake that is allowed to be generated.
3. Authorise or refuse external model calls. Keep source transmission off until that review names what may leave the machine.
4. Install Docker only if PostgreSQL search is actually required.
