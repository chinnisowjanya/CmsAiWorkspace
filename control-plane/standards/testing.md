# Testing standard

Factory tests live in `execution-plane/tests` and use xUnit plus `WebApplicationFactory`. The API collection does not run in parallel.

A test that needs the six source trees must no-op when the path is missing, so CI on a machine without `D:\MIPA` still passes. On this workstation the three-file index test runs for real.

Generated solutions carry their own test project. The factory test restores and runs it, which needs NuGet access.

Do not assert a procedure name, route, or class that was not read from a file or from the catalogue.
