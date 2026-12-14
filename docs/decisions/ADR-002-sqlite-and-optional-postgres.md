# ADR-002 — SQLite now, PostgreSQL when a host exists

Status: accepted  
Date: 11 December 2026

## Decision

Factory metadata, chunks, and embeddings are stored in SQLite. `infrastructure/docker-compose.yml` and `infrastructure/database/001_factory.sql` describe PostgreSQL 16 with the pgvector extension. If `ConnectionStrings:Factory` contains `Host=`, the API uses Npgsql.

## Why

`docker` and `psql` are not on the PATH. A platform that only starts under Docker would not be runnable in this environment. Embeddings are computed in-process so search does not wait for pgvector.

## Consequences

Cosine similarity runs in the application. That is acceptable for the file caps in the indexer. It will not be acceptable for an unfiltered index of every Web Forms page. The SQL script is the contract for a later database; it is not executed automatically.
