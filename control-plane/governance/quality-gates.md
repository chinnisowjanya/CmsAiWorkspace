# Quality gates

A change to the factory is ready to keep when:

1. `dotnet test execution-plane/EodbFactory.slnx` passes.
2. NuGet audit reports no high or moderate advisory on a package the factory directly chooses. Transitive packages that cannot be lifted are written in the ledger with the advisory id.
3. Generated SQL and the secret scan still fail closed.
4. The README still says the generated slice is investor intake.
5. No secret value from the state applications is copied into docs, tests, or logs.

The factory CI workflow restores, builds, and tests the solution, and fails if a `.env` file is present.
