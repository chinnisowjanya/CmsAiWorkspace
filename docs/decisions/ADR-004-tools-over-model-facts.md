# ADR-004 — Tools establish facts, models narrate

Status: accepted  
Date: 11 December 2026

## Decision

Requirement extraction, classification, source hits, SQL, and generated code come from deterministic services. `IAIModelProvider` may attach a narrative. The default provider is `Mock`. External calls do not receive source text unless `AI:AllowExternalSourceTransmission` is true.

## Why

The source trees contain credentials. Procedure bodies for TG-iPASS and Nivesh Mitra are not in Git, so a model asked to "show the implementation" would otherwise invent one. Cursor is not an API for this process.

## Consequences

The mock provider is enough to test orchestration. An external provider without a key fails the model call rather than silently inventing an answer, unless `AI:AllowMockFallback` is set.
