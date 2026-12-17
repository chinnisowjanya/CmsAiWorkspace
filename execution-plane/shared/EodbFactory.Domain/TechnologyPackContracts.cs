namespace EodbFactory.Domain;

public enum TechnologyPackMaturity
{
    Draft = 0,
    Pilot = 1,
    Established = 2,
    Deprecated = 3
}

public enum TechnologyCapabilityStatus
{
    Implemented = 0,
    Planned = 1,
    Unimplemented = 2,
    Deprecated = 3
}

public enum TechnologyCompatibilityStatus
{
    Compatible = 0,
    Incompatible = 1,
    Unsupported = 2,
    RequiresConfirmation = 3
}

public readonly record struct TechnologyPackVersion(int Major, int Minor, int Patch) : IComparable<TechnologyPackVersion>
{
    public static TechnologyPackVersion Parse(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            throw new InvalidOperationException("Technology pack version is missing. Use major.minor.patch.");
        }

        var parts = text.Trim().Split('.');
        if (parts.Length != 3)
        {
            throw new InvalidOperationException($"Technology pack version '{text}' is invalid. Use major.minor.patch.");
        }

        var numbers = new int[3];
        for (var i = 0; i < 3; i++)
        {
            var part = parts[i];
            if (part.Length == 0 || part.Any(character => !char.IsDigit(character)) || !int.TryParse(part, out var number))
            {
                throw new InvalidOperationException($"Technology pack version '{text}' is invalid. Use major.minor.patch.");
            }

            if (number.ToString(System.Globalization.CultureInfo.InvariantCulture) != part)
            {
                throw new InvalidOperationException($"Technology pack version '{text}' is invalid. Use major.minor.patch.");
            }

            numbers[i] = number;
        }

        return new TechnologyPackVersion(numbers[0], numbers[1], numbers[2]);
    }

    public int CompareTo(TechnologyPackVersion other)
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

public sealed class TechnologyCapability
{
    public string Id { get; init; } = "";
    public string Name { get; init; } = "";
    public string Description { get; init; } = "";
    public TechnologyCapabilityStatus Status { get; init; }
    public string? ImplementationComponent { get; init; }
}

public sealed class TechnologyPackValidationRule
{
    public string Id { get; init; } = "";
    public string Description { get; init; } = "";
}

public sealed class TechnologyPackManifest
{
    public string TechnologyId { get; init; } = "";
    public string Name { get; init; } = "";
    public string Version { get; init; } = "";
    public string Description { get; init; } = "";
    public TechnologyPackMaturity Maturity { get; init; }
    public IReadOnlyList<string> Runtimes { get; init; } = [];
    public IReadOnlyList<string> Frameworks { get; init; } = [];
    public IReadOnlyList<string> Databases { get; init; } = [];
    public IReadOnlyList<string> ArchitecturePatterns { get; init; } = [];
    public IReadOnlyList<TechnologyCapability> Capabilities { get; init; } = [];
    public string ManifestLocation { get; init; } = "";
    public string ValidationStatus { get; init; } = "valid";
    public IReadOnlyList<string> GuidancePaths { get; init; } = [];
    public IReadOnlyList<TechnologyPackValidationRule> ValidationRules { get; init; } = [];
    public IReadOnlyList<string> AllowedDomainIds { get; init; } = [];
}

public interface ITechnologyPack
{
    TechnologyPackManifest Manifest { get; }
    IReadOnlyList<TechnologyCapability> Capabilities { get; }
    TechnologyCapability? FindCapability(string capabilityId);
    bool IsCapabilityImplemented(string capabilityId);
}

public interface ITechnologyPackRegistry
{
    IReadOnlyList<TechnologyPackManifest> List();
    ITechnologyPack? Find(string technologyId, string? version);
    ITechnologyPack Require(string technologyId, string? version);
    IReadOnlyList<TechnologyCapability> ListCapabilities(string technologyId, string? version);
    bool IsCapabilityImplemented(string technologyId, string? version, string capabilityId);
}

public sealed class TechnologyCompatibilityRequest
{
    public string? DomainPackId { get; init; }
    public string? DomainPackVersion { get; init; }
    public bool DomainConfirmed { get; init; }
    public string? TechnologyPackId { get; init; }
    public string? TechnologyPackVersion { get; init; }
    public string? CapabilityId { get; init; }
    public string? RequestedArchitecturePattern { get; init; }
    public string? RequestedDatabase { get; init; }
}

