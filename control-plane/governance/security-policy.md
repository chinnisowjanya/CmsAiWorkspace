# Security policy

The loaded trees contain production configuration and, in TTAP, uploaded incentive files. This factory is not a place to republish them.

- Indexers replace lines that look like passwords, secrets, API keys, or connection strings with `[REDACTED]` before they are stored.
- Logs record provider, model, and token counts. They do not record prompt bodies.
- `AI:AllowExternalSourceTransmission` defaults to false. A model call that is marked as containing source code fails closed when the provider is not Mock.
- MCP `run_build` and `run_tests` accept a path only under `generated-projects`, and they pass it as a `dotnet` argument, not through a shell.
- Index paths must stay inside the manifest root for that project key.
- Approval requires a non-empty person name. The DevOps agent has an empty tool list.
- Generated SQL is rejected unless it is a `CREATE TABLE` script without `DROP`, `ALTER`, `EXEC`, `INSERT`, `UPDATE`, or `DELETE`.
- The factory does not open the SQL Server or PostgreSQL databases of the state applications.
