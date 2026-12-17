using EodbFactory.Domain;

namespace EodbFactory.TechnologyPacks;

public sealed class DotNetTechnologyPack : ITechnologyPack
{
    public const string TechnologyId = "dotnet";
    public const string Version = "1.0.0";
    public const string InvestorCapabilityId = "investor-application";
    public const string InvestorImplementationComponent = "ProjectGenerator";
    public const string ScaffoldCapabilityId = "modular-monolith-scaffold";
    public const string ScaffoldImplementationComponent = "GenericScaffoldGenerator";

    public DotNetTechnologyPack(TechnologyPackManifest manifest)
    {
        Manifest = manifest;
        Capabilities = manifest.Capabilities;
    }

    public TechnologyPackManifest Manifest { get; }

    public IReadOnlyList<TechnologyCapability> Capabilities { get; }

    public TechnologyCapability? FindCapability(string capabilityId)
    {
        if (string.IsNullOrWhiteSpace(capabilityId))
        {
            return null;
        }

        return Capabilities.FirstOrDefault(capability =>
            capability.Id.Equals(capabilityId.Trim(), StringComparison.OrdinalIgnoreCase));
    }

    public bool IsCapabilityImplemented(string capabilityId)
    {
        var capability = FindCapability(capabilityId);
        return capability is { Status: TechnologyCapabilityStatus.Implemented } &&
               !string.IsNullOrWhiteSpace(capability.ImplementationComponent);
    }
}

public sealed class TechnologyPackRegistry : ITechnologyPackRegistry
{
    private readonly IReadOnlyList<ITechnologyPack> _packs;

    public TechnologyPackRegistry(IReadOnlyList<ITechnologyPack> packs) => _packs = packs;

    public IReadOnlyList<TechnologyPackManifest> List() =>
        _packs.Select(pack => pack.Manifest)
            .OrderBy(manifest => manifest.TechnologyId, StringComparer.Ordinal)
            .ThenBy(manifest => TechnologyPackVersion.Parse(manifest.Version))
            .ToList();

    public ITechnologyPack? Find(string technologyId, string? version)
    {
        if (string.IsNullOrWhiteSpace(technologyId))
        {
            throw new ArgumentException("Technology pack id is required.");
        }

        if (!string.IsNullOrWhiteSpace(version))
        {
            _ = TechnologyPackVersion.Parse(version);
        }

        var matches = _packs
            .Where(pack => pack.Manifest.TechnologyId.Equals(technologyId.Trim(), StringComparison.OrdinalIgnoreCase))
            .ToList();
        if (matches.Count == 0)
        {
            return null;
        }

        if (string.IsNullOrWhiteSpace(version))
        {
            return matches.OrderByDescending(pack => TechnologyPackVersion.Parse(pack.Manifest.Version)).First();
        }

        var canonical = TechnologyPackVersion.Parse(version).ToString();
        return matches.FirstOrDefault(pack => pack.Manifest.Version == canonical);
    }

    public ITechnologyPack Require(string technologyId, string? version)
    {
        var pack = Find(technologyId, version);
        if (pack is not null)
        {
            return pack;
        }

        var requested = string.IsNullOrWhiteSpace(version)
            ? "the highest registered version"
            : $"version '{version.Trim()}'";
        var suffix = technologyId.Trim().Equals(DotNetTechnologyPack.TechnologyId, StringComparison.OrdinalIgnoreCase)
            ? ""
            : " The dotnet pack is not a substitute.";
        throw new InvalidOperationException($"Technology pack '{technologyId.Trim()}' ({requested}) is not registered.{suffix}");
    }

    public IReadOnlyList<TechnologyCapability> ListCapabilities(string technologyId, string? version)
    {
        var pack = Find(technologyId, version);
        return pack?.Capabilities ?? [];
    }

    public bool IsCapabilityImplemented(string technologyId, string? version, string capabilityId)
    {
        var pack = Find(technologyId, version);
        return pack?.IsCapabilityImplemented(capabilityId) == true;
    }
}

