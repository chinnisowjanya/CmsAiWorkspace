# Agent contract

Each definition has `agentId`, `agentName`, `description`, `capabilities`, `allowedTools`, `knowledgeScopes`, `maxInputCharacters`, `timeoutSeconds`, `inputSchema`, and `outputSchema`.

Input always includes `projectId`. Output is the object named in the definition (`requirements`, `summary`, `modules`, `hits`, `mappings`, `blueprint`, `sql`, `services`, `pages`, `endpoints`, `statuses`, `sections`, `testCases`, `findings`, `deployment`).

`IAgentRuntime.ExecuteAsync` returns that object plus `narrative`. `HealthCheckAsync` is true only when exactly fifteen distinct ids are loaded.

The runtime does not grant a tool the definition does not list. MCP still exposes the full tool list to a caller of `/mcp`; agent definitions are the policy for which specialist is supposed to use which tool. Enforcement of that list inside the runtime is not a separate sandbox process.
