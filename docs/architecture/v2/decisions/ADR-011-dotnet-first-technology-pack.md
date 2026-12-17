# ADR-011 — dotnet is the only pilot technology pack

Status: **approved, not implemented** as a pack registry. Phase 1 only admits or refuses the investor slice before `ProjectGenerator` runs. See [ADR-014](ADR-014-phase-1-domain-pack-foundation.md).
Date: 16 December 2026.

## Current decision

`SolutionBlueprint.TargetFramework` defaults to `net10.0`. `ProjectGenerator` writes that target, SQLite, Razor Pages, and the investor slice. There is no pack manifest and no other generator.

## New requirement or limitation

Technology choice must be data, so a later stack can be added without editing the orchestrator. The repository has no Java, Python, Angular, or React templates. Selecting those names must not silently emit a .NET investor application.

## Proposed alternative

Add technology pack `dotnet` version `1.0.0`, maturity `pilot`, slice `investor-application` implemented by `ProjectGenerator`. Other pack ids are `specified-not-implemented` and are not registered until a manifest exists. `GenerateAsync` throws before creating a directory when the pack or slice is missing, or when the investor slice is requested for a domain other than `eodb`.

The default pack for a new universal project is `dotnet` only as a recorded assumption when the user did not choose. If the requirements name an unimplemented stack, the planner records the constraint and does not substitute `dotnet` without a human choice on the architecture approval.

## Technical justification

The only generator that has passed `dotnet test` inside the factory test is the investor solution. Wrapping it is honest. Inventing four stacks in empty folders would look like support the code does not have.

## Cost and complexity

Small for the manifest and the guard. Large for any real second stack, which this ADR defers.

## Migration impact

Pilot output path `{StateCode}-EODB` and `Pilot.Eodb.sln` stay. No generated project is overwritten.

## Timing

Required before Phase 6. Implementation of other stacks is deferred until a reviewed need exists.
