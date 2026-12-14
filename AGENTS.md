# EODB Domain-Specific AI Software Factory

This folder is the factory. The state applications are read-only references listed in `source-applications/manifest.json`. Do not modify, move, reformat, or commit them from this workspace.

## Read before changing behaviour

- `docs/investigation/WORKSPACE_DISCOVERY_REPORT.md`
- `docs/investigation/EODB_COMMON_DOMAIN_ANALYSIS.md`
- `docs/architecture/SYSTEM_ARCHITECTURE.md`
- `docs/implementation/IMPLEMENTATION_LEDGER.md`
- `docs/decisions/`

## Hard rules

- Do not copy connection strings, API keys, OTP secrets, payment keys, or citizen uploads into this repository, logs, embeddings, or prompts.
- Do not send source text to an external model unless `AI:AllowExternalSourceTransmission` is explicitly true.
- Do not invent stored procedures, PostgreSQL functions, fee slabs, or department lists. If the body is not in Git, say so.
- Catalogue hits are notes. Indexed hits are the only stored source fragments, and they must keep project, path, symbol, and line range.
- A generated project must not reference TG-iPASS, Nivesh Mitra, Meghalaya, TTAP, or TG Industries.
- Do not overwrite `generated-projects` folders. Do not deploy anything to a government environment.
- State-specific rules belong in the new project's configuration, not in `if (state == ...)` inside the factory.
- The solution architect stops for a named human approval before files are written.

## Layout

`execution-plane/platform-api` is the host. Agent definitions are `execution-plane/agents/definitions/agents.json`. Orchestration, requirements, generation, validation, and MCP sources compile into `EodbFactory.Application`.

## Verify

```powershell
.\scripts\build.ps1
```

That restores, builds, and tests. A change to generation or orchestration is not done until `dotnet test` passes, including the pilot project test.
