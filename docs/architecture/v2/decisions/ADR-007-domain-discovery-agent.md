# ADR-007 — Domain-discovery agent

Status: **implemented**, with the deviations in [ADR-017](ADR-017-domain-discovery.md). The pilot workflow still does not include this agent. Phase 1 stored the threshold and margin as configuration only.
Date: 16 December 2026.
Supersedes: none. It changes a loader invariant, not ADR-001.

## Current decision

`agents.json` has 15 specialists. `AgentCatalogLoader` throws otherwise. `AgentRuntime.HealthCheckAsync` and `AgentCatalogHealthCheck` require 15 unique ids. `domain-intelligence` returns EODB modules that the requirement pipeline already matched. There is no domain selection step.

## New requirement or limitation

The factory must detect a domain, show evidence and alternatives, and wait when the result is uncertain or no pack exists. Folding that wait into `domain-intelligence` hides a gate inside an agent that today assumes EODB.

## Proposed alternative

Add one specialist, `domain-discovery`, with output `detection` and dynamic `RequiresApproval` when confirmation is required. Keep the other 15 roles, with revised contracts. Keep `platform.project-generator` as a system step. Health becomes: the file loads, ids are unique, and each id has a handler.

The pilot workflow does not include the new agent, so its step list stays stable. The health test `Health_lists_the_agent_catalog_and_search_returns_catalogue_provenance` must change in the same commit that adds the definition, because `/api/agents` will return 16 rows.

## Technical justification

One extra definition matches the existing runtime. A second process or a set of industry microservices does not. Document extraction stays a service, so the catalog does not also grow a document agent.

## Cost and complexity

Small catalog change, medium workflow change. One new handler. One test update. Tool `detect_domain` is new.

## Migration impact

`requirement-to-project` unchanged. `universal-document-to-project` places discovery after extraction and before the business analyst.

## Timing

Required before Phase 4. Can wait until Phases 1 to 3 have seams. Not implemented now.
