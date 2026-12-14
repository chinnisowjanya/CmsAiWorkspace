using System.Text.RegularExpressions;
using EodbFactory.Domain;

namespace EodbFactory.Knowledge;

public sealed class ModuleCatalog : IModuleCatalog
{
    private readonly List<EodbModule> _modules;

    private ModuleCatalog(List<EodbModule> modules) => _modules = modules;

    public IReadOnlyList<EodbModule> Modules => _modules;

    public static ModuleCatalog Load(string path)
    {
        if (!File.Exists(path))
        {
            return new ModuleCatalog([]);
        }

        var file = FactoryJson.Deserialize<CatalogFile>(File.ReadAllText(path));
        return new ModuleCatalog(file.Modules);
    }

    public EodbModule? Find(string key) =>
        _modules.FirstOrDefault(module => module.Key.Equals(key, StringComparison.OrdinalIgnoreCase));

    public IReadOnlyList<ModuleMatch> Match(string text, int limit = 3)
    {
        var haystack = text.ToLowerInvariant();
        var matches = new List<ModuleMatch>();
        foreach (var module in _modules)
        {
            var hits = module.Keywords.Count(keyword => Hit(haystack, keyword));
            if (hits == 0)
            {
                continue;
            }

            matches.Add(new ModuleMatch
            {
                Module = module,
                Score = Math.Min(1d, hits / 2d)
            });
        }

        return matches.OrderByDescending(match => match.Score).Take(limit).ToList();
    }

    private static bool Hit(string haystack, string keyword)
    {
        var value = keyword.ToLowerInvariant();
        if (value.Contains(' '))
        {
            return haystack.Contains(value, StringComparison.Ordinal);
        }

        return Regex.IsMatch(haystack, $@"\b{Regex.Escape(value)}\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    }

    private sealed class CatalogFile
    {
        public List<EodbModule> Modules { get; set; } = [];
    }
}
