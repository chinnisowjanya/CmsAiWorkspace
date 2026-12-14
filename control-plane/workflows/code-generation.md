# Code generation

`ProjectGenerator` writes `{STATECODE}-EODB` under the configured generated-projects path.

Layout:

```text
src/{Id}.Domain
src/{Id}.Application
src/{Id}.Infrastructure
src/{Id}.Api
src/{Id}.Web
tests/{Id}.Tests
database/001_investor_application.sql
docs/blueprint.json
docs/provenance.json
```

`{Id}` is the state code with the first letter uppercased and the rest lowercased (`PILOT` becomes `Pilot`). The folder name keeps the code as entered, uppercased (`PILOT-EODB`).

The API persists an investor application in SQLite. The Razor Apply page validates and does not persist. SQL is checked for `CREATE TABLE` and rejected if it contains drop, alter, grant, exec, insert, update, or delete.

`git init` runs in the new folder. The factory does not commit. If a folder with that name already exists, generation throws rather than overwrite it.
