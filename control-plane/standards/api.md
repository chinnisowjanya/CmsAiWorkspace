# API standard

The factory host is ASP.NET Core, controllers plus Swagger. Business decisions stay in the orchestrator, pipeline, indexer, and generator.

JSON uses camel case and string enums. Known client errors (`InvalidOperationException`, `ArgumentException`, `FileNotFoundException`) return 400 with the exception message and no stack. Other failures return 500 with the message and no stack.

Generated investor APIs expose:

- `GET /health`
- `POST /api/investor-applications`
- `GET /api/investor-applications/{id}`

Reference-application routes (for example `api/CAF/GetCFECAFDetails/{userid}/{unitid}` and `api/CAF/save-dept-wise-wizard`) are evidence. They are not the generated contract.
