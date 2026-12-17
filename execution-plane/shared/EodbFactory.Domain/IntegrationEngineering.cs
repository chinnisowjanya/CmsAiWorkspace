namespace EodbFactory.Domain;

public enum IntegrationType
{
    RestApi = 0,
    Soap = 1,
    Database = 2,
    Authentication = 3,
    Webhook = 4,
    Messaging = 5,
    FileExchange = 6,
    ExternalDepartment = 7,
    Unknown = 8
}

public enum IntegrationDirection
{
    Outbound = 0,
    Inbound = 1,
    Bidirectional = 2,
    Unknown = 3
}

public enum IntegrationCapabilityState
{
    Implemented = 0,
    Planned = 1,
    Unimplemented = 2,
    Deprecated = 3
}

public sealed class IntegrationCapability
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public IntegrationType IntegrationType { get; set; }
    public IntegrationCapabilityState State { get; set; }
    public string TechnologyPackId { get; set; } = "dotnet";
    public string TechnologyPackVersion { get; set; } = "1.0.0";
    public string Description { get; set; } = "";
    public string? ImplementationComponent { get; set; }
    public List<string> SupportedAuthMethods { get; set; } = [];
}

public sealed class IntegrationRequirement
{
    public Guid Id { get; set; }
    public Guid ProjectId { get; set; }
    public string RequirementId { get; set; } = "";
    public string ExternalSystemName { get; set; } = "";
    public string BusinessPurpose { get; set; } = "";
    public IntegrationType IntegrationType { get; set; } = IntegrationType.Unknown;
    public IntegrationDirection Direction { get; set; } = IntegrationDirection.Unknown;
    public string? Protocol { get; set; }
    public string? AuthenticationMethod { get; set; }
    public string? RequestContract { get; set; }
    public string? ResponseContract { get; set; }
    public string? DataMapping { get; set; }
    public string? ErrorHandling { get; set; }
    public string? TimeoutPolicy { get; set; }
    public string? RetryPolicy { get; set; }
    public string? SecurityClassification { get; set; }
    public List<string> EvidenceReferences { get; set; } = [];
    public StatementStatus? StatementStatus { get; set; }
    public List<string> UnresolvedQuestions { get; set; } = [];
    public bool ContractAvailable { get; set; }
    public string? ContractPath { get; set; }
    public string? ContractFormat { get; set; }
    public bool GenerationEligible { get; set; }
    public string Detail { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }
}

public sealed class IntegrationBoundary
{
    public string BoundaryId { get; set; } = "";
    public string RequirementId { get; set; } = "";
    public string ExternalSystemName { get; set; } = "";
    public IntegrationType IntegrationType { get; set; }
    public IntegrationDirection Direction { get; set; }
    public string CapabilityId { get; set; } = "";
    public IntegrationCapabilityState CapabilityState { get; set; }
    public string InternalInterface { get; set; } = "";
    public string AdapterKind { get; set; } = "";
    public List<string> UnresolvedQuestions { get; set; } = [];
    public List<string> SecurityControls { get; set; } = [];
    public bool MayGenerate { get; set; }
}

public sealed class ExternalSystemReference
{
    public string SystemId { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public IntegrationType IntegrationType { get; set; }
    public string Environment { get; set; } = "Development";
    public string BaseUrl { get; set; } = "";
    public string AuthenticationType { get; set; } = "";
    public string SecretReference { get; set; } = "";
    public int TimeoutSeconds { get; set; } = 30;
    public int RetryCount { get; set; } = 0;
    public bool Enabled { get; set; } = true;
    public string Provenance { get; set; } = "illustrative-schema";
}

public sealed class IntegrationGenerationRequest
{
    public Guid ProjectId { get; set; }
    public Guid RunId { get; set; }
    public string CorrelationId { get; set; } = "";
    public string DestinationRoot { get; set; } = "";
    public string OutputSlug { get; set; } = "";
    public string ProjectIdToken { get; set; } = "";
    public ArchitectureBlueprint? Architecture { get; set; }
    public IReadOnlyList<IntegrationRequirement> Requirements { get; set; } = [];
    public bool ArchitectureApproved { get; set; }
    public bool WriteApproved { get; set; }
    public string? DomainPackId { get; set; }
    public string? TechnologyPackId { get; set; } = "dotnet";
}

public sealed class IntegrationGenerationResult
{
    public string Status { get; set; } = "Blocked";
    public List<string> GeneratedFiles { get; set; } = [];
    public List<string> Warnings { get; set; } = [];
    public List<string> BlockedReasons { get; set; } = [];
    public List<string> UnimplementedCapabilities { get; set; } = [];
    public bool FilesWritten { get; set; }
    public string Detail { get; set; } = "";
}

public sealed class IntegrationValidationStage
{
    public int StageNumber { get; set; }
    public string StageName { get; set; } = "";
    public ValidationStageStatus Status { get; set; }
    public string Detail { get; set; } = "";
}

public sealed class IntegrationValidationReport
{
    public Guid ProjectId { get; set; }
    public Guid? RunId { get; set; }
    public List<IntegrationValidationStage> Stages { get; set; } = [];
    public bool HasFailures => Stages.Any(stage => stage.Status == ValidationStageStatus.Failed);
}

public static class IntegrationValidationStages
{
    public static readonly string[] Names =
    [
        "integration-requirement-validation",
        "integration-contract-validation",
        "integration-architecture-validation",
        "integration-security-validation",
        "integration-configuration-validation",
        "integration-code-generation",
        "integration-unit-tests",
        "integration-contract-tests",
        "integration-build-validation"
    ];
}

public interface IIntegrationCapabilityRegistry
{
    IReadOnlyList<IntegrationCapability> List(string? technologyPackId = null);
    IntegrationCapability? Find(string capabilityId);
    bool IsImplemented(string capabilityId);
}

public interface IIntegrationRequirementDiscoverer
{
    IReadOnlyList<IntegrationRequirement> Discover(Guid projectId, IReadOnlyList<RequirementRecord> requirements, IReadOnlyDictionary<string, string>? contractArtifacts = null);
}

public interface IIntegrationPlanner
{
    IReadOnlyList<IntegrationBoundary> Plan(IReadOnlyList<IntegrationRequirement> requirements, string? technologyPackId = "dotnet");
}

public interface IIntegrationGenerator
{
    IntegrationGenerationResult Generate(IntegrationGenerationRequest request);
}

public interface IIntegrationValidator
{
    IntegrationValidationReport Validate(IntegrationValidationRequest request);
}

public sealed class IntegrationValidationRequest
{
    public Guid ProjectId { get; set; }
    public Guid? RunId { get; set; }
    public IReadOnlyList<IntegrationRequirement> Requirements { get; set; } = [];
    public IReadOnlyList<IntegrationBoundary> Boundaries { get; set; } = [];
    public IntegrationGenerationResult? Generation { get; set; }
    public string? OutputPath { get; set; }
    public bool RunUnitTests { get; set; }
}

public sealed class IntegrationRequirementRecord
{
    public Guid Id { get; set; }
    public Guid ProjectId { get; set; }
    public string RequirementId { get; set; } = "";
    public string PayloadJson { get; set; } = "{}";
    public string StatementStatus { get; set; } = "";
    public bool GenerationEligible { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
