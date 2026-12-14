# Platform HTTP contract

| Method | Path | Role |
|---|---|---|
| GET | `/health` | Database connectivity and the fifteen agent definitions |
| GET | `/swagger` | OpenAPI UI |
| POST | `/api/projects` | Create a factory project (`name`, `stateCode`, `stateName`) |
| POST | `/api/projects/{id}/documents` | Upload one requirement file |
| GET | `/api/projects/{id}/requirements` | Classified requirements |
| GET | `/api/projects/{id}/requirements/trace` | Trace links |
| POST | `/api/orchestration/projects/{id}/runs` | Start `requirement-to-project` |
| GET | `/api/orchestration/runs/{id}` | Run and tasks |
| POST | `/api/orchestration/tasks/{id}/approve` | Body `{ approver, comment }` |
| GET | `/api/knowledge/search` | Query `q`, optional `projectKey`, `limit` |
| GET | `/api/knowledge/symbols` | Stored symbols |
| GET | `/api/source-projects` | Manifest entries |
| POST | `/api/source-projects/index` | Read-only index of a manifest project |
| GET | `/api/agents` | The fifteen definitions |
| POST | `/mcp` | JSON-RPC tools |

Run and task responses use `{ run, tasks }`. Task `state` and run `state` are strings such as `WaitingForApproval` and `Completed`.
