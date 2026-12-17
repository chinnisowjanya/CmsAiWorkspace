using EodbFactory.Domain;
using EodbFactory.Requirements;

namespace EodbFactory.DomainPacks;

public sealed class EodbDomainPack : IDomainPack
{
    public const string DomainId = "eodb";
    public const string Version = "1.0.0";

    private readonly IModuleCatalog _catalog;

    public EodbDomainPack(DomainPackManifest manifest, IReadOnlyList<DomainKnowledgeSource> knowledgeSources, IModuleCatalog catalog)
    {
        Manifest = manifest;
        KnowledgeSources = knowledgeSources;
        _catalog = catalog;
        Modules = catalog.Modules.Select(Map).ToList();
    }

    public DomainPackManifest Manifest { get; }

    public IReadOnlyList<DomainModule> Modules { get; }

    public IReadOnlyList<DomainKnowledgeSource> KnowledgeSources { get; }

    public IReadOnlyList<DomainPackValidationRule> ValidationRules => Manifest.ValidationRules;

    public DomainClassification? Classify(string text, DomainModule? best = null)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        ModuleMatch? chosen;
        if (best is null)
        {
            chosen = _catalog.Match(text, 1).FirstOrDefault();
        }
        else
        {
            var module = _catalog.Find(best.Key);
            chosen = module is null ? null : new ModuleMatch { Module = module, Score = 1 };
        }

        var label = DomainLabelFor(text, chosen);
        if (label is null || chosen is null)
        {
            return null;
        }

        return new DomainClassification
        {
            Label = label,
            ModuleKey = chosen.Module.Key,
            Score = chosen.Score
        };
    }

    public static string? DomainLabelFor(string text, ModuleMatch? chosen)
    {
        if (string.IsNullOrWhiteSpace(text) || chosen is null || chosen.Score < 0.2)
        {
            return null;
        }

        if (chosen.Module.Commonality.Equals("state-specific", StringComparison.OrdinalIgnoreCase))
        {
            return "state-specific";
        }

        if (text.Contains("department", StringComparison.OrdinalIgnoreCase) &&
            chosen.Module.Key is "department-service-catalogue" or "scrutiny-query")
        {
            return "department-specific";
        }

        return "common-eodb";
    }

    internal static DomainModule Map(EodbModule module) => new()
    {
        Key = module.Key,
        Name = module.Name,
        Commonality = module.Commonality,
        Keywords = module.Keywords,
        Sources = module.Sources.Select(source => new DomainModuleSource
        {
            ProjectKey = source.ProjectKey,
            Path = source.Path,
            Symbol = source.Symbol,
            Note = source.Note
        }).ToList()
    };
}

public static class DomainPackLookup
{
    public static DomainClassification? Classify(IDomainPackRegistry registry, string domainId, string? version, string text)
    {
        var pack = registry.Find(domainId, version);
        return pack?.Classify(text);
    }
}

public sealed class DomainPackRegistry : IDomainPackRegistry
{
    private readonly IReadOnlyList<IDomainPack> _packs;

    public DomainPackRegistry(IReadOnlyList<IDomainPack> packs) => _packs = packs;

    public IReadOnlyList<DomainPackManifest> List() =>
        _packs.Select(pack => pack.Manifest)
            .OrderBy(manifest => manifest.DomainId, StringComparer.Ordinal)
            .ThenBy(manifest => DomainPackVersion.Parse(manifest.Version))
            .ToList();

    public IDomainPack? Find(string domainId, string? version)
    {
        if (string.IsNullOrWhiteSpace(domainId))
        {
            throw new ArgumentException("Domain pack id is required.");
        }

        if (!string.IsNullOrWhiteSpace(version))
        {
            _ = DomainPackVersion.Parse(version);
        }

        var matches = _packs
            .Where(pack => pack.Manifest.DomainId.Equals(domainId.Trim(), StringComparison.OrdinalIgnoreCase))
            .ToList();
        if (matches.Count == 0)
        {
            return null;
        }

        if (string.IsNullOrWhiteSpace(version))
        {
            return matches.OrderByDescending(pack => DomainPackVersion.Parse(pack.Manifest.Version)).First();
        }

        var canonical = DomainPackVersion.Parse(version).ToString();
        return matches.FirstOrDefault(pack => pack.Manifest.Version == canonical);
    }

    public IDomainPack Require(string domainId, string? version)
    {
        var pack = Find(domainId, version);
        if (pack is not null)
        {
            return pack;
        }

        var requested = string.IsNullOrWhiteSpace(version)
            ? "the highest registered version"
            : $"version '{version.Trim()}'";
        var suffix = domainId.Trim().Equals(EodbDomainPack.DomainId, StringComparison.OrdinalIgnoreCase)
            ? ""
            : " The eodb pack is not a substitute.";
        throw new InvalidOperationException($"Domain pack '{domainId.Trim()}' ({requested}) is not registered.{suffix}");
    }
}

