-- Additive columns for universal kind and domain classification.
-- Existing rows keep NULL. NULL is not a kind and not an EODB module.
-- SQLite (default):

ALTER TABLE "Requirements" ADD COLUMN "UniversalKind" TEXT NULL;
ALTER TABLE "Requirements" ADD COLUMN "DomainPackId" TEXT NULL;
ALTER TABLE "Requirements" ADD COLUMN "DomainPackVersion" TEXT NULL;
ALTER TABLE "Requirements" ADD COLUMN "DomainLabel" TEXT NULL;

-- PostgreSQL equivalent, when ConnectionStrings:Factory contains Host=:
-- ALTER TABLE "Requirements" ADD COLUMN IF NOT EXISTS "UniversalKind" text NULL;
-- Repeat IF NOT EXISTS for DomainPackId, DomainPackVersion, and DomainLabel.
-- This script does not change knowledge_chunks and does not delete rows.
