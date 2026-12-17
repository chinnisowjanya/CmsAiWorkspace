# ADR-008 — Project configuration

Status: **approved, not implemented**. Phase 1 does not add project mode columns or migrate the database. See [ADR-014](ADR-014-phase-1-domain-pack-foundation.md).
Date: 16 December 2026.

## Current decision

`FactoryProject` stores `Name`, `StateCode`, `StateName`, and `Status`. `ProjectsController.Create` rejects a missing state code or state name. The output folder is `{StateCode}-EODB`. There is no mode, domain, or technology field.

## New requirement or limitation

A project must record operating mode, domain pack, technology pack, and an optional jurisdiction. A hospital project has no state code. The pilot still has one.

## Proposed alternative

Add `ProjectConfiguration` for mode, domain id, pack version, technology pack id and version, slice id, and optional jurisdiction. Keep `StateCode` and `StateName` on `FactoryProject` for the pilot. When the create body omits `mode`, require state code as today and set mode to the pilot's implicit documents-plus-catalogue behaviour. When `mode` is present, jurisdiction is optional and state code may be empty.

`TenantId` defaults to `local` on the project. No second tenant is loaded.

## Technical justification

Putting domain and stack on the project row makes pack selection explicit. Encoding them as more state codes would extend the EODB assumption.

## Cost and complexity

Small schema addition. One API compatibility rule: old clients keep working.

## Migration impact

Existing rows get configuration domain `eodb`, technology `dotnet`, slice `investor-application`, mode equivalent to the pilot. SQLite files created by `EnsureCreated` will not gain columns automatically. Local databases are reset or altered when this ADR is implemented. No shared government database is involved.

## Timing

Required before Phase 4. The column can be added in Phase 1 if that is easier, without changing create-project validation until Phase 4.
