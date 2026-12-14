# Agent execution

States: Created, Queued, Assigned, Running, WaitingForApproval, Completed, Failed, Cancelled.

A running task may return to Queued once (`Attempt` less than 2). The next failure is Failed.

Input and output are JSON. Each of the fifteen definitions has an input schema and an output schema. The runtime validates the tool JSON before it asks the model for a narrative. The narrative is an extra field. It is not a fact.

The solution architect sets the task to WaitingForApproval. Approval requires a non-empty approver name, stores that name on the blueprint, and then releases the later tasks.

Agents do not share a writable directory in one batch. Ownership prefixes are `blueprint`, `spec/database`, `spec/backend`, `spec/frontend`, `spec/api`, `spec/workflow`, `spec/docs`, `generated-projects`, `generated-projects/tests`, `generated-projects/security`, and `generated-projects/deploy`.
