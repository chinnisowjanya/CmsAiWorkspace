-- Additive columns for requirement statement status.
-- The API applies the same change at startup because EnsureCreated does not alter an existing database.
-- Existing rows keep NULL status. NULL is not Explicit.
-- SQLite (default):

ALTER TABLE "Requirements" ADD COLUMN "StatementStatus" TEXT NULL;
ALTER TABLE "Requirements" ADD COLUMN "StatementRuleId" TEXT NULL;
ALTER TABLE "Requirements" ADD COLUMN "StatementBasis" TEXT NULL;
ALTER TABLE "Requirements" ADD COLUMN "StatementEvidence" TEXT NULL;
ALTER TABLE "Requirements" ADD COLUMN "ClarificationNeeded" TEXT NULL;
ALTER TABLE "Requirements" ADD COLUMN "EvidenceRequirementKey" TEXT NULL;
ALTER TABLE "Requirements" ADD COLUMN "StatementReview" TEXT NULL;
ALTER TABLE "Requirements" ADD COLUMN "StatementReviewNote" TEXT NULL;

-- PostgreSQL equivalent, when ConnectionStrings:Factory contains Host=:
-- ALTER TABLE "Requirements" ADD COLUMN IF NOT EXISTS "StatementStatus" text NULL;
-- Repeat IF NOT EXISTS for each column above.
-- This script does not change knowledge_chunks and does not delete rows.
