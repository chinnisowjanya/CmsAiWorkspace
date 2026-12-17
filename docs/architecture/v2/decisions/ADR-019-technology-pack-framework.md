# ADR-019 — Technology pack framework and capability registry

Status: **accepted**.
Date: 17 December 2026.
Related: ADR-006, ADR-011, ADR-014, ADR-018.

## Context

Phase 5 added knowledge classes and context assembly. Technology knowledge could be stored by id, but there was no technology-pack registry. `InvestorGenerationAdmission` admitted only `eodb` + `dotnet` + `investor-application` as string checks. ADR-011 specified a `dotnet` pack manifest that did not exist yet.

## Decision

Technology packs are separate from domain packs. Domain packs hold business rules and modules. Technology packs hold runtimes, frameworks, databases, architecture patterns, and generation capabilities. Universal core stays technology-independent except for orchestration and admission against registry facts.

The registry is in-process, loaded from `technology-packs/*/pack.json`, registered in the existing `Program.cs` host. There is no second AgentRuntime and no technology-pack microservice.

Capability status values are `Implemented`, `Planned`, `Unimplemented`, and `Deprecated`. Maturity values are `Draft`, `Pilot`, `Established`, and `Deprecated`. Maturity is not proof that every capability is implemented. An `Implemented` capability must name a known implementation component. For this phase the only allowed component is `ProjectGenerator`, and the only implemented capability is `investor-application`.

`ITechnologyCompatibilityService` evaluates confirmed domain identity, technology pack identity, and requested capability. Outcomes are `Compatible`, `Incompatible`, `Unsupported`, and `RequiresConfirmation`. Missing domain does not become `eodb`. Unknown technology does not become `dotnet`. A planned or unimplemented capability cannot set `GenerationMayProceed`. Compatible still requires the existing `solution-architect` human approval before files are written.

`ProjectGenerator` output is unchanged. Generation still goes through `InvestorGenerationAdmission` and the existing generator. The pack registers that fact; it does not duplicate generator logic and does not expose `GenerateAsync` on `ITechnologyPack` in this phase.

Java, Python, Angular, React, and other packs are not registered. Their ids resolve to unavailable. No universal workflow and no second domain pack are introduced.

## Deviations from prior documents

1. **Maturity vocabulary.** [05-TECHNOLOGY-PACK-ARCHITECTURE.md](../05-TECHNOLOGY-PACK-ARCHITECTURE.md) used `supported` and `specified-not-implemented`. Phase 6 uses `Draft` / `Pilot` / `Established` / `Deprecated` for pack maturity and separate capability statuses for implementation honesty.
2. **No `GenerateAsync` on the pack interface yet.** The API contract document proposed pack-owned generation. Phase 6 keeps generation in `ProjectGenerator` and only registers the capability.
3. **Technology knowledge registration now requires a registered pack version.** Phase 5 allowed free-form technology ids. Registration now mirrors domain knowledge: unknown technology packs are rejected. Search of already-stored rows is unchanged.
4. **Pilot context defaults technology to `dotnet` `1.0.0` when `UsePilotEodbScope` is true**, matching the pilot domain default. Public context assembly still requires an explicit technology id.

## Consequences

Solution architect output can inspect registry technology metadata and compatibility without generating a project. Unsupported combinations return structured rejection. ADR-011 moves from "approved, not implemented" as a pack registry to implemented for the `dotnet` `1.0.0` pilot pack only.
