using EodbFactory.Domain;

namespace EodbFactory.Infrastructure;

public static class RequirementClassificationSchema
{
    public const string PatchId = "003_requirement_kind_and_domain";

    public static readonly string[] Columns =
    [
        "UniversalKind",
        "DomainPackId",
        "DomainPackVersion",
        "DomainLabel"
    ];

    public static Task ApplyAsync(FactoryDbContext database, CancellationToken cancellationToken) =>
        RequirementStatementSchema.ApplyListedAsync(database, Columns, PatchId, cancellationToken);

    public static string AddColumnSql(string providerName, string column) =>
        RequirementStatementSchema.ColumnSql(providerName, column, PatchId, Columns);
}
