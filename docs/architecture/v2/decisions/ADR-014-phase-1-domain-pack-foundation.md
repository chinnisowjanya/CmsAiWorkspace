# ADR-014 — Phase 1 domain-pack foundation

Status: **accepted**.
Date: 16 December 2026.
Related: ADR-006. ADR-007 through ADR-013 stay approved and are not implemented by this record.

## Current decision

ADR-001 through ADR-005 stay in force. The host is one .NET 10 process. `requirement-to-project` is the only workflow. `ProjectGenerator` writes the investor-application slice. The module catalogue is `knowledge-base/eodb-module-catalog.json`.

## What Phase 1 implemented

- `IDomainPack`, `IDomainPackRegistry`, and the manifest types in `EodbFactory.Domain`.
- `DomainPackLoader` and `EodbDomainPack`, compiled into the existing application assembly.
- `domains/eodb/pack.json` version `1.0.0`, maturity `established`, pointing at the existing catalogue, domain notes, investigation reports, and source manifest.
- Startup loads that directory and refuses to boot if `eodb` `1.0.0` is missing or its catalogue path disagrees with `Factory:ModuleCatalogPath`.
- `InvestorGenerationAdmission` admits only domain `eodb`, technology id `dotnet`, and slice `investor-application`. `AgentRuntime` and `McpHost` call it before `IProjectGenerator`. Other combinations return `Unimplemented` and do not call the generator.
- `DomainDiscovery:ConfirmationThreshold` default `0.75` and `DomainDiscovery:AlternativeMargin` default `0.10`, validated at startup. No detector reads them.

## Deviations from the v2 text

1. **No catalogue fallback.** [04-DOMAIN-PACK-ARCHITECTURE.md](../04-DOMAIN-PACK-ARCHITECTURE.md) allowed `Find("eodb")` to read the catalogue file when `pack.json` was missing. Phase 1 does not. A missing or malformed manifest fails the load. `Find("healthcare")` returns null and does not return the EODB pack.
2. **Only `eodb` can be loaded.** A manifest whose id is not `eodb` fails the load with an explicit "not implemented" error. Multiple versions of `eodb` are allowed. A duplicate is the same id and the same `major.minor.patch`, not the id alone. That is what version resolution requires.
3. **No domain discovery agent.** The thresholds are configuration only. `agents.json` still has 15 definitions. `universal-document-to-project` is not registered.
4. **No database migration.** Packs are files. `FactoryDbContext` is unchanged.
5. **No technology-pack registry and no change to `ProjectGenerator`.** Admission is a gate in front of the existing generator. Java, Python, Angular, and React are refused as `Unimplemented`. They are not registered packs.
6. **Classifier split is not in the requirement record.** `EodbDomainPack.Classify` calls `RequirementPipeline.Classify`. The pilot still stores one `Classification` string. Statement status fields from ADR-012 are not on `RequirementRecord`.
7. **No validation stage report.** ADR-013 remains unimplemented. The pack's validation rules are data on the manifest. They are not a new execution engine.
8. **Unsupported domains do not get a generated blueprint in this phase.** There is no universal workflow to stop at an approved healthcare blueprint. The admission result is `Unimplemented`, and no files are written. Building that blueprint path is later work.

## Consequences

The investor pilot is unchanged in outcome: one approval, then `{StateCode}-EODB`. A caller that passes another domain id to `InvestorGenerationAdmission` does not reach `ProjectGenerator`. The next phase should not start until a person asks for it. The next planned increment is still the requirement-statement split and, separately, domain discovery on a new workflow, not a rewrite of the pilot.
