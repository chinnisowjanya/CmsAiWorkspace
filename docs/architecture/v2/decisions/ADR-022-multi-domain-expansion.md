# ADR-022 — Multi-domain expansion (Banking, Healthcare, ERP)

## Status

Accepted — 17 December 2026.

## Context

Phases 1–8 established Universal Core, domain-pack and technology-pack registries, knowledge isolation, discovery confirmation, architecture planning, and a generic .NET scaffold generator. Production domain content was still limited to `eodb`. The factory needed to prove that additional business domains can be recognized and managed independently without inheriting EODB rules or creating separate orchestration hosts.

## Decision

1. Introduce three **draft** domain packs under `domains/{banking,healthcare,erp}/` in the same phase, each with identity, glossary, entity/process/rule/capability/integration catalogues, classification guidance, discovery signals, and technology-compatibility declarations.
2. Keep all three packs on the existing Universal Core: one pack registry, one discovery service, one knowledge pipeline, one architecture planner, one AgentRuntime.
3. Extend `DomainPackLoader` so non-`eodb` packs load through `GenericDomainPack` rather than inventing domain-specific hosts or `if (domain == …)` branches in Core.
4. Expand `DomainSignalCatalog` with distinctive strong/weak phrases for banking, healthcare, and ERP. Preserve EODB signals. Do not let generic words alone decide a domain.
5. Seed domain knowledge from pack catalogues with provenance (`curated` / `illustrative` / `unresolved`). Isolation continues to filter by domain pack id/version and knowledge class.
6. Declare catalogue capabilities and `modular-monolith-scaffold` as **unimplemented** on the three packs. Do not enable business generation from catalogue declarations. Do not mark clinical, financial, or loan behavior implemented.
7. Keep technology pack `dotnet` `1.0.0` as the only technology pack. `AllowedDomainIds` remains `eodb` for investor capabilities; scaffold admission remains domain-slice gated.
8. Represent mixed-domain documents as `Ambiguous` with alternatives. Do not force a single domain. Do not fall back to EODB for unsupported or mixed evidence. Single-domain confirmation remains the project confirmation model; multi-domain projects are a documented limitation, not an unsafe shortcut.

## Consequences

- Banking, healthcare, and ERP are discoverable and confirmable independently of EODB.
- Architecture blueprints for those domains carry domain context without EODB SQL or investor generation.
- Unsupported generation capabilities remain visible and blocked.
- Agents continue to use task permissions; confirmed domain identity is not agent-switchable.
- Future cross-domain applications require an explicit product decision; Phase 9 does not invent one.

## Trade-offs

| Choice | Trade-off |
|---|---|
| Three packs together | Proves shared Core faster; larger single increment |
| Draft maturity | Honest about unverified catalogue content; cannot claim production readiness |
| Ambiguous for mixed domains | Safe; blocks premature generation; no multi-domain project model yet |
| No new generators | Avoids fake success; business packs stay knowledge/discovery focused |

## Deviations

- Supersedes Implementation Status claims that banking/healthcare/ERP packs and Phase 9 were not started.
- Does not change ADR-021 scaffold admission: production packs still must declare an implemented scaffold slice before generation may proceed.