public sealed class TechnologyCompatibilityResult
{
    public TechnologyCompatibilityStatus Status { get; init; }
    public string DomainPackId { get; init; } = "";
    public string? DomainPackVersion { get; init; }
    public string TechnologyPackId { get; init; } = "";
    public string? TechnologyPackVersion { get; init; }
    public string CapabilityId { get; init; } = "";
    public IReadOnlyList<string> Reasons { get; init; } = [];
    public IReadOnlyList<string> UnsupportedCapabilities { get; init; } = [];
    public bool HumanApprovalRequired { get; init; }
    public bool GenerationMayProceed { get; init; }
}

public sealed class TechnologySelection
{
    public string? RequestedTechnologyId { get; init; }
    public string? SelectedTechnologyId { get; init; }
    public string? SelectedVersion { get; init; }
    public string? RequestedArchitecturePattern { get; init; }
    public string? SelectedArchitecturePattern { get; init; }
    public string? RequestedDatabase { get; init; }
    public string? SelectedDatabase { get; init; }
    public IReadOnlyList<string> RequiredCapabilities { get; init; } = [];
    public IReadOnlyList<string> UnsupportedCapabilities { get; init; } = [];
    public string Rationale { get; init; } = "";
    public bool SelectionGeneratesProject { get; init; }
}

public interface ITechnologyCompatibilityService
{
    TechnologyCompatibilityResult Evaluate(TechnologyCompatibilityRequest request);
    TechnologySelection InspectSelection(TechnologyCompatibilityRequest request);
}

public static class TechnologyPackMaturityParser
{
    public static string Format(TechnologyPackMaturity maturity) => maturity switch
    {
        TechnologyPackMaturity.Draft => "Draft",
        TechnologyPackMaturity.Pilot => "Pilot",
        TechnologyPackMaturity.Established => "Established",
        TechnologyPackMaturity.Deprecated => "Deprecated",
        _ => maturity.ToString()
    };

    public static bool TryParse(string? text, out TechnologyPackMaturity maturity)
    {
        if (text?.Equals("draft", StringComparison.OrdinalIgnoreCase) == true)
        {
            maturity = TechnologyPackMaturity.Draft;
            return true;
        }

        if (text?.Equals("pilot", StringComparison.OrdinalIgnoreCase) == true)
        {
            maturity = TechnologyPackMaturity.Pilot;
            return true;
        }

        if (text?.Equals("established", StringComparison.OrdinalIgnoreCase) == true)
        {
            maturity = TechnologyPackMaturity.Established;
            return true;
        }

        if (text?.Equals("deprecated", StringComparison.OrdinalIgnoreCase) == true)
        {
            maturity = TechnologyPackMaturity.Deprecated;
            return true;
        }

        maturity = default;
        return false;
    }
}

public static class TechnologyCapabilityStatusParser
{
    public static string Format(TechnologyCapabilityStatus status) => status switch
    {
        TechnologyCapabilityStatus.Implemented => "Implemented",
        TechnologyCapabilityStatus.Planned => "Planned",
        TechnologyCapabilityStatus.Unimplemented => "Unimplemented",
        TechnologyCapabilityStatus.Deprecated => "Deprecated",
        _ => status.ToString()
    };

    public static bool TryParse(string? text, out TechnologyCapabilityStatus status)
    {
        if (text?.Equals("implemented", StringComparison.OrdinalIgnoreCase) == true)
        {
            status = TechnologyCapabilityStatus.Implemented;
            return true;
        }

        if (text?.Equals("planned", StringComparison.OrdinalIgnoreCase) == true)
        {
            status = TechnologyCapabilityStatus.Planned;
            return true;
        }

        if (text?.Equals("unimplemented", StringComparison.OrdinalIgnoreCase) == true)
        {
            status = TechnologyCapabilityStatus.Unimplemented;
            return true;
        }

        if (text?.Equals("deprecated", StringComparison.OrdinalIgnoreCase) == true)
        {
            status = TechnologyCapabilityStatus.Deprecated;
            return true;
        }

        status = default;
        return false;
    }
}

public static class TechnologyCompatibilityStatusParser
{
    public static string Format(TechnologyCompatibilityStatus status) => status switch
    {
        TechnologyCompatibilityStatus.Compatible => "Compatible",
        TechnologyCompatibilityStatus.Incompatible => "Incompatible",
        TechnologyCompatibilityStatus.Unsupported => "Unsupported",
        TechnologyCompatibilityStatus.RequiresConfirmation => "RequiresConfirmation",
        _ => status.ToString()
    };
}
