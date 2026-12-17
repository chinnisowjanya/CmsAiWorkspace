-- Patch 007 — AI engineering review findings and correction attempts (Phase 10).
-- Runtime application: EodbFactory.Infrastructure.AiEngineeringSchema.ApplyAsync

CREATE TABLE IF NOT EXISTS "ReviewFindings" (
  "Id" uuid NOT NULL PRIMARY KEY,
  "ProjectId" uuid NOT NULL,
  "RunId" uuid NOT NULL,
  "TaskId" uuid NULL,
  "Severity" text NOT NULL,
  "Category" text NOT NULL,
  "RelativePath" text NOT NULL,
  "Symbol" text NULL,
  "StartLine" integer NULL,
  "EndLine" integer NULL,
  "Summary" text NOT NULL,
  "Detail" text NOT NULL,
  "Status" text NOT NULL,
  "CorrelationId" text NOT NULL,
  "CreatedAt" timestamptz NOT NULL
);

CREATE TABLE IF NOT EXISTS "CorrectionAttempts" (
  "Id" uuid NOT NULL PRIMARY KEY,
  "ProjectId" uuid NOT NULL,
  "RunId" uuid NOT NULL,
  "FindingId" uuid NULL,
  "ProposalId" uuid NOT NULL,
  "AttemptNumber" integer NOT NULL,
  "Actor" text NOT NULL,
  "Detail" text NOT NULL,
  "Outcome" text NOT NULL,
  "CorrelationId" text NOT NULL,
  "At" timestamptz NOT NULL
);
