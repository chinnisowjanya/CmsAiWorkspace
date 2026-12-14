using EodbFactory.Domain;

namespace EodbFactory.Knowledge;

public sealed class FileSourceManifest : ISourceManifest
{
    private readonly List<SourceProjectEntry> _projects;

    private FileSourceManifest(List<SourceProjectEntry> projects) => _projects = projects;

    public IReadOnlyList<SourceProjectEntry> Projects => _projects;

    public SourceProjectEntry? Find(string key) =>
        _projects.FirstOrDefault(project => project.Key.Equals(key, StringComparison.OrdinalIgnoreCase));

    public static FileSourceManifest Load(string path)
    {
        if (!File.Exists(path))
        {
            return new FileSourceManifest([]);
        }

        var file = FactoryJson.Deserialize<ManifestFile>(File.ReadAllText(path));
        return new FileSourceManifest(file.Projects);
    }

    private sealed class ManifestFile
    {
        public List<SourceProjectEntry> Projects { get; set; } = [];
    }
}
