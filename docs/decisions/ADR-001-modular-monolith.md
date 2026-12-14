# ADR-001 — .NET 10 modular monolith

Status: accepted  
Date: 11 December 2026

## Decision

The factory is one ASP.NET Core application on `net10.0`, split into Domain, intelligence libraries, an application assembly, infrastructure, and the HTTP host.

## Why

The SDK on this machine is 10.0.401. TG-iPASS module APIs are already `net10.0`. The factory's workload is a single user indexing local disks and generating a solution. Separate services would add process management without a deployment target. Docker is not installed here.

## Consequences

Cross-cutting code shares one process and one SQLite file. A later split is possible at the project boundaries already used for source, document, and knowledge engines. The host does not load .NET Framework 4.8 projects in-process.