public static class TechnologyPackLoader
{
    private static readonly HashSet<string> KnownImplementationComponents = new(StringComparer.OrdinalIgnoreCase)
    {
        DotNetTechnologyPack.InvestorImplementationComponent,
        DotNetTechnologyPack.ScaffoldImplementationComponent,
        "RestIntegrationGenerator",
        "IntegrationGenerator"
    };

    public static TechnologyPackRegistry LoadDirectory(string packsDirectory, string factoryRoot)
    {
        if (!Directory.Exists(packsDirectory))
        {
            throw new InvalidOperationException($"Technology pack directory '{packsDirectory}' was not found.");
        }

        var files = Directory.EnumerateFiles(packsDirectory, "pack.json", SearchOption.AllDirectories)
            .OrderBy(path => path, StringComparer.OrdinalIgnoreCase)
            .ToList();
        return LoadFiles(files, factoryRoot);
    }

    public static TechnologyPackRegistry LoadFiles(IReadOnlyList<string> manifestPaths, string factoryRoot)
    {
        var parsed = new List<(string Path, ManifestFile File, TechnologyPackVersion Version)>();
        foreach (var path in manifestPaths)
        {
            parsed.Add(Read(path));
        }

        var duplicates = parsed
            .GroupBy(item => item.File.TechnologyId + "@" + item.Version)
            .FirstOrDefault(group => group.Count() > 1);
        if (duplicates is not null)
        {
            var paths = string.Join(", ", duplicates.Select(item => item.Path));
            throw new InvalidOperationException(
                $"Technology pack '{duplicates.First().File.TechnologyId}' version '{duplicates.First().Version}' is registered more than once ({paths}).");
        }

        var packs = new List<ITechnologyPack>();
        foreach (var item in parsed)
        {
            packs.Add(Build(item.Path, item.File, item.Version, factoryRoot));
        }

        return new TechnologyPackRegistry(packs);
    }

    private static (string Path, ManifestFile File, TechnologyPackVersion Version) Read(string path)
    {
        if (!File.Exists(path))
        {
            throw new FileNotFoundException("Technology pack manifest was not found.", path);
        }

        ManifestFile file;
        try
        {
            file = FactoryJson.Deserialize<ManifestFile>(File.ReadAllText(path));
        }
        catch (System.Text.Json.JsonException ex)
        {
            throw new InvalidOperationException($"Technology pack manifest '{path}' is malformed. {ex.Message}", ex);
        }

        if (string.IsNullOrWhiteSpace(file.TechnologyId) ||
            !file.TechnologyId.All(character => char.IsLower(character) || char.IsDigit(character) || character == '-') ||
            !char.IsLower(file.TechnologyId[0]))
        {
            throw new InvalidOperationException($"Technology pack manifest '{path}' has an invalid technology id '{file.TechnologyId}'.");
        }

        if (!file.TechnologyId.Equals(DotNetTechnologyPack.TechnologyId, StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                $"Technology pack '{file.TechnologyId}' is not implemented. This host registers the dotnet pack only, and it does not substitute dotnet for '{file.TechnologyId}'.");
        }

        TechnologyPackVersion version;
        try
        {
            version = TechnologyPackVersion.Parse(file.Version);
        }
        catch (InvalidOperationException ex)
        {
            throw new InvalidOperationException($"Technology pack manifest '{path}' has an invalid version. {ex.Message}", ex);
        }

        return (path, file, version);
    }

