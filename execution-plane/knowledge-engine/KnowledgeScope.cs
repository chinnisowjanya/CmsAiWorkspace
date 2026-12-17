using EodbFactory.Domain;

namespace EodbFactory.Knowledge;

public static class KnowledgeScope
{
    public const string ActiveState = "active";
    public const string SupersededState = "superseded";
    public const string EodbPackId = "eodb";
    public const string EodbPackVersion = "1.0.0";

    public static bool UsesIsolation(KnowledgeQuery query) => query.UsesIsolation();

    public static bool IncludeCatalog(KnowledgeQuery query)
    {
        if (query.KnowledgeClass is not null && query.KnowledgeClass != KnowledgeClass.Domain)
        {
            return false;
        }

        if (HasText(query.TechnologyId) || HasText(query.TechnologyVersion))
        {
            return false;
        }

        if (query.RequireConfirmedDomain && !HasText(query.DomainPackId))
        {
            return false;
        }

        if (HasText(query.DomainPackId) && !query.DomainPackId!.Equals(EodbPackId, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (HasText(query.DomainPackVersion) && !query.DomainPackVersion!.Equals(EodbPackVersion, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return true;
    }

    public static bool AcceptChunk(KnowledgeChunk chunk, KnowledgeQuery query)
    {
        if (string.Equals(chunk.RecordState, SupersededState, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (!UsesIsolation(query))
        {
            return chunk.KnowledgeClass is null || chunk.KnowledgeClass == KnowledgeClass.Implementation;
        }

        var knowledgeClass = KnowledgeClassParser.Effective(chunk.KnowledgeClass);
        if (query.KnowledgeClass is not null && knowledgeClass != query.KnowledgeClass)
        {
            return false;
        }

        if (knowledgeClass == KnowledgeClass.Document &&
            (query.FactoryProjectId is not Guid projectId ||
             !string.Equals(chunk.FactoryProjectId, projectId.ToString("D"), StringComparison.OrdinalIgnoreCase)))
        {
            return false;
        }

        if (knowledgeClass == KnowledgeClass.Domain && query.RequireConfirmedDomain && !HasText(query.DomainPackId))
        {
            return false;
        }

        if (knowledgeClass == KnowledgeClass.Domain && HasText(query.DomainPackId) &&
            !string.Equals(chunk.DomainPackId, query.DomainPackId, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (knowledgeClass == KnowledgeClass.Domain && HasText(query.DomainPackVersion) &&
            !string.Equals(chunk.DomainPackVersion, query.DomainPackVersion, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (HasText(query.TechnologyId) &&
            !string.Equals(chunk.TechnologyId, query.TechnologyId, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (HasText(query.TechnologyVersion) &&
            !string.Equals(chunk.TechnologyVersion, query.TechnologyVersion, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (query.RepositoryKeys is not null &&
            knowledgeClass == KnowledgeClass.Implementation &&
            !query.RepositoryKeys.Any(key => key.Equals(chunk.ProjectKey, StringComparison.OrdinalIgnoreCase)))
        {
            return false;
        }

        if (HasText(query.ProjectKey) &&
            knowledgeClass == KnowledgeClass.Implementation &&
            !chunk.ProjectKey.Equals(query.ProjectKey, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (HasText(query.SourceType) && !string.Equals(chunk.SourceType, query.SourceType, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (HasText(query.DocumentName) && !string.Equals(chunk.DocumentName, query.DocumentName, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (HasText(query.RequirementKey) && !string.Equals(chunk.RequirementKey, query.RequirementKey, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return true;
    }

    private static bool HasText(string? value) => !string.IsNullOrWhiteSpace(value);
}
