# ADR-023 — Advanced AI engineering (collaboration, review, bounded correction)

## Status

Accepted — 17 December 2026.

## Context

Phases 1–9 delivered Universal Core, packs, discovery, knowledge isolation, technology admission, universal workflow, scaffold generation, and multi-domain draft packs. Generation still needed stronger specialist collaboration, structured handoffs, code review, and failure-driven correction without creating a second factory or unrestricted autonomous coding agents.

## Decision

1. Keep the existing **16 specialist agents** and map engineering responsibilities onto them. Add only **platform system steps** (`platform.code-review`, `platform.build-validate`, `platform.self-correction`) on the universal workflow. Do not grow the JSON agent catalog.
2. Introduce mandatory **structured agent contracts** (`AgentTaskContract` / `AgentTaskResult`) validated by `AgentContractValidator`. Natural-language model text is narrative only; malformed or mismatched results are rejected.
3. Implement `EngineeringCollaborationService` as a dependency graph over existing agent IDs with ownership prefixes, sequential/parallel batches, and failure blocking. Downstream tasks cannot consume unapproved architecture.
4. Produce a deterministic `GenerationPlan` from approved architecture + accepted requirements before generation. Plans are not write-authorized by AI confidence.
5. Separate **code review** (`CodeReviewService`) from **correction** (`SelfCorrectionEngine`). Reviewers cannot write files or self-approve corrections.
6. Bound self-correction to actual failure evidence, path jail, file/attempt limits, and explicit authorization. Do not remove tests to obtain a pass. Do not silently change architecture, domain, technology, or requirements.
7. Preserve human gates: domain, requirements, architecture, write, acceptance. Add `correction` as a distinct gate name for authorized remediation. Agents cannot approve their own output.
8. Provide `ModelRouter` as **routing metadata** over the existing `IAIModelProvider`. When Provider=Mock (default/tests), routing is not claimed as live multi-model switching.
9. Persist review findings and correction attempts via migration **007**. Do not persist prompts or secrets.

## Consequences

- Universal workflow gains post-generation engineering steps; `requirement-to-project` investor pilot remains unchanged.
- AI proposals remain proposals until schema validation, deterministic checks, and human approvals succeed.
- Multi-domain project composition is still not solved by Phase 10.

## Trade-offs

| Choice | Trade-off |
|---|---|
| Reuse 16 agents | Avoids agent sprawl; some roles share IDs |
| Platform correction without invented patches | Safe; automatic file healing requires authorized structured proposals |
| Mock routing metadata | Honest about test/default limits |
| Separate review vs correction | Extra step; prevents self-approving loops |

## Deviations

- Supersedes Implementation Status language that Phase 10 was not started.
- Does not replace ADR-021 generators or ADR-022 domain packs.
