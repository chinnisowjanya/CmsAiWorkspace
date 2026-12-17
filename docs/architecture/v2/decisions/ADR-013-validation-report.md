# ADR-013 — Validation report

Status: **approved, not implemented**. There is no `ValidationResult` table or stage report. See [ADR-014](ADR-014-phase-1-domain-pack-foundation.md).
Date: 16 December 2026.

## Current decision

Checks exist as separate mechanisms: empty extraction throws, `SqlSafety` rejects non-create SQL, `SecretScan` fails the security task, the factory test runs `dotnet test` on the generated solution, and MCP can run `dotnet build` and `dotnet test` inside the generated root. The QA agent lists test case ids and does not run them. There is no stored stage status. The pilot README states the implemented slice and says the solution does not reference the six source products. Nothing in the generator says the application is production-ready. The DevOps agent states that no deployment was performed.

## New requirement or limitation

The factory must report eleven stages as `Passed`, `Failed`, `Skipped`, or `Unimplemented`. A generated tree must not be described as production-ready. Non-EODB runs must not look successful at generation when the only generator is the investor slice.

## Proposed alternative

Add `ValidationResult` rows written by `IValidationReporter`. Map today's checks onto stages 1, 3, 6, 8, 10, and 11 as far as they actually run. Mark code quality, integration tests, and dependency audit `Unimplemented`. Skip build when test already compiled the solution. For a domain other than `eodb`, do not call the investor generator. Those generation stages are `Unimplemented` until a scaffold slice exists.

Acceptance of the report is a human gate on the universal workflow. Acceptance with `Failed` rows is rejected. Acceptance with `Skipped` or `Unimplemented` rows requires the comment to acknowledge them. The generated README continues to name the implemented slice and must not add a production-ready line.

The forbidden-name scan for TG-iPASS, Nivesh Mitra, Meghalaya, TTAP, and TG Industries runs for every generated tree, not only EODB.

## Technical justification

The pilot already distinguishes "named on the blueprint" from "source was written". A status enum makes that distinction queryable for other domains. Adding the enum does not require a new quality platform.

## Cost and complexity

Medium. The reporter must not call `dotnet` outside the generated root. The QA agent's current output remains a list of ids. The reporter owns process execution.

## Migration impact

Pilot runs can write the report without an extra wait. The universal workflow waits on `platform.acceptance`. Historical runs have no rows, which means the report was not produced, not that they passed.

## Timing

Required before Phase 7 and Phase 8 scenario tests. Not required to wrap the EODB pack.
