# Configuration

Runtime settings are in `execution-plane/platform-api/appsettings.json` and in environment variables. `.env.example` lists the names. Do not put keys in this folder.

`Factory:Root` is optional. When it is empty, the host walks upward from the content root until it finds `AGENTS.md` and `execution-plane`.
