# Workflow `requirement-to-project`

This is the only workflow in `WorkflowCatalog`.

```text
requirement-extraction
  ├── business-analyst
  │     └── source-discovery
  └── domain-intelligence
        └── reusable-module   (also waits for source-discovery)
              └── solution-architect   (stops for a named person)
                    ├── database-architect
                    ├── backend-developer
                    ├── frontend-developer
                    ├── api-integration
                    ├── workflow-developer
                    └── documentation
                          └── platform.project-generator
                                ├── qa-testing
                                └── security-review
                                      └── devops
```

`platform.project-generator` is a system step. It is not one of the fifteen agents. It refuses to write files until the stored blueprint is approved.

DevOps has an empty tool list. It records that nothing was deployed.

Batches may contain two tasks whose ownership prefixes do not overlap. The orchestrator runs a batch one task at a time because SQLite has one writer.