    private static ITechnologyPack Build(string manifestPath, ManifestFile file, TechnologyPackVersion version, string factoryRoot)
    {
        if (string.IsNullOrWhiteSpace(file.Name))
        {
            throw new InvalidOperationException($"Technology pack manifest '{manifestPath}' is missing name.");
        }

        if (string.IsNullOrWhiteSpace(file.Description))
        {
            throw new InvalidOperationException($"Technology pack manifest '{manifestPath}' is missing description.");
        }

        if (!TechnologyPackMaturityParser.TryParse(file.Maturity, out var maturity))
        {
            throw new InvalidOperationException(
                $"Technology pack manifest '{manifestPath}' has invalid maturity '{file.Maturity}'. Use draft, pilot, established, or deprecated.");
        }

        if (file.Runtimes.Count == 0 || file.Runtimes.Any(string.IsNullOrWhiteSpace))
        {
            throw new InvalidOperationException($"Technology pack manifest '{manifestPath}' has invalid runtimes.");
        }

        if (file.Frameworks.Count == 0 || file.Frameworks.Any(string.IsNullOrWhiteSpace))
        {
            throw new InvalidOperationException($"Technology pack manifest '{manifestPath}' has invalid frameworks.");
        }

        if (file.Databases.Count == 0 || file.Databases.Any(string.IsNullOrWhiteSpace))
        {
            throw new InvalidOperationException($"Technology pack manifest '{manifestPath}' has invalid databases.");
        }

        if (file.ArchitecturePatterns.Count == 0 || file.ArchitecturePatterns.Any(string.IsNullOrWhiteSpace))
        {
            throw new InvalidOperationException($"Technology pack manifest '{manifestPath}' has invalid architecture patterns.");
        }

        if (file.Capabilities.Count == 0)
        {
            throw new InvalidOperationException($"Technology pack manifest '{manifestPath}' must list capabilities.");
        }

        var capabilities = new List<TechnologyCapability>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var capability in file.Capabilities)
        {
            if (string.IsNullOrWhiteSpace(capability.Id) ||
                string.IsNullOrWhiteSpace(capability.Name) ||
                string.IsNullOrWhiteSpace(capability.Description) ||
                !TechnologyCapabilityStatusParser.TryParse(capability.Status, out var status))
            {
                throw new InvalidOperationException($"Technology pack manifest '{manifestPath}' has an invalid capability.");
            }

            if (!seen.Add(capability.Id.Trim()))
            {
                throw new InvalidOperationException($"Technology pack manifest '{manifestPath}' lists capability '{capability.Id}' more than once.");
            }

            string? implementation = string.IsNullOrWhiteSpace(capability.ImplementationComponent)
                ? null
                : capability.ImplementationComponent.Trim();
            if (status == TechnologyCapabilityStatus.Implemented)
            {
                if (string.IsNullOrWhiteSpace(implementation))
                {
                    throw new InvalidOperationException(
                        $"Technology pack manifest '{manifestPath}' marks capability '{capability.Id}' implemented without an implementation component.");
                }

                if (!KnownImplementationComponents.Contains(implementation))
                {
                    throw new InvalidOperationException(
                        $"Technology pack manifest '{manifestPath}' capability '{capability.Id}' references unknown implementation component '{implementation}'.");
                }
            }
            else if (!string.IsNullOrWhiteSpace(implementation))
            {
                throw new InvalidOperationException(
                    $"Technology pack manifest '{manifestPath}' capability '{capability.Id}' may not name an implementation component unless status is implemented.");
            }

            capabilities.Add(new TechnologyCapability
            {
                Id = capability.Id.Trim(),
                Name = capability.Name.Trim(),
                Description = capability.Description.Trim(),
                Status = status,
                ImplementationComponent = implementation
            });
        }

        if (!capabilities.Any(capability =>
                capability.Id == DotNetTechnologyPack.InvestorCapabilityId &&
                capability.Status == TechnologyCapabilityStatus.Implemented &&
                capability.ImplementationComponent == DotNetTechnologyPack.InvestorImplementationComponent))
        {
            throw new InvalidOperationException(
                $"Technology pack manifest '{manifestPath}' must list implemented investor-application backed by ProjectGenerator.");
        }

        if (file.ValidationRules.Count == 0 ||
            file.ValidationRules.Any(rule => string.IsNullOrWhiteSpace(rule.Id) || string.IsNullOrWhiteSpace(rule.Description)))
        {
            throw new InvalidOperationException($"Technology pack manifest '{manifestPath}' has invalid validation rules.");
        }

