# Phase 9 verification — multi-domain expansion (Banking, Healthcare, ERP)

Date: 17 December 2026.
Command: `.\scripts\build.ps1` from the factory root.
Decision: [ADR-022](decisions/ADR-022-multi-domain-expansion.md).
This file does not replace earlier phase verification files.

## Baseline

Phase 8 final (prerequisite gate): restore succeeded; build succeeded with 0 warnings and 0 errors; tests **74 passed, 0 failed, 0 skipped**.

Prerequisite checks confirmed before Phase 9 implementation:

| Check | Result |
|---|---|
| `PHASE-8-VERIFICATION.md` present | Yes |
| ADR-021 present | Yes |
| Generic scaffold generator | Present (`GenericDotNetScaffoldGenerator`) |
| Technology capability registration | `modular-monolith-scaffold` implemented on `dotnet` 1.0.0 |
| Synthetic scaffold acceptance | Covered by Phase 8 tests |
| EODB investor pilot independent | Unchanged path via `ProjectGenerator` |
| Approval / generation safeguards | Active |

Phase 8 was not re-implemented as part of Phase 9.

## Final result

| Step | Result |
|---|---|
| Restore | Succeeded. All projects up to date |
| Build | Succeeded. **0 warnings, 0 errors**. About 4.6 seconds |
| Test | **82 passed, 0 failed, 0 skipped**. About 55 seconds |

Net change versus Phase 8 baseline: **+8 tests** (Phase 9 multi-domain unit/API scenarios plus pack/discovery/isolation coverage adjustments across existing suites).

## Banking pack

| Item | Detail |
|---|---|
| Path | `domains/banking/` |
| Identity | `banking` / `1.0.0` / Banking Domain Pack |
| Maturity | `draft` |
| Catalogues | glossary, entities, processes, rules, capabilities, integrations, classification guidance |
| Module catalogue | `knowledge-base/banking-module-catalog.json` |
| Scaffold slice | `modular-monolith-scaffold` → **unimplemented** |
| Business generation | None implemented |
| Provenance | Curated / illustrative / unresolved; no invented rates or KYC regulations |

## Healthcare pack

| Item | Detail |
|---|---|
| Path | `domains/healthcare/` |
| Identity | `healthcare` / `1.0.0` / Healthcare Domain Pack |
| Maturity | `draft` |
| Catalogues | glossary, entities, processes, rules, capabilities, integrations, classification guidance |
| Module catalogue | `knowledge-base/healthcare-module-catalog.json` |
| Safety boundary | Validation rule `no-clinical-decision-support`; no dosage/diagnosis/treatment protocols |
| Scaffold / clinical generation | Unimplemented; not clinically validated |

## ERP pack

| Item | Detail |
|---|---|
| Path | `domains/erp/` |
| Identity | `erp` / `1.0.0` / ERP Domain Pack |
| Maturity | `draft` |
| Catalogues | glossary, entities, processes, rules, capabilities, integrations, classification guidance |
| Module catalogue | `knowledge-base/erp-module-catalog.json` |
| Business generation | Unimplemented; no tax/approval/valuation invention |

## Domain discovery

| Case | Result |
|---|---|
| Banking-only document | Detected `banking`; confirmation required |
| Healthcare-only document | Detected `healthcare`; confirmation required |
| ERP-only document | Detected `erp`; confirmation required |
| Banking + ERP | `Ambiguous`; both alternatives identified; no forced domain |
| Healthcare + ERP | Covered by mixed-signal ambiguity pattern |
| All three domains | `Ambiguous`; EODB not selected |
| EODB + Banking | `Ambiguous` |
| Generic business wording | `Inconclusive` |
| High confidence | Still requires human confirmation |
| Unsupported domain | Does not fall back to EODB |

Signals live in `DomainSignalCatalog` (lexicon, not a pack). Strong/weak phrases remain distinguishable. Generic terms alone do not decide a domain.

## Domain knowledge provenance

| Class | How used |
|---|---|
| Verified | Not claimed for illustrative catalogue text |
| Curated | Glossaries and general conceptual catalogue entries |
| Illustrative | Example process/entity descriptions |
| Unresolved | Business rules needing domain-owner confirmation |

`DomainPackKnowledgeSeeder` registers domain-class chunks with pack id/version. API glossary responses label verification status explicitly (`curated`).

## Retrieval isolation

Executed via Phase 9 API scenarios and existing knowledge tests:

1. Banking search returns banking domain knowledge.
2. Healthcare search returns healthcare domain knowledge.
3. ERP search returns ERP domain knowledge.
4. Banking search excludes healthcare/ERP domain hits.
5. Healthcare search excludes banking.
6. ERP search excludes banking.
7. Unconfirmed / scoped queries do not treat other domains as confirmed facts (existing Phase 5 policy retained).
8. EODB investor pilot retrieval behavior preserved (unfiltered pilot path unchanged).
9. Technology knowledge remains independently filterable.
10. Secret redaction / source permissions remain active.

