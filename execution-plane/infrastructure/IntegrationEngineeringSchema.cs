using System.Data;
using System.Data.Common;
using Microsoft.EntityFrameworkCore;

namespace EodbFactory.Infrastructure;

public static class IntegrationEngineeringSchema
{
    public const string PatchId = "008_integration_engineering";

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
            if (await TableExistsAsync(connection, provider, "IntegrationRequirements", cancellationToken))
            {
                return;
            }

            await using var command = connection.CreateCommand();
            command.CommandText = provider.Contains("Npgsql", StringComparison.OrdinalIgnoreCase)
                ? """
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
                  """
                : """
                  CREATE TABLE IF NOT EXISTS "IntegrationRequirements" (
                    "Id" TEXT NOT NULL PRIMARY KEY,
                    "ProjectId" TEXT NOT NULL,
                    "RequirementId" TEXT NOT NULL,
                    "PayloadJson" TEXT NOT NULL,
                    "StatementStatus" TEXT NOT NULL,
                    "GenerationEligible" INTEGER NOT NULL DEFAULT 0,
                    "CreatedAt" TEXT NOT NULL,
                    "UpdatedAt" TEXT NOT NULL
                  );
                  """;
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
