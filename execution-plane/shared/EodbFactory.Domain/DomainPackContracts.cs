namespace EodbFactory.Domain;

public enum DomainPackMaturity
{
    Draft = 0,
    Established = 1
}

public enum DomainSliceStatus
{
    Implemented = 0,
    Unimplemented = 1
}

public enum GenerationAdmissionStatus
{
    Admitted = 0,
    Unimplemented = 1
}

public readonly record struct DomainPackVersion(int Major, int Minor, int Patch) : IComparable<DomainPackVersion>
{
    public static DomainPackVersion Parse(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            throw new InvalidOperationException("Domain pack version is missing. Use major.minor.patch.");
        }

        var parts = text.Trim().Split('.');
        if (parts.Length != 3)
        {
            throw new InvalidOperationException($"Domain pack version '{text}' is invalid. Use major.minor.patch.");
        }

        var numbers = new int[3];
        for (var i = 0; i < 3; i++)
        {
            var part = parts[i];
            if (part.Length == 0 || part.Any(character => !char.IsDigit(character)) || !int.TryParse(part, out var number))
            {
                throw new InvalidOperationException($"Domain pack version '{text}' is invalid. Use major.minor.patch.");
            }

            if (number.ToString(System.Globalization.CultureInfo.InvariantCulture) != part)
            {
                throw new InvalidOperationException($"Domain pack version '{text}' is invalid. Use major.minor.patch.");
            }

            numbers[i] = number;
        }

        return new DomainPackVersion(numbers[0], numbers[1], numbers[2]);
    }

    public int CompareTo(DomainPackVersion other)
    {
        var major = Major.CompareTo(other.Major);
        if (major != 0)
        {
            return major;
        }

        var minor = Minor.CompareTo(other.Minor);
        return minor != 0 ? minor : Patch.CompareTo(other.Patch);
    }

    public override string ToString() =>
        string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{Major}.{Minor}.{Patch}");
}

public sealed class DomainSlice
{
    public string Id { get; init; } = "";
    public DomainSliceStatus Status { get; init; }
}

public sealed class DomainPackValidationRule
{
    public string Id { get; init; } = "";
    public string Description { get; init; } = "";
}

public sealed class DomainKnowledgeSource
{
    public string Kind { get; init; } = "";
    public string RelativePath { get; init; } = "";
}

public sealed class DomainModuleSource
{
    public string ProjectKey { get; init; } = "";
    public string Path { get; init; } = "";
    public string Symbol { get; init; } = "";
    public string Note { get; init; } = "";
}

public sealed class DomainModule
{
    public string Key { get; init; } = "";
    public string Name { get; init; } = "";
    public string Commonality { get; init; } = "";
    public IReadOnlyList<string> Keywords { get; init; } = [];
    public IReadOnlyList<DomainModuleSource> Sources { get; init; } = [];
}

public sealed class DomainClassification
{
    public string Label { get; init; } = "";
    public string? ModuleKey { get; init; }
    public double Score { get; init; }
}

public sealed class DomainPackManifest
{
    public string DomainId { get; init; } = "";
    public string Version { get; init; } = "";
    public DomainPackMaturity Maturity { get; init; }
    public string DisplayName { get; init; } = "";
    public string Description { get; init; } = "";
    public IReadOnlyList<string> GlossaryPaths { get; init; } = [];
    public string ModuleCatalogPath { get; init; } = "";
    public IReadOnlyList<string> DomainNotePaths { get; init; } = [];
    public string? ReferenceManifestPath { get; init; }
    public IReadOnlyList<string> Classifications { get; init; } = [];
    public IReadOnlyList<DomainSlice> Slices { get; init; } = [];
    public IReadOnlyList<string> ForbiddenGeneratedNames { get; init; } = [];
    public IReadOnlyList<DomainPackValidationRule> ValidationRules { get; init; } = [];
    public string? EntityCataloguePath { get; init; }
    public string? ProcessCataloguePath { get; init; }
    public string? RuleCataloguePath { get; init; }
    public string? CapabilityCataloguePath { get; init; }
    public string? IntegrationCataloguePath { get; init; }
    public string? ClassificationGuidancePath { get; init; }
}

public interface IDomainPack
{
    DomainPackManifest Manifest { get; }
    IReadOnlyList<DomainModule> Modules { get; }
    IReadOnlyList<DomainKnowledgeSource> KnowledgeSources { get; }
    IReadOnlyList<DomainPackValidationRule> ValidationRules { get; }
    DomainClassification? Classify(string text, DomainModule? best = null);
}

public interface IDomainPackRegistry
{
    IReadOnlyList<DomainPackManifest> List();
    IDomainPack? Find(string domainId, string? version);
    IDomainPack Require(string domainId, string? version);
}

public sealed class GenerationAdmission
{
    public GenerationAdmissionStatus Status { get; init; }
    public string DomainId { get; init; } = "";
    public string TechnologyPackId { get; init; } = "";
    public string SliceId { get; init; } = "";
    public string Reason { get; init; } = "";
    public string? OutputPath { get; init; }
}

public sealed class DomainDiscoveryOptions
{
    public const string SectionName = "DomainDiscovery";

    public double ConfirmationThreshold { get; set; } = 0.75;

    public double AlternativeMargin { get; set; } = 0.10;

    public void EnsureValid()
    {
        if (ConfirmationThreshold is < 0d or > 1d)
        {
            throw new InvalidOperationException("DomainDiscovery:ConfirmationThreshold must be between 0 and 1.");
        }

        if (AlternativeMargin is < 0d or > 1d)
        {
            throw new InvalidOperationException("DomainDiscovery:AlternativeMargin must be between 0 and 1.");
        }
    }
}