public static class DomainPackLoader
{
    public static DomainPackRegistry LoadDirectory(string packsDirectory, string factoryRoot, IModuleCatalog eodbCatalog)
    {
        if (!Directory.Exists(packsDirectory))
        {
            throw new InvalidOperationException($"Domain pack directory '{packsDirectory}' was not found.");
        }

        var files = Directory.EnumerateFiles(packsDirectory, "pack.json", SearchOption.AllDirectories)
            .OrderBy(path => path, StringComparer.OrdinalIgnoreCase)
            .ToList();
        return LoadFiles(files, factoryRoot, eodbCatalog);
    }

    public static DomainPackRegistry LoadFiles(IReadOnlyList<string> manifestPaths, string factoryRoot, IModuleCatalog eodbCatalog)
    {
        var parsed = new List<(string Path, ManifestFile File, DomainPackVersion Version)>();
        foreach (var path in manifestPaths)
        {
            parsed.Add(Read(path));
        }

        var duplicates = parsed
            .GroupBy(item => item.File.DomainId + "@" + item.Version)
            .FirstOrDefault(group => group.Count() > 1);
        if (duplicates is not null)
        {
            var paths = string.Join(", ", duplicates.Select(item => item.Path));
            throw new InvalidOperationException(
                $"Domain pack '{duplicates.First().File.DomainId}' version '{duplicates.First().Version}' is registered more than once ({paths}).");
        }

        var packs = new List<IDomainPack>();
        foreach (var item in parsed)
        {
            packs.Add(Build(item.Path, item.File, item.Version, factoryRoot, eodbCatalog));
        }

        return new DomainPackRegistry(packs);
    }

    private static (string Path, ManifestFile File, DomainPackVersion Version) Read(string path)
    {
        if (!File.Exists(path))
        {
            throw new FileNotFoundException("Domain pack manifest was not found.", path);
        }

        ManifestFile file;
        try
        {
            file = FactoryJson.Deserialize<ManifestFile>(File.ReadAllText(path));
        }
        catch (System.Text.Json.JsonException ex)
        {
            throw new InvalidOperationException($"Domain pack manifest '{path}' is malformed. {ex.Message}", ex);
        }

        if (string.IsNullOrWhiteSpace(file.DomainId) ||
            !file.DomainId.All(character => char.IsLower(character) || char.IsDigit(character) || character == '-') ||
            !char.IsLower(file.DomainId[0]))
        {
            throw new InvalidOperationException($"Domain pack manifest '{path}' has an invalid domain id '{file.DomainId}'.");
        }

        DomainPackVersion version;
        try
        {
            version = DomainPackVersion.Parse(file.Version);
        }
        catch (InvalidOperationException ex)
        {
            throw new InvalidOperationException($"Domain pack manifest '{path}' has an invalid version. {ex.Message}", ex);
        }

        return (path, file, version);
    }

