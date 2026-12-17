using System.Data;
using System.Data.Common;
using EodbFactory.Domain;
using Microsoft.EntityFrameworkCore;

namespace EodbFactory.Infrastructure;

public static class RequirementStatementSchema
{
    public const string PatchId = "002_requirement_statement_status";

    public static readonly string[] Columns =
    [
        "StatementStatus",
        "StatementRuleId",
        "StatementBasis",
        "StatementEvidence",
        "ClarificationNeeded",
        "EvidenceRequirementKey",
        "StatementReview",
        "StatementReviewNote"
    ];

    public static Task ApplyAsync(FactoryDbContext database, CancellationToken cancellationToken) =>
        ApplyListedAsync(database, Columns, PatchId, cancellationToken);

    public static async Task ApplyListedAsync(FactoryDbContext database, IReadOnlyList<string> columns, string patchId, CancellationToken cancellationToken)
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
            foreach (var column in columns)
            {
                if (existing.Contains(column))
                {
                    continue;
                }

                await using var command = connection.CreateCommand();
                command.CommandText = ColumnSql(provider, column, patchId, columns);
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
        ColumnSql(providerName, column, PatchId, Columns);

    public static string ColumnSql(string providerName, string column, string patchId, IReadOnlyList<string>? allowed = null)
    {
        if (allowed is not null && !allowed.Contains(column, StringComparer.Ordinal))
        {
            throw new InvalidOperationException($"Column '{column}' is not part of {patchId}.");
        }

        if (string.IsNullOrWhiteSpace(column) || column.Any(character => !char.IsAsciiLetter(character)))
        {
            throw new InvalidOperationException($"Column '{column}' is not part of {patchId}.");
        }

        if (providerName.Contains("Npgsql", StringComparison.OrdinalIgnoreCase))
        {
            return $"ALTER TABLE \"Requirements\" ADD COLUMN IF NOT EXISTS \"{column}\" text NULL;";
        }

        return $"ALTER TABLE \"Requirements\" ADD COLUMN \"{column}\" TEXT NULL;";
    }

    private static async Task<bool> TableExistsAsync(DbConnection connection, string provider, CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        if (provider.Contains("Npgsql", StringComparison.OrdinalIgnoreCase))
        {
            command.CommandText = "SELECT to_regclass('public.\"Requirements\"')";
        }
        else
        {
            command.CommandText = "SELECT name FROM sqlite_master WHERE type = 'table' AND name = 'Requirements'";
        }

        var result = await command.ExecuteScalarAsync(cancellationToken);
        return result is not null and not DBNull;
    }

    private static async Task<HashSet<string>> ColumnNamesAsync(DbConnection connection, string provider, CancellationToken cancellationToken)
    {
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        await using var command = connection.CreateCommand();
        command.CommandText = provider.Contains("Npgsql", StringComparison.OrdinalIgnoreCase)
            ? "SELECT column_name FROM information_schema.columns WHERE table_schema = 'public' AND table_name = 'Requirements'"
            : "SELECT name FROM pragma_table_info('Requirements')";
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
