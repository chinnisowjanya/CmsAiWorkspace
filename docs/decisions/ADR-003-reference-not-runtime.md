# ADR-003 — Source applications are references, not dependencies

Status: accepted  
Date: 11 December 2026

## Decision

`source-applications/manifest.json` records absolute paths, branches, and commits. The factory reads those trees. Generated projects do not have `ProjectReference` or package references to them. The factory does not copy the trees into `source-applications/`.

## Why

The six products use incompatible runtimes and databases. TTAP also contains uploaded citizen files. Copying the trees would duplicate secrets and personal data.

## Consequences

Provenance is a path, symbol, line range, and commit. It is not a binary dependency. If a path in the manifest is missing, indexing that key fails and the rest of the factory still starts.