        if (file.AllowedDomainIds.Count == 0 ||
            file.AllowedDomainIds.Any(string.IsNullOrWhiteSpace) ||
            !file.AllowedDomainIds.Contains("eodb", StringComparer.Ordinal))
        {
            throw new InvalidOperationException($"Technology pack manifest '{manifestPath}' must allow domain eodb for the investor slice.");
        }

        var guidance = new List<string>();
        foreach (var path in file.GuidancePaths)
        {
            ResolveInside(factoryRoot, path, manifestPath);
            if (!File.Exists(Path.GetFullPath(Path.Combine(factoryRoot, path))))
            {
                throw new InvalidOperationException($"Technology pack manifest '{manifestPath}' references missing guidance file '{path}'.");
            }

            guidance.Add(path.Replace('\\', '/'));
        }

        var relativeLocation = RelativeToRoot(factoryRoot, manifestPath);
        var manifest = new TechnologyPackManifest
        {
            TechnologyId = file.TechnologyId,
            Name = file.Name.Trim(),
            Version = version.ToString()!,
            Description = file.Description.Trim(),
            Maturity = maturity,
            Runtimes = file.Runtimes.Select(item => item.Trim()).ToList(),
            Frameworks = file.Frameworks.Select(item => item.Trim()).ToList(),
            Databases = file.Databases.Select(item => item.Trim()).ToList(),
            ArchitecturePatterns = file.ArchitecturePatterns.Select(item => item.Trim()).ToList(),
            Capabilities = capabilities,
            ManifestLocation = relativeLocation,
            ValidationStatus = "valid",
            GuidancePaths = guidance,
            ValidationRules = file.ValidationRules.Select(rule => new TechnologyPackValidationRule
            {
                Id = rule.Id.Trim(),
                Description = rule.Description.Trim()
            }).ToList(),
            AllowedDomainIds = file.AllowedDomainIds.Select(item => item.Trim()).ToList()
        };
        return new DotNetTechnologyPack(manifest);
    }

    internal static string ResolveInside(string factoryRoot, string relative, string manifestPath)
    {
        if (string.IsNullOrWhiteSpace(relative) || Path.IsPathRooted(relative))
        {
            throw new InvalidOperationException($"Technology pack manifest '{manifestPath}' path '{relative}' must be relative to the factory root.");
        }

        var root = Path.GetFullPath(factoryRoot);
        var full = Path.GetFullPath(Path.Combine(root, relative));
        var rootWithSlash = root.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        if (!full.Equals(root, comparison) && !full.StartsWith(rootWithSlash, comparison))
        {
            throw new InvalidOperationException($"Technology pack manifest '{manifestPath}' path '{relative}' escapes the factory root.");
        }

        return full;
    }

    private static string RelativeToRoot(string factoryRoot, string manifestPath)
    {
        var root = Path.GetFullPath(factoryRoot).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        var full = Path.GetFullPath(manifestPath);
        var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        if (!full.StartsWith(root, comparison))
        {
            return Path.GetFileName(manifestPath);
        }

        return full[root.Length..].Replace('\\', '/');
    }

    private sealed class ManifestFile
    {
        public string TechnologyId { get; set; } = "";
        public string Name { get; set; } = "";
        public string Version { get; set; } = "";
        public string Description { get; set; } = "";
        public string Maturity { get; set; } = "";
        public List<string> Runtimes { get; set; } = [];
        public List<string> Frameworks { get; set; } = [];
        public List<string> Databases { get; set; } = [];
        public List<string> ArchitecturePatterns { get; set; } = [];
        public List<string> AllowedDomainIds { get; set; } = [];
        public List<string> GuidancePaths { get; set; } = [];
        public List<CapabilityFile> Capabilities { get; set; } = [];
        public List<RuleFile> ValidationRules { get; set; } = [];
    }

    private sealed class CapabilityFile
    {
        public string Id { get; set; } = "";
        public string Name { get; set; } = "";
        public string Description { get; set; } = "";
        public string Status { get; set; } = "";
        public string? ImplementationComponent { get; set; }
    }

    private sealed class RuleFile
    {
        public string Id { get; set; } = "";
        public string Description { get; set; } = "";
    }
}
