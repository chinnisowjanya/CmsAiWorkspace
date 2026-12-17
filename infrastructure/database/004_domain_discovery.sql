-- Additive table for domain discovery and human confirmation.
-- Existing requirement rows are not updated and are not deleted.
-- SQLite (default):

CREATE TABLE IF NOT EXISTS "DomainDiscoveries" (
    "Id" TEXT NOT NULL CONSTRAINT "PK_DomainDiscoveries" PRIMARY KEY,
    "ProjectId" TEXT NOT NULL,
    "Sequence" INTEGER NOT NULL,
    "DetectedDomainId" TEXT NULL,
    "DetectedSubdomain" TEXT NULL,
    "Confidence" REAL NOT NULL,
    "AlternativesJson" TEXT NOT NULL,
    "EvidenceJson" TEXT NOT NULL,
    "CandidatePackId" TEXT NULL,
    "CandidatePackVersion" TEXT NULL,
    "PackMaturity" TEXT NULL,
    "SlicesJson" TEXT NOT NULL,
    "PackAvailability" TEXT NOT NULL,
    "DiscoveryStatus" TEXT NOT NULL,
    "ConfirmationStatus" TEXT NOT NULL,
    "ConfirmationActor" TEXT NULL,
    "ConfirmedAt" TEXT NULL,
    "ConfirmationNote" TEXT NULL,
    "ConfirmedDomainId" TEXT NULL,
    "ConfirmedPackId" TEXT NULL,
    "ConfirmedPackVersion" TEXT NULL,
    "ConfirmedPackMaturity" TEXT NULL,
    "ConfirmedSlicesJson" TEXT NOT NULL,
    "Reason" TEXT NOT NULL,
    "RankingExplanation" TEXT NOT NULL,
    "AssessmentFingerprint" TEXT NOT NULL,
    "Current" INTEGER NOT NULL,
    "CreatedAt" TEXT NOT NULL
);

-- PostgreSQL equivalent, when ConnectionStrings:Factory contains Host=:
-- CREATE TABLE IF NOT EXISTS "DomainDiscoveries" ( ... uuid / text / boolean / timestamptz ... );
-- This script does not change Requirements or knowledge_chunks and does not delete rows.
