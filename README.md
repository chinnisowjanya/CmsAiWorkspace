# EODB Domain-Specific AI Software Factory

Local platform that reads a state's requirement text, cites the loaded Ease of Doing Business applications, and, after a named approval, writes a new .NET 10 solution. The new solution does not reference the existing state systems.

The investigation behind this design is in `docs/investigation/`. The running design is in `docs/architecture/SYSTEM_ARCHITECTURE.md`. The task snapshot is `docs/CURRENT_STATUS.md`. What the last test run proved is in `docs/implementation/IMPLEMENTATION_LEDGER.md`.

## What is loaded, and where it stays

| Key | State | Path | What it is |
|---|---|---|---|
| TGIPASS | Telangana | `D:\TGIPASSV1` | Web Forms site plus .NET 10 module APIs |
| NIVESH_MITRA_WEB | Uttar Pradesh | `D:\TGIPASS\UPSWS3.0` | Nivesh Mitra MVC application |
| NIVESH_MITRA | Uttar Pradesh | `D:\UPSWSAPI` | Nivesh Mitra .NET 8 APIs and PostgreSQL functions |
| MEGHALAYA | Meghalaya | `D:\MIPA` | Invest Meghalaya, .NET Framework |
| TTAP | Telangana | `D:\TTAPV1` | Incentive portal |
| TGINDUSTRIES | Telangana | `D:\TGIndustries` | Industries department Web Site |

`D:\TGIPASS\UPSWS3.0` is Uttar Pradesh, not TG-iPASS. These folders are not copied into this repository.

## Run

Requirements: .NET SDK 10. Docker is not required. PostgreSQL is not required. The default database is SQLite at `data/factory.db`.

```powershell
.\scripts\build.ps1
.\scripts\run-platform.ps1
```

- Health: `http://localhost:5088/health`
- OpenAPI: `http://localhost:5088/swagger`
- MCP JSON-RPC: `POST http://localhost:5088/mcp`

The model provider defaults to `Mock`. Set `AI__Provider` to `OpenAI` or `Anthropic` and supply a key only when sending requirements, not source code, is authorised. See `.env.example`. Source text is not sent externally unless `AI__AllowExternalSourceTransmission=true`.

`infrastructure/docker-compose.yml` starts PostgreSQL 16 with pgvector when Docker exists. The API uses that database only when `ConnectionStrings__Factory` contains `Host=`.

## Pilot flow

1. `POST /api/projects` with a state code and name.
2. `POST /api/projects/{id}/documents` with a txt, md, csv, docx, xlsx, or pdf file.
3. `POST /api/orchestration/projects/{id}/runs`.
4. The solution architect stops in `WaitingForApproval`. No project folder exists yet.
5. `POST /api/orchestration/tasks/{taskId}/approve` with an approver name.
6. The run writes `generated-projects/{STATE}-EODB` and initialises a Git repository there. It does not commit and it does not deploy.

The generated slice is investor application intake. Other modules found in the requirements are listed in `docs/blueprint.json` and are not generated as code.

Search without a prior index still returns catalogue provenance from the discovery notes, labelled `catalog`. `POST /api/source-projects/index` adds `index` hits with line ranges. Large files such as TG-iPASS `General.cs` are indexed as signatures only.

## Tests

`scripts/build.ps1` runs the factory tests. They cover the task state machine, C# redaction, SQL names, requirement extraction, catalogue provenance, MCP tool listing, the approval gate, and `dotnet test` of a generated pilot. When `D:\MIPA`, `D:\UPSWSAPI`, and `D:\TGIPASSV1` are present, one test indexes three known files and searches for `InsertCFEDepartmentApprovals` and `SaveDeptWiseWizardAsync`.
