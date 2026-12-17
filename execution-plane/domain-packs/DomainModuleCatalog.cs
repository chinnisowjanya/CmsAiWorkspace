using System.Text.RegularExpressions;
using EodbFactory.Domain;

namespace EodbFactory.DomainPacks;

/// <summary>
/// Module catalogue loader used by non-EODB domain packs. Same JSON shape as the EODB catalogue.
/// Kept in the domain-packs assembly to avoid an Application → Knowledge project cycle.
/// </summary>
public sealed class DomainModuleCatalog : IModuleCatalog
{
    private readonly List<EodbModule> _modules;

    private DomainModuleCatalog(List<EodbModule> modules) => _modules = modules;

    public IReadOnlyList<EodbModule> Modules => _modules;

    public static DomainModuleCatalog Load(string path)
    {
        if (!File.Exists(path))
        {
            return new DomainModuleCatalog([]);
        }

        var file = FactoryJson.Deserialize<CatalogFile>(File.ReadAllText(path));
        return new DomainModuleCatalog(file.Modules);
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
