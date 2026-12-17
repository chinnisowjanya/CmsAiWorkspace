using System.Data;
using System.Data.Common;
using Microsoft.EntityFrameworkCore;

namespace EodbFactory.Infrastructure;

public static class ValidationApprovalSchema
{
    public const string PatchId = "006_validation_and_approvals";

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
            await EnsureValidationTableAsync(connection, provider, cancellationToken);
            await EnsureColumnsAsync(connection, provider, "Approvals",
            [
                ("Gate", "TEXT NULL", "text NULL"),
                ("ArtifactVersion", "TEXT NULL", "text NULL"),
                ("Decision", "TEXT NULL", "text NULL")
            ], cancellationToken);
            await EnsureColumnsAsync(connection, provider, "Runs",
            [
                ("WriteApproved", "INTEGER NOT NULL DEFAULT 0", "boolean NOT NULL DEFAULT false"),
                ("RequirementSetVersion", "INTEGER NULL", "integer NULL"),
                ("ValidationReportVersion", "INTEGER NULL", "integer NULL"),
                ("ValidationAccepted", "INTEGER NOT NULL DEFAULT 0", "boolean NOT NULL DEFAULT false")
            ], cancellationToken);
            await EnsureColumnsAsync(connection, provider, "Blueprints",
            [
                ("Version", "INTEGER NOT NULL DEFAULT 1", "integer NOT NULL DEFAULT 1"),
                ("DocumentKind", "TEXT NULL", "text NULL")
            ], cancellationToken);
        }
        finally
        {
            if (openedHere)
            {
                await connection.CloseAsync();
            }
        }
    }

    private static async Task EnsureValidationTableAsync(DbConnection connection, string provider, CancellationToken cancellationToken)
    {
        if (await TableExistsAsync(connection, provider, "ValidationResults", cancellationToken))
        {
            return;
        }

        await using var command = connection.CreateCommand();
        command.CommandText = provider.Contains("Npgsql", StringComparison.OrdinalIgnoreCase)
            ? """
              CREATE TABLE IF NOT EXISTS "ValidationResults" (
                "Id" uuid NOT NULL PRIMARY KEY,
                "ProjectId" uuid NOT NULL,
                "RunId" uuid NOT NULL,
                "StageNumber" integer NOT NULL,
                "StageName" text NOT NULL,
                "Status" text NOT NULL,
                "Detail" text NOT NULL,
                "CreatedAt" timestamptz NOT NULL
              );
              """
            : """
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
              """;
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static async Task EnsureColumnsAsync(
        DbConnection connection,
        string provider,
        string table,
        IReadOnlyList<(string Name, string Sqlite, string Postgres)> columns,
        CancellationToken cancellationToken)
    {
        if (!await TableExistsAsync(connection, provider, table, cancellationToken))
        {
            return;
        }

        var existing = await ColumnNamesAsync(connection, provider, table, cancellationToken);
        foreach (var column in columns)
        {
            if (existing.Contains(column.Name))
            {
                continue;
            }

            await using var command = connection.CreateCommand();
            if (provider.Contains("Npgsql", StringComparison.OrdinalIgnoreCase))
            {
                command.CommandText = $"""ALTER TABLE "{table}" ADD COLUMN IF NOT EXISTS "{column.Name}" {column.Postgres};""";
            }
            else
            {
                command.CommandText = $"""ALTER TABLE "{table}" ADD COLUMN "{column.Name}" {column.Sqlite};""";
            }

            await command.ExecuteNonQueryAsync(cancellationToken);
        }
    }

    private static async Task<bool> TableExistsAsync(DbConnection connection, string provider, string table, CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        if (provider.Contains("Npgsql", StringComparison.OrdinalIgnoreCase))
        {
            command.CommandText = """
                SELECT 1
                FROM information_schema.tables
                WHERE table_schema = 'public' AND table_name = @table
                LIMIT 1;
                """;
            var parameter = command.CreateParameter();
            parameter.ParameterName = "@table";
            parameter.Value = table.ToLowerInvariant();
            command.Parameters.Add(parameter);
        }
        else
        {
            command.CommandText = "SELECT 1 FROM sqlite_master WHERE type = 'table' AND name = @table LIMIT 1;";
            var parameter = command.CreateParameter();
            parameter.ParameterName = "@table";
            parameter.Value = table;
            command.Parameters.Add(parameter);
        }

        var result = await command.ExecuteScalarAsync(cancellationToken);
        return result is not null && result is not DBNull;
    }

    private static async Task<HashSet<string>> ColumnNamesAsync(DbConnection connection, string provider, string table, CancellationToken cancellationToken)
    {
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        await using var command = connection.CreateCommand();
        if (provider.Contains("Npgsql", StringComparison.OrdinalIgnoreCase))
        {
            command.CommandText = """
                SELECT column_name
                FROM information_schema.columns
                WHERE table_schema = 'public' AND table_name = @table;
                """;
            var parameter = command.CreateParameter();
            parameter.ParameterName = "@table";
            parameter.Value = table.ToLowerInvariant();
            command.Parameters.Add(parameter);
        }
        else
        {
            command.CommandText = $"PRAGMA table_info(\"{table}\");";
        }

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            if (provider.Contains("Npgsql", StringComparison.OrdinalIgnoreCase))
            {
                names.Add(reader.GetString(0));
            }
            else
            {
                names.Add(reader.GetString(1));
            }
        }

        return names;
    }
}
