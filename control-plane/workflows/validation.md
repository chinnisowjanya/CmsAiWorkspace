# Validation

Before a generated folder is accepted:

- SQL is create-only.
- The tree is scanned for `Password=`, `AccountKey`, `JwtSecret`, and `User ID=`. A hit fails the run.
- The generated solution is a separate `.sln`. The factory test runs `dotnet test` on it.

Factory tests also cover the task state machine, C# secret redaction, SQL procedure names, the requirement extractor, catalogue provenance for department approval, ownership batching, path escape, health, the fifteen agent definitions, MCP `tools/list`, the approval gate, and indexing of three real files when those paths exist.

A compiled factory is not treated as a completed multi-department Single Window. The ledger says what the last test run proved.
