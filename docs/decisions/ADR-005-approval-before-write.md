# ADR-005 — A named person approves a blueprint before files are written

Status: accepted  
Date: 11 December 2026

## Decision

The solution-architect task stops in `WaitingForApproval`. Completing it requires an approver name. Only then does `platform.project-generator` write under `generated-projects`. The DevOps agent does not receive a deploy tool.

## Why

The generator writes a compilable application. That should happen only after a person has seen the module list, the gaps, and the provenance. Government deployment is out of scope for an agent.

## Consequences

Analysis can be repeated. Generation of an existing output folder fails instead of overwriting. Approval is stored in the factory database.