    private static IDomainPack Build(string manifestPath, ManifestFile file, DomainPackVersion version, string factoryRoot, IModuleCatalog eodbCatalog)
    {
        if (string.IsNullOrWhiteSpace(file.DisplayName))
        {
            throw new InvalidOperationException($"Domain pack manifest '{manifestPath}' is missing displayName.");
        }

        if (string.IsNullOrWhiteSpace(file.Description))
        {
            throw new InvalidOperationException($"Domain pack manifest '{manifestPath}' is missing description.");
        }

        if (!TryMaturity(file.Maturity, out var maturity))
        {
            throw new InvalidOperationException(
                $"Domain pack manifest '{manifestPath}' has invalid maturity '{file.Maturity}'. Use draft or established.");
        }

        if (string.IsNullOrWhiteSpace(file.ModuleCatalogPath))
        {
            throw new InvalidOperationException($"Domain pack manifest '{manifestPath}' is missing moduleCatalogPath.");
        }

        var isEodb = file.DomainId.Equals(EodbDomainPack.DomainId, StringComparison.Ordinal);
        if (isEodb)
        {
            var requiredLabels = new[] { "common-eodb", "state-specific", "department-specific", "new-functionality" };
            if (file.Classifications.Count != requiredLabels.Length ||
                requiredLabels.Any(label => !file.Classifications.Contains(label, StringComparer.Ordinal)))
            {
                throw new InvalidOperationException($"Domain pack manifest '{manifestPath}' has an invalid classifications list.");
            }
        }
        else if (file.Classifications.Count == 0 ||
                 file.Classifications.Any(string.IsNullOrWhiteSpace) ||
                 file.Classifications.Distinct(StringComparer.Ordinal).Count() != file.Classifications.Count)
        {
            throw new InvalidOperationException($"Domain pack manifest '{manifestPath}' has an invalid classifications list.");
        }

        var slices = new List<DomainSlice>();
        foreach (var slice in file.Slices)
        {
            if (string.IsNullOrWhiteSpace(slice.Id) || !TrySliceStatus(slice.Status, out var status))
            {
                throw new InvalidOperationException($"Domain pack manifest '{manifestPath}' has an invalid slice.");
            }

            slices.Add(new DomainSlice { Id = slice.Id.Trim(), Status = status });
        }

        if (slices.Count == 0)
        {
            throw new InvalidOperationException($"Domain pack manifest '{manifestPath}' must list at least one slice.");
        }

        if (isEodb &&
            !slices.Any(slice => slice.Id == "investor-application" && slice.Status == DomainSliceStatus.Implemented))
        {
            throw new InvalidOperationException($"Domain pack manifest '{manifestPath}' must list the implemented investor-application slice.");
        }

        if (file.ValidationRules.Count == 0 || file.ValidationRules.Any(rule => string.IsNullOrWhiteSpace(rule.Id) || string.IsNullOrWhiteSpace(rule.Description)))
        {
            throw new InvalidOperationException($"Domain pack manifest '{manifestPath}' has invalid validation rules.");
        }

        var forbidden = new[] { "TG-iPASS", "Nivesh Mitra", "Meghalaya", "TTAP", "TG Industries" };
        if (forbidden.Any(name => !file.ForbiddenGeneratedNames.Contains(name, StringComparer.Ordinal)))
        {
            throw new InvalidOperationException($"Domain pack manifest '{manifestPath}' is missing a forbidden generated name.");
        }

        var sources = new List<DomainKnowledgeSource>();
        foreach (var glossary in file.GlossaryPaths)
        {
            sources.Add(Check(factoryRoot, glossary, "glossary", manifestPath));
        }

        sources.Add(Check(factoryRoot, file.ModuleCatalogPath, "module-catalogue", manifestPath));
        foreach (var note in file.DomainNotePaths)
        {
            sources.Add(Check(factoryRoot, note, "domain-note", manifestPath));
        }

        foreach (var (path, kind) in OptionalCatalogue(file))
        {
            sources.Add(Check(factoryRoot, path, kind, manifestPath));
        }

        if (!string.IsNullOrWhiteSpace(file.ReferenceManifestPath))
        {
            sources.Add(Check(factoryRoot, file.ReferenceManifestPath, "reference-manifest", manifestPath));
        }

        var manifest = new DomainPackManifest
        {
            DomainId = file.DomainId,
            Version = version.ToString()!,
            Maturity = maturity,
            DisplayName = file.DisplayName.Trim(),
            Description = file.Description.Trim(),
            GlossaryPaths = file.GlossaryPaths,
            ModuleCatalogPath = file.ModuleCatalogPath,
            DomainNotePaths = file.DomainNotePaths,
            ReferenceManifestPath = file.ReferenceManifestPath,
            Classifications = file.Classifications,
            Slices = slices,
            ForbiddenGeneratedNames = file.ForbiddenGeneratedNames,
            ValidationRules = file.ValidationRules.Select(rule => new DomainPackValidationRule
            {
                Id = rule.Id.Trim(),
                Description = rule.Description.Trim()
            }).ToList(),
            EntityCataloguePath = CleanPath(file.EntityCataloguePath),
            ProcessCataloguePath = CleanPath(file.ProcessCataloguePath),
            RuleCataloguePath = CleanPath(file.RuleCataloguePath),
            CapabilityCataloguePath = CleanPath(file.CapabilityCataloguePath),
            IntegrationCataloguePath = CleanPath(file.IntegrationCataloguePath),
            ClassificationGuidancePath = CleanPath(file.ClassificationGuidancePath)
        };

        if (isEodb)
        {
            if (eodbCatalog.Modules.Count == 0)
            {
                throw new InvalidOperationException("The eodb module catalogue is empty.");
            }

            return new EodbDomainPack(manifest, sources, eodbCatalog);
        }

        var catalogPath = ResolveInside(factoryRoot, file.ModuleCatalogPath, manifestPath);
        var catalog = DomainModuleCatalog.Load(catalogPath);
        if (catalog.Modules.Count == 0)
        {
            throw new InvalidOperationException($"Domain pack '{file.DomainId}' module catalogue is empty.");
        }

        return new GenericDomainPack(manifest, sources, catalog);
    }