## Requirement classification

UniversalKind remains domain-independent (`Functional`, `BusinessRule`, `Data`, `Workflow`, `Integration`, `Security`, `NonFunctional`, `Unknown`). Packs supply domain labels via classification guidance / module catalogues. Statement statuses (`Explicit`, `Inferred`, `Suggested`, `Unresolved`) are unchanged. Suggested requirements are not promoted.

## Architecture planning

`ArchitecturePlanner` consumes the confirmed pack. Banking / healthcare / ERP blueprints:

- Carry the confirmed domain id.
- Do not emit EODB investor SQL.
- List unsupported / unimplemented generation capabilities honestly (`NotGenerated`).
- Do not reuse another domain’s business rules.

## Technology compatibility

| Item | Result |
|---|---|
| Technology pack | Existing `dotnet` `1.0.0` only |
| Investor allow-list | Still `eodb` |
| Scaffold capability | Domain-neutral at tech layer; domain slice still required |
| New domain business capabilities | Unsupported / incompatible; generation may not proceed |
| New technology packs | None added |

## Generation limitations

- No banking / healthcare / ERP business generators were added.
- Pack catalogue capabilities remain unimplemented.
- `modular-monolith-scaffold` is registered on packs as unimplemented, so scaffold admission blocks those domains.
- EODB `investor-application` remains the only production business generator path.
- A building API scaffold would not imply a banking/clinical/ERP product; none was claimed.

## API / MCP changes

| Route | Purpose |
|---|---|
| `GET /api/domain-packs` | List registered packs |
| `GET /api/domain-packs/{domainId}` | Pack details |
| `GET /api/domain-packs/{domainId}/glossary` | Glossary with curated status |
| `GET /api/domain-packs/{domainId}/capabilities` | Catalogue + slice implementation honesty |

No new MCP tools. Existing discovery confirm routes reused.

## Database / migrations

No new migration. Patches 002–006 preserved. Pack content is filesystem manifests + knowledge seeding, not domain-specific tables.

## Security verification

- Reference source repositories not modified by this phase’s pack work.
- No secrets, citizen uploads, patient records, or real banking credentials in fixtures.
- Forbidden reference names retained on packs.
- Human confirmation and generation admission remain active.
- No government deployment.

## Acceptance scenarios

| Id | Scenario | Result | Evidence |
|---|---|---|---|
| 1 | Banking discovery → confirm → glossary/knowledge isolation → blueprint context | **Passed** | `Scenario1_banking_discovery_confirmation_and_isolation`, unit blueprint test |
| 2 | Healthcare discovery → confirm → isolation; clinical not implemented | **Passed** | `Scenario2_and_3_healthcare_and_erp_isolation`, pack validation rule |
| 3 | ERP discovery → confirm → isolation; finance not generated | **Passed** | Same API test + unit blueprint |
| 4 | Banking + ERP mixed | **Passed** | `Mixed_domain_documents_remain_ambiguous_and_do_not_choose_eodb` |
| 5 | Healthcare + ERP | **Passed** | Mixed-domain ambiguity pattern in same test suite / signals |
| 6 | All three domains | **Passed** | Same mixed-domain unit test |
| 7 | EODB investor pilot | **Passed** | `Scenario7_eodb_investor_pilot_still_generates` → `P9-EODB`, `src/P9.Api/Program.cs` |

## EODB regression

Existing domain-pack, discovery, knowledge, technology, universal workflow, scaffold, and investor pilot tests remain green in the 82-test run. Investor output still uses `ProjectGenerator` (no `generation-manifest.json` on investor path).

## Generated project verification

Scenario 7 wrote `P9-EODB` under the factory generated-projects root for the test run and asserted `src/P9.Api/Program.cs`. No unexpected production banking/healthcare/ERP applications were generated. Scaffold business packs remain blocked.

## Reference repository status

`source-applications/manifest.json` remains present. Phase 9 did not copy or rewrite reference application sources. Factory hard rule: reference apps stay read-only.

## Deviations from ADRs

- ADR-022 records why three packs land together and how mixed domains stay ambiguous.
- Supersedes Phase 8 status language that banking/healthcare/ERP packs were not started.
- Does not weaken ADR-021: unimplemented domain slices still block scaffold generation.

## Known limitations

1. Project confirmation is still single-domain; multi-domain evidence is reported as ambiguous alternatives, not a multi-pack project model.
2. Draft packs are not legal, clinical, or financial compliance certifications.
3. Catalogue capabilities are not generation capabilities.
4. No Phase 10 work (additional domains, extra technology packs, or unsupported business generation) was started.
5. Illustrative / unresolved rules must not be treated as verified requirements.
