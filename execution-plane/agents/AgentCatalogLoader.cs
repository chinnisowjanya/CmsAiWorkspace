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
        if (file.Agents.Count != 15)
        {
            throw new InvalidOperationException($"Expected 15 agent definitions and found {file.Agents.Count}.");
        }

        return file.Agents;
    }

    private sealed class DefinitionFile
    {
        public List<AgentDefinition> Agents { get; set; } = [];
    }
}
