# Human approval

File generation waits on the solution-architect task. `POST /api/orchestration/tasks/{id}/approve` requires an approver name. The name is stored on the blueprint and in the audit log.

Approval is not inferred from a successful model call. The mock provider can narrate the step and the task still waits.

Destructive operations that the factory refuses without a person:

- Overwriting an existing generated project.
- Executing SQL other than the create script that was written to disk.
- Deploying. No tool exists for it.

Original state repositories are not writable by the indexer.
