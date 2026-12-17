-- Additive columns for knowledge class and provenance.
-- The API applies the same change at startup because EnsureCreated does not alter an existing database.
-- Existing chunks keep NULL class. NULL is implementation evidence, not a document, domain, or technology row.
-- SQLite (default):

ALTER TABLE "Chunks" ADD COLUMN "KnowledgeClass" TEXT NULL;
ALTER TABLE "Chunks" ADD COLUMN "FactoryProjectId" TEXT NULL;
ALTER TABLE "Chunks" ADD COLUMN "DomainPackId" TEXT NULL;
ALTER TABLE "Chunks" ADD COLUMN "DomainPackVersion" TEXT NULL;
ALTER TABLE "Chunks" ADD COLUMN "TechnologyId" TEXT NULL;
ALTER TABLE "Chunks" ADD COLUMN "TechnologyVersion" TEXT NULL;
ALTER TABLE "Chunks" ADD COLUMN "SourceType" TEXT NULL;
ALTER TABLE "Chunks" ADD COLUMN "DocumentName" TEXT NULL;
ALTER TABLE "Chunks" ADD COLUMN "Locator" TEXT NULL;
ALTER TABLE "Chunks" ADD COLUMN "ContentHash" TEXT NULL;
ALTER TABLE "Chunks" ADD COLUMN "IndexedAt" TEXT NULL;
ALTER TABLE "Chunks" ADD COLUMN "RecordState" TEXT NULL;
ALTER TABLE "Chunks" ADD COLUMN "Sensitivity" TEXT NULL;
ALTER TABLE "Chunks" ADD COLUMN "RequirementKey" TEXT NULL;

-- PostgreSQL equivalent, when ConnectionStrings:Factory contains Host=:
-- ALTER TABLE "Chunks" ADD COLUMN IF NOT EXISTS "KnowledgeClass" text NULL;
-- Repeat IF NOT EXISTS for each column above.
-- This script does not delete chunks, requirements, or discovery rows.
