namespace EodbFactory.Domain;

public enum ScaffoldGenerationStatus
{
    Succeeded = 0,
    Failed = 1,
    Blocked = 2,
    Unsupported = 3,
    Partial = 4
}

public static class ScaffoldGenerationStatusParser
{
    public static string Format(ScaffoldGenerationStatus status) => status switch
    {
        ScaffoldGenerationStatus.Succeeded => nameof(ScaffoldGenerationStatus.Succeeded),
        ScaffoldGenerationStatus.Failed => nameof(ScaffoldGenerationStatus.Failed),
        ScaffoldGenerationStatus.Blocked => nameof(ScaffoldGenerationStatus.Blocked),
        ScaffoldGenerationStatus.Unsupported => nameof(ScaffoldGenerationStatus.Unsupported),
        ScaffoldGenerationStatus.Partial => nameof(ScaffoldGenerationStatus.Partial),
        _ => throw new InvalidOperationException($"Scaffold generation status '{status}' is invalid.")
    };
}

public sealed class ScaffoldGenerationRequest
{
    public Guid FactoryProjectId { get; init; }
    public string DomainPackId { get; init; } = "";
    public string DomainPackVersion { get; init; } = "";
    public bool DomainConfirmed { get; init; }
    public string TechnologyPackId { get; init; } = "";
    public string TechnologyPackVersion { get; init; } = "";
    public ArchitectureBlueprint Blueprint { get; init; } = new();
    public IReadOnlyList<RequirementRecord> Requirements { get; init; } = [];
    public string CapabilityId { get; init; } = "modular-monolith-scaffold";
    public bool ArchitectureApproved { get; init; }
    public bool WriteApproved { get; init; }
    public string? Approver { get; init; }
    public string? ArchitectureApprovalId { get; init; }
    public string? WriteApprovalId { get; init; }
    public string DestinationRoot { get; init; } = "";
    public string? OutputSlug { get; init; }
    public Guid CorrelationId { get; init; } = Guid.NewGuid();
}

public sealed class ScaffoldTraceEntry
{
    public string RequirementKey { get; set; } = "";
    public string RequirementText { get; set; } = "";
    public string? StatementStatus { get; set; }
    public string? EvidenceReference { get; set; }
    public string ComponentKind { get; set; } = "";
    public string ComponentName { get; set; } = "";
    public string RelativePath { get; set; } = "";
    public string GenerationStatus { get; set; } = "";
    public string? ExclusionReason { get; set; }
}

public sealed class ScaffoldGenerationResult
{
    public Guid GenerationId { get; init; }
    public ScaffoldGenerationStatus Status { get; init; }
    public string? OutputPath { get; init; }
    public string TechnologyPackId { get; init; } = "";
    public string TechnologyPackVersion { get; init; } = "";
    public string DomainPackId { get; init; } = "";
    public string DomainPackVersion { get; init; } = "";
    public IReadOnlyList<string> GeneratedFiles { get; init; } = [];
    public IReadOnlyList<string> GeneratedComponents { get; init; } = [];
    public IReadOnlyList<ScaffoldTraceEntry> Traceability { get; init; } = [];
    public IReadOnlyList<string> Warnings { get; init; } = [];
    public IReadOnlyList<string> UnsupportedRequirements { get; init; } = [];
    public IReadOnlyList<string> AdmissionFailures { get; init; } = [];
    public IReadOnlyList<string> Conflicts { get; init; } = [];
    public string Detail { get; init; } = "";
    public bool FilesWritten { get; init; }
}

public sealed class GenerationManifest
{
    public Guid GenerationId { get; init; }
    public Guid CorrelationId { get; init; }
    public Guid FactoryProjectId { get; init; }
    public string DomainPackId { get; init; } = "";
    public string DomainPackVersion { get; init; } = "";
    public string TechnologyPackId { get; init; } = "";
    public string TechnologyPackVersion { get; init; } = "";
    public string CapabilityId { get; init; } = "";
    public string Status { get; init; } = "";
    public string OutputSlug { get; init; } = "";
    public DateTimeOffset CreatedAt { get; init; }
    public IReadOnlyList<string> GeneratedFiles { get; init; } = [];
    public IReadOnlyList<ScaffoldTraceEntry> Traceability { get; init; } = [];
    public IReadOnlyList<string> Warnings { get; init; } = [];
    public IReadOnlyList<string> UnsupportedRequirements { get; init; } = [];
    public IReadOnlyList<string> Conflicts { get; init; } = [];
    public IReadOnlyList<string> AdmissionFailures { get; init; } = [];
}

public interface IGenericApplicationScaffoldGenerator
{
    Task<ScaffoldGenerationResult> GenerateAsync(ScaffoldGenerationRequest request, CancellationToken cancellationToken);
}

public interface IScaffoldGenerationAdmission
{
    ScaffoldGenerationResult Evaluate(ScaffoldGenerationRequest request);
}

public static class DotNetScaffoldCapability
{
    public const string Id = "modular-monolith-scaffold";
    public const string ImplementationComponent = "GenericScaffoldGenerator";
}
