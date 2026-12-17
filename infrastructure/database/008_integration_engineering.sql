-- Patch 008 — Integration requirement persistence (Phase 11).
-- Runtime application: EodbFactory.Infrastructure.IntegrationEngineeringSchema.ApplyAsync

CREATE TABLE IF NOT EXISTS "IntegrationRequirements" (
  "Id" uuid NOT NULL PRIMARY KEY,
  "ProjectId" uuid NOT NULL,
  "RequirementId" text NOT NULL,
  "PayloadJson" text NOT NULL,
  "StatementStatus" text NOT NULL,
  "GenerationEligible" boolean NOT NULL DEFAULT false,
  "CreatedAt" timestamptz NOT NULL,
  "UpdatedAt" timestamptz NOT NULL
);
