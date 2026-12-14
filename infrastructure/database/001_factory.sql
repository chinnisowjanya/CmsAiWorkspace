-- Factory metadata for a future PostgreSQL host.
-- The running API uses SQLite unless ConnectionStrings:Factory contains Host=.
-- Embeddings are stored as JSON by the application. The vector column is optional.

CREATE EXTENSION IF NOT EXISTS vector;

CREATE TABLE IF NOT EXISTS knowledge_chunks (
    id uuid PRIMARY KEY,
    project_key text NOT NULL,
    relative_path text NOT NULL,
    symbol text NULL,
    kind text NOT NULL,
    start_line integer NULL,
    end_line integer NULL,
    git_commit text NULL,
    body text NOT NULL,
    embedding_json jsonb NOT NULL DEFAULT '[]'::jsonb,
    embedding vector(64)
);

CREATE INDEX IF NOT EXISTS ix_knowledge_chunks_project ON knowledge_chunks (project_key);
