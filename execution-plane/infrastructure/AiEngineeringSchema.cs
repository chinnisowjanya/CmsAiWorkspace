using System.Data;
using System.Data.Common;
using Microsoft.EntityFrameworkCore;

namespace EodbFactory.Infrastructure;

public static class AiEngineeringSchema
{
    public const string PatchId = "007_ai_engineering";

    public static async Task ApplyAsync(FactoryDbContext database, CancellationToken cancellationToken)
    {
        var connection = database.Database.GetDbConnection();
        var openedHere = connection.State != ConnectionState.Open;
        if (openedHere)
        {
            await connection.OpenAsync(cancellationToken);
        }

        try
        {
            var provider = database.Database.ProviderName ?? "";
            await EnsureTableAsync(connection, provider, "ReviewFindings", provider.Contains("Npgsql", StringComparison.OrdinalIgnoreCase)
                ? """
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
                  """
                : """
                  CREATE TABLE IF NOT EXISTS "ReviewFindings" (
                    "Id" TEXT NOT NULL PRIMARY KEY,
                    "ProjectId" TEXT NOT NULL,
                    "RunId" TEXT NOT NULL,
                    "TaskId" TEXT NULL,
                    "Severity" TEXT NOT NULL,
                    "Category" TEXT NOT NULL,
                    "RelativePath" TEXT NOT NULL,
                    "Symbol" TEXT NULL,
                    "StartLine" INTEGER NULL,
                    "EndLine" INTEGER NULL,
                    "Summary" TEXT NOT NULL,
                    "Detail" TEXT NOT NULL,
                    "Status" TEXT NOT NULL,
                    "CorrelationId" TEXT NOT NULL,
                    "CreatedAt" TEXT NOT NULL
                  );
                  """, cancellationToken);

            await EnsureTableAsync(connection, provider, "CorrectionAttempts", provider.Contains("Npgsql", StringComparison.OrdinalIgnoreCase)
                ? """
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
                  """
                : """
                  CREATE TABLE IF NOT EXISTS "CorrectionAttempts" (
                    "Id" TEXT NOT NULL PRIMARY KEY,
                    "ProjectId" TEXT NOT NULL,
                    "RunId" TEXT NOT NULL,
                    "FindingId" TEXT NULL,
                    "ProposalId" TEXT NOT NULL,
                    "AttemptNumber" INTEGER NOT NULL,
                    "Actor" TEXT NOT NULL,
                    "Detail" TEXT NOT NULL,
                    "Outcome" TEXT NOT NULL,
                    "CorrelationId" TEXT NOT NULL,
                    "At" TEXT NOT NULL
                  );
                  """, cancellationToken);
        }
        finally
        {
            if (openedHere)
            {
                await connection.CloseAsync();
            }
        }
    }

    private static async Task EnsureTableAsync(
        DbConnection connection,
        string provider,
        string table,
        string createSql,
        CancellationToken cancellationToken)
    {
        if (await TableExistsAsync(connection, provider, table, cancellationToken))
        {
            return;
        }

        await using var command = connection.CreateCommand();
        command.CommandText = createSql;
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static async Task<bool> TableExistsAsync(
        DbConnection connection,
        string provider,
        string table,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        if (provider.Contains("Npgsql", StringComparison.OrdinalIgnoreCase))
        {
            command.CommandText = """
                SELECT 1 FROM information_schema.tables
                WHERE table_schema = 'public' AND table_name = @name
                LIMIT 1;
                """;
            var parameter = command.CreateParameter();
            parameter.ParameterName = "name";
            parameter.Value = table.ToLowerInvariant();
            command.Parameters.Add(parameter);
        }
        else
        {
            command.CommandText = "SELECT 1 FROM sqlite_master WHERE type = 'table' AND name = @name LIMIT 1;";
            var parameter = command.CreateParameter();
            parameter.ParameterName = "name";
            parameter.Value = table;
            command.Parameters.Add(parameter);
        }

        var result = await command.ExecuteScalarAsync(cancellationToken);
        return result is not null && result is not DBNull;
    }
}
