# Agent architecture

One `AgentRuntime` loads `execution-plane/agents/definitions/agents.json`. There are fifteen definitions. Adding a specialist means adding a definition and a branch in the runtime, not a new service.

The orchestrator is a singleton and opens a scope per task so the SQLite context is not shared. It selects up to two non-overlapping tasks and executes them in series.

Tool output is validated against the definition's output schema. The model then adds `narrative`. Downstream readers use the tool fields (`sql`, `statuses`, `outputPath`), not the narrative.
