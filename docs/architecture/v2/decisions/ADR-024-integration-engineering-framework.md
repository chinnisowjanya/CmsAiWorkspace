# ADR-024 — Integration Engineering Framework

## Status

Accepted — 17 December 2026.

## Context

Phases 8–10 delivered scaffold generation, multi-domain packs, and advanced AI engineering. Generated applications still lacked a universal way to discover, plan, generate, and validate integrations with external systems without hardcoding EODB-specific adapters into Universal Core.

## Decision

1. Add an **Integration Engineering Framework** as additive services (`IIntegrationCapabilityRegistry`, `IIntegrationRequirementDiscoverer`, `IIntegrationPlanner`, `IIntegrationGenerator`, `IIntegrationValidator`) compiled into `EodbFactory.Application`, not a second runtime.
2. Keep integration capabilities domain-neutral. Domain packs supply semantics; technology packs declare which generation components are Implemented/Planned/Unimplemented.
3. Discover integration requirements from existing requirement rows without inventing endpoints, fields, WSDL operations, or credentials. Missing contracts produce unresolved questions and block executable generation.
4. Extend `ArchitectureBlueprint` with `Integrations` boundaries planned from discovered requirements.
5. Implement only generation that can be tested without live external systems:
   - REST HTTP client (`IntegrationGenerator`)
   - OAuth2 client-credentials **configuration** (secret references only)
   - Webhook receiver with signature-verification abstraction
6. Mark SOAP, messaging providers, external DB adapters, and file exchange as Unimplemented or Planned until real generators exist.
7. Keep the eleven-stage core `ValidationReporter` unchanged; add a separate `IntegrationValidationReport` with nine integration stages.
8. Persist discovered integration requirements via migration **008**. Do not auto-call external URLs. Do not embed secrets.

## Consequences

- EODB, Banking, Healthcare, and ERP reuse the same framework.
- Generated integration code is not proof of live connectivity.
- Technology pack loader recognizes `IntegrationGenerator` as a known implementation component.

## Alternatives considered

| Alternative | Why not |
|---|---|
| Hardcode EODB department adapters in Core | Violates domain independence |
| Auto-call discovered URLs in tests | SSRF / credential risk |
| Claim SOAP implemented without WSDL generator | Dishonest capability status |
| Expand the eleven validation stages in place | Would break Phase 7/8 stage-count contracts; additive report preferred |

## Trade-offs

- Separate integration validation report requires consumers to query both reports.
- REST generation writes into an existing destination tree; it does not replace investor/scaffold generators.
