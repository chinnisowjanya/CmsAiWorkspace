# Factory data

`FactoryDbContext` creates the SQLite schema with `EnsureCreated`. Entities cover projects, documents, requirements, trace links, chunks, symbols, runs, tasks, approvals, audits, AI usage, artifacts, and blueprints.

The file path comes from `Factory:DatabasePath` (default `data/factory.db`). A connection string containing `Host=` selects Npgsql instead. That path was not exercised in the test run because PostgreSQL is not installed.

Generated applications have their own SQLite file. They do not open the factory database.
