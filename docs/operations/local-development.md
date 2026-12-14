# Local development

## Start

Install the .NET 10 SDK. From the factory root:

```powershell
.\scripts\build.ps1
.\scripts\run-platform.ps1
```

The API listens on `http://localhost:5088`. Health is `/health`. Swagger is `/swagger`.

The database file is `data/factory.db`. Delete that file to reset factory state. Do not delete anything under the six source roots.

## Configuration

Copy `.env.example` to a private `.env` if you need keys. The process reads environment variables, not the `.env` file, unless you load them yourself. `AI__Provider=Mock` is the default. `AI__AllowExternalSourceTransmission` stays false.

`Factory__GeneratedProjectsPath` and `Factory__DatabasePath` override the paths in `appsettings.json`.

## PostgreSQL

`infrastructure/docker-compose.yml` is optional. Docker was not installed when this factory was built. Set `ConnectionStrings__Factory` to a string that contains `Host=` to select Npgsql. The pgvector table in `infrastructure/database/001_factory.sql` is not applied automatically.

## Troubleshooting

- Restore fails on `PdfPig`: the package id is `PdfPig`, not `UglyToad.PdfPig`.
- A generated folder already exists: the generator will not overwrite it. Remove that folder yourself if you intend to regenerate.
- Search returns only `catalog` hits: the file has not been indexed. `POST /api/source-projects/index` with a project key and relative paths.
- `General.cs` has no method bodies in the index: files over 1 MB are signatures only.
- The solution architect never finishes: that is the approval gate. Approve the task with a person's name.
- Tests write uploads under `data/uploads` when `Factory:UploadPath` is left at the default. `data/` is gitignored.

## What not to do

Do not point the factory or a generated app at a government database. Do not commit `.env`. Do not move the source repositories to match `source-applications/`.
