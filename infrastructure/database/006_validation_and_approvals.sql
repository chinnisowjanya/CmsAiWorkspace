-- Additive validation results table and approval/run/blueprint columns.
-- The API applies the same change at startup because EnsureCreated does not alter an existing database.
-- Existing approvals keep NULL gate/decision. NULL decision is treated as Approved for historical rows.
-- SQLite (default):

CREATE TABLE IF NOT EXISTS "ValidationResults" (
  "Id" TEXT NOT NULL PRIMARY KEY,
  "ProjectId" TEXT NOT NULL,
  "RunId" TEXT NOT NULL,
  "StageNumber" INTEGER NOT NULL,
  "StageName" TEXT NOT NULL,
  "Status" TEXT NOT NULL,
  "Detail" TEXT NOT NULL,
  "CreatedAt" TEXT NOT NULL
);

ALTER TABLE "Approvals" ADD COLUMN "Gate" TEXT NULL;
ALTER TABLE "Approvals" ADD COLUMN "ArtifactVersion" TEXT NULL;
ALTER TABLE "Approvals" ADD COLUMN "Decision" TEXT NULL;

ALTER TABLE "Runs" ADD COLUMN "WriteApproved" INTEGER NOT NULL DEFAULT 0;
ALTER TABLE "Runs" ADD COLUMN "RequirementSetVersion" INTEGER NULL;
ALTER TABLE "Runs" ADD COLUMN "ValidationReportVersion" INTEGER NULL;
ALTER TABLE "Runs" ADD COLUMN "ValidationAccepted" INTEGER NOT NULL DEFAULT 0;

ALTER TABLE "Blueprints" ADD COLUMN "Version" INTEGER NOT NULL DEFAULT 1;
ALTER TABLE "Blueprints" ADD COLUMN "DocumentKind" TEXT NULL;

-- PostgreSQL equivalent, when ConnectionStrings:Factory contains Host=:
-- CREATE TABLE IF NOT EXISTS "ValidationResults" (... uuid / timestamptz ...);
-- ALTER TABLE "Approvals" ADD COLUMN IF NOT EXISTS "Gate" text NULL;
-- Repeat IF NOT EXISTS for each additive column above.
-- This script does not delete requirements, chunks, discovery rows, or approvals.
