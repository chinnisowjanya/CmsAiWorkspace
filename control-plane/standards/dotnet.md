# .NET standard for generated applications

- Target `net10.0`. The SDK used to build the factory is 10.0.401. TG-iPASS module APIs are already `net10.0`. Nivesh Mitra is `net8.0` and is not the template runtime.
- Use a Domain, Application, Infrastructure, API, and Razor Web split.
- Keep validation in the Application project so the API and the Razor page call the same rules.
- Persist with EF Core SQLite in the pilot. Do not add a reference to `System.Data.SqlClient`, Npgsql production databases, or any project under the manifest roots.
- Do not generate Web Forms, ASMX, or `DataSet` return types. Those are the legacy shape, not the target.
- Nullable reference types and implicit usings stay on.
