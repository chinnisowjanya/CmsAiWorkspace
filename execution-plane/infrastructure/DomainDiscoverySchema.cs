using System.Data.Common;
using Microsoft.EntityFrameworkCore;

namespace EodbFactory.Infrastructure;

public static class DomainDiscoverySchema
{
    public const string PatchId = "004_domain_discovery";

    public const string SqliteCreateSql = """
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
        """;

    public const string PostgresCreateSql = """
        CREATE TABLE IF NOT EXISTS "DomainDiscoveries" (
            "Id" uuid NOT NULL,
            "ProjectId" uuid NOT NULL,
            "Sequence" integer NOT NULL,
            "DetectedDomainId" text NULL,
            "DetectedSubdomain" text NULL,
            "Confidence" double precision NOT NULL,
            "AlternativesJson" text NOT NULL,
            "EvidenceJson" text NOT NULL,
            "CandidatePackId" text NULL,
            "CandidatePackVersion" text NULL,
            "PackMaturity" text NULL,
            "SlicesJson" text NOT NULL,
            "PackAvailability" text NOT NULL,
            "DiscoveryStatus" text NOT NULL,
            "ConfirmationStatus" text NOT NULL,
            "ConfirmationActor" text NULL,
            "ConfirmedAt" timestamptz NULL,
            "ConfirmationNote" text NULL,
            "ConfirmedDomainId" text NULL,
            "ConfirmedPackId" text NULL,
            "ConfirmedPackVersion" text NULL,
            "ConfirmedPackMaturity" text NULL,
            "ConfirmedSlicesJson" text NOT NULL,
            "Reason" text NOT NULL,
            "RankingExplanation" text NOT NULL,
            "AssessmentFingerprint" text NOT NULL,
            "Current" boolean NOT NULL,
            "CreatedAt" timestamptz NOT NULL,
            CONSTRAINT "PK_DomainDiscoveries" PRIMARY KEY ("Id")
        );
        """;

    public static async Task ApplyAsync(FactoryDbContext database, CancellationToken cancellationToken)
    {
        var connection = database.Database.GetDbConnection();
        var openedHere = connection.State != System.Data.ConnectionState.Open;
        if (openedHere)
        {
            await connection.OpenAsync(cancellationToken);
        }

        try
        {
            var provider = database.Database.ProviderName ?? "";
            if (await TableExistsAsync(connection, provider, cancellationToken))
            {
                return;
            }

            await using var command = connection.CreateCommand();
            command.CommandText = provider.Contains("Npgsql", StringComparison.OrdinalIgnoreCase) ? PostgresCreateSql : SqliteCreateSql;
            await command.ExecuteNonQueryAsync(cancellationToken);
        }
        finally
        {
            if (openedHere)
            {
                await connection.CloseAsync();
            }
        }
    }

    private static async Task<bool> TableExistsAsync(DbConnection connection, string provider, CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = provider.Contains("Npgsql", StringComparison.OrdinalIgnoreCase)
            ? "SELECT to_regclass('public.\"DomainDiscoveries\"')"
            : "SELECT name FROM sqlite_master WHERE type = 'table' AND name = 'DomainDiscoveries'";
        var result = await command.ExecuteScalarAsync(cancellationToken);
        return result is not null and not DBNull;
    }
}
