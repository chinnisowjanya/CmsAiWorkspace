using System.Data;
using System.Data.Common;
using Microsoft.EntityFrameworkCore;

namespace EodbFactory.Infrastructure;

public static class KnowledgeChunkSchema
{
    public const string PatchId = "005_knowledge_classes";

    public static readonly string[] Columns =
    [
        "KnowledgeClass",
        "FactoryProjectId",
        "DomainPackId",
        "DomainPackVersion",
        "TechnologyId",
        "TechnologyVersion",
        "SourceType",
        "DocumentName",
        "Locator",
        "ContentHash",
        "IndexedAt",
        "RecordState",
        "Sensitivity",
        "RequirementKey"
    ];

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
            if (!await TableExistsAsync(connection, provider, cancellationToken))
            {
                return;
            }

            var existing = await ColumnNamesAsync(connection, provider, cancellationToken);
            foreach (var column in Columns)
            {
                if (existing.Contains(column))
                {
                    continue;
                }

                await using var command = connection.CreateCommand();
                command.CommandText = ColumnSql(provider, column);
                await command.ExecuteNonQueryAsync(cancellationToken);
            }
        }
        finally
        {
            if (openedHere)
            {
                await connection.CloseAsync();
            }
        }
    }

    public static string AddColumnSql(string providerName, string column) =>
        ColumnSql(providerName, column);

    public static string ColumnSql(string providerName, string column)
    {
        if (!Columns.Contains(column, StringComparer.Ordinal) ||
            string.IsNullOrWhiteSpace(column) ||
            column.Any(character => !char.IsAsciiLetter(character)))
        {
            throw new InvalidOperationException($"Column '{column}' is not part of {PatchId}.");
        }

        if (providerName.Contains("Npgsql", StringComparison.OrdinalIgnoreCase))
        {
            return $"ALTER TABLE \"Chunks\" ADD COLUMN IF NOT EXISTS \"{column}\" text NULL;";
        }

        return $"ALTER TABLE \"Chunks\" ADD COLUMN \"{column}\" TEXT NULL;";
    }

    private static async Task<bool> TableExistsAsync(DbConnection connection, string provider, CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = provider.Contains("Npgsql", StringComparison.OrdinalIgnoreCase)
            ? "SELECT to_regclass('public.\"Chunks\"')"
            : "SELECT name FROM sqlite_master WHERE type = 'table' AND name = 'Chunks'";
        var result = await command.ExecuteScalarAsync(cancellationToken);
        return result is not null and not DBNull;
    }

    private static async Task<HashSet<string>> ColumnNamesAsync(DbConnection connection, string provider, CancellationToken cancellationToken)
    {
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        await using var command = connection.CreateCommand();
        command.CommandText = provider.Contains("Npgsql", StringComparison.OrdinalIgnoreCase)
            ? "SELECT column_name FROM information_schema.columns WHERE table_schema = 'public' AND table_name = 'Chunks'"
            : "SELECT name FROM pragma_table_info('Chunks')";
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            if (!reader.IsDBNull(0))
            {
                names.Add(reader.GetString(0));
            }
        }

        return names;
    }
}
