# Control plane

This plane is the rules and the catalogue. It does not serve HTTP. The process that runs is `execution-plane/platform-api`.

Read in this order:

1. `docs/investigation/WORKSPACE_DISCOVERY_REPORT.md` — what is actually in the workspace.
2. `docs/investigation/EODB_COMMON_DOMAIN_ANALYSIS.md` — which capabilities are common, partial, or state-specific.
3. `knowledge-base/eodb-module-catalog.json` — the same modules, in the form the classifier loads.
4. `docs/architecture/SYSTEM_ARCHITECTURE.md` — how a request moves through the factory.
5. `docs/decisions/` — why SQLite, why a monolith, why tools own the facts.
6. `execution-plane/agents/definitions/agents.json` — the fifteen agents, their tools, and their schemas.
7. `control-plane/workflows/requirement-to-project.md` — the only workflow the orchestrator runs.
8. `docs/implementation/IMPLEMENTATION_LEDGER.md` — what the last build and test run actually proved.
9. `docs/CURRENT_STATUS.md` — snapshot of the factory task.

If a Markdown file and the catalogue disagree, fix both in the same change. The catalogue is what classification executes.

Source roots in `source-applications/manifest.json` are read-only. Commits recorded there are the ones inspected on 11 December 2026. Re-index after those repositories move.

## What an agent may treat as a fact

- A line extracted from an uploaded document, with its file name and locator.
- A catalogue source whose path was checked during discovery.
- An index hit with project key, relative path, symbol, and line range.
- A gap when none of those exist.

## What an agent may not treat as a fact

- A similar name in another state.
- A PostgreSQL function body or SQL Server procedure body that is not in Git.
- A fee, SLA number, or department code that the uploaded document did not state.
- A catalogue note presented as source code. The search field `origin` is `catalog` or `index` for that reason.
