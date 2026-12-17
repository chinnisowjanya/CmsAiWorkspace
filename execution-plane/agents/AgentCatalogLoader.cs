using EodbFactory.Domain;

namespace EodbFactory.Agents;

public static class AgentCatalogLoader
{
    public static IReadOnlyList<AgentDefinition> Load(string path)
    {
        if (!File.Exists(path))
        {
            throw new FileNotFoundException("Agent definition file was not found.", path);
        }

        var file = FactoryJson.Deserialize<DefinitionFile>(File.ReadAllText(path));
        var ids = file.Agents.Select(agent => agent.AgentId).ToList();
        if (ids.Count != ids.Distinct(StringComparer.Ordinal).Count())
        {
            throw new InvalidOperationException("Agent definitions contain a duplicate id.");
        }

        var missing = RequiredIds.Where(id => !ids.Contains(id, StringComparer.Ordinal)).ToList();
        var unexpected = ids.Where(id => !RequiredIds.Contains(id, StringComparer.Ordinal)).ToList();
        if (missing.Count > 0 || unexpected.Count > 0 || ids.Count != RequiredIds.Length)
        {
            throw new InvalidOperationException($"Agent definitions must be the {RequiredIds.Length} configured specialists. Missing: {string.Join(", ", missing)}. Unexpected: {string.Join(", ", unexpected)}.");
        }

        return file.Agents;
    }

    public static readonly string[] RequiredIds =
    [
        "business-analyst",
        "requirement-extraction",
        "domain-intelligence",
        "domain-discovery",
        "source-discovery",
        "reusable-module",
        "solution-architect",
        "database-architect",
        "backend-developer",
        "frontend-developer",
        "api-integration",
        "workflow-developer",
        "qa-testing",
        "security-review",
        "documentation",
        "devops"
    ];

    public static bool HasHandler(string agentId) => RequiredIds.Contains(agentId, StringComparer.Ordinal);

    private sealed class DefinitionFile
    {
        public List<AgentDefinition> Agents { get; set; } = [];
    }
}