    private static IEnumerable<(string Path, string Kind)> OptionalCatalogue(ManifestFile file)
    {
        if (!string.IsNullOrWhiteSpace(file.EntityCataloguePath))
        {
            yield return (file.EntityCataloguePath, "entity-catalogue");
        }

        if (!string.IsNullOrWhiteSpace(file.ProcessCataloguePath))
        {
            yield return (file.ProcessCataloguePath, "process-catalogue");
        }

        if (!string.IsNullOrWhiteSpace(file.RuleCataloguePath))
        {
            yield return (file.RuleCataloguePath, "rule-catalogue");
        }

        if (!string.IsNullOrWhiteSpace(file.CapabilityCataloguePath))
        {
            yield return (file.CapabilityCataloguePath, "capability-catalogue");
        }

        if (!string.IsNullOrWhiteSpace(file.IntegrationCataloguePath))
        {
            yield return (file.IntegrationCataloguePath, "integration-catalogue");
        }

        if (!string.IsNullOrWhiteSpace(file.ClassificationGuidancePath))
        {
            yield return (file.ClassificationGuidancePath, "classification-guidance");
        }
    }

    private static string? CleanPath(string? path) =>
        string.IsNullOrWhiteSpace(path) ? null : path.Trim().Replace('\\', '/');

    private static DomainKnowledgeSource Check(string factoryRoot, string relative, string kind, string manifestPath)
    {
        var full = ResolveInside(factoryRoot, relative, manifestPath);
        if (!File.Exists(full))
        {
            throw new InvalidOperationException($"Domain pack manifest '{manifestPath}' references missing {kind} file '{relative}'.");
        }

        return new DomainKnowledgeSource { Kind = kind, RelativePath = relative.Replace('\\', '/') };
    }

    internal static string ResolveInside(string factoryRoot, string relative, string manifestPath)
    {
        if (string.IsNullOrWhiteSpace(relative) || Path.IsPathRooted(relative))
        {
            throw new InvalidOperationException($"Domain pack manifest '{manifestPath}' path '{relative}' must be relative to the factory root.");
        }

        var root = Path.GetFullPath(factoryRoot);
        var full = Path.GetFullPath(Path.Combine(root, relative));
        var rootWithSlash = root.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        if (!full.Equals(root, comparison) && !full.StartsWith(rootWithSlash, comparison))
        {
            throw new InvalidOperationException($"Domain pack manifest '{manifestPath}' path '{relative}' escapes the factory root.");
        }

        return full;
    }

    private static bool TryMaturity(string? text, out DomainPackMaturity maturity)
    {
        if (text?.Equals("established", StringComparison.OrdinalIgnoreCase) == true)
        {
            maturity = DomainPackMaturity.Established;
            return true;
        }

        if (text?.Equals("draft", StringComparison.OrdinalIgnoreCase) == true)
        {
            maturity = DomainPackMaturity.Draft;
            return true;
        }

        maturity = default;
        return false;
    }

    private static bool TrySliceStatus(string? text, out DomainSliceStatus status)
    {
        if (text?.Equals("implemented", StringComparison.OrdinalIgnoreCase) == true)
        {
            status = DomainSliceStatus.Implemented;
            return true;
        }

        if (text?.Equals("unimplemented", StringComparison.OrdinalIgnoreCase) == true)
        {
            status = DomainSliceStatus.Unimplemented;
            return true;
        }

        status = default;
        return false;
    }

    private sealed class ManifestFile
    {
        public string DomainId { get; set; } = "";
        public string Version { get; set; } = "";
        public string Maturity { get; set; } = "";
        public string DisplayName { get; set; } = "";
        public string Description { get; set; } = "";
        public List<string> GlossaryPaths { get; set; } = [];
        public string ModuleCatalogPath { get; set; } = "";
        public List<string> DomainNotePaths { get; set; } = [];
        public string? ReferenceManifestPath { get; set; }
        public string? EntityCataloguePath { get; set; }
        public string? ProcessCataloguePath { get; set; }
        public string? RuleCataloguePath { get; set; }
        public string? CapabilityCataloguePath { get; set; }
        public string? IntegrationCataloguePath { get; set; }
        public string? ClassificationGuidancePath { get; set; }
        public List<string> Classifications { get; set; } = [];
        public List<SliceFile> Slices { get; set; } = [];
        public List<string> ForbiddenGeneratedNames { get; set; } = [];
        public List<RuleFile> ValidationRules { get; set; } = [];
    }

    private sealed class SliceFile
    {
        public string Id { get; set; } = "";
        public string Status { get; set; } = "";
    }

    private sealed class RuleFile
    {
        public string Id { get; set; } = "";
        public string Description { get; set; } = "";
    }
}
