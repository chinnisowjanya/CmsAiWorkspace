# Knowledge architecture

Two stores:

- Catalogue JSON, loaded at startup. Used when the question names a module the discovery report already mapped.
- SQLite chunks written by the indexer. Each chunk has a 64-dimension local embedding (stable hash, not `string.GetHashCode`) and the redacted symbol text.

Search score is `0.6 * keyword overlap + 0.4 * cosine`, plus `0.35` when the query contains the symbol name. Hits below `0.15` are dropped. Catalogue hits are scaled by `0.55` so an indexed method outranks a note when both match.

PostgreSQL `vector(64)` is described in `infrastructure/database/001_factory.sql` and is not used by the default host.
