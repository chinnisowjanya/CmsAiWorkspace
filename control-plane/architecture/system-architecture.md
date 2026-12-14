# System architecture

The running description, including the diagrams, is `docs/architecture/SYSTEM_ARCHITECTURE.md`.

Short form: one .NET 10 process. Control-plane Markdown and the module catalogue are data. The API, orchestrator, fifteen agent definitions, indexer, and generator are the execution plane. Source applications stay outside the process and are read through `source-applications/manifest.json`.
