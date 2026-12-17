namespace EodbFactory.Domain;

public sealed class ArchitectureBlueprint
{
    public const string DocumentKind = "ArchitectureBlueprint";

    public string Kind { get; set; } = DocumentKind;
    public string DomainId { get; set; } = "";
    public string? PackVersion { get; set; }
    public string TechnologyPackId { get; set; } = "dotnet";
    public string TechnologyPackVersion { get; set; } = "1.0.0";
    public string SliceId { get; set; } = "";
    public string TargetFramework { get; set; } = "net10.0";
    public string Database { get; set; } = "sqlite";
    public string ArchitecturePattern { get; set; } = "modular-monolith";
    public string OutputSlug { get; set; } = "";
    public string JurisdictionCode { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public bool Ready { get; set; }
    public bool Approved { get; set; }
    public bool WriteApproved { get; set; }
    public List<string> Modules { get; set; } = [];
    public List<string> Gaps { get; set; } = [];
    public List<string> Assumptions { get; set; } = [];
    public List<string> NotGenerated { get; set; } = [];
    public List<string> Unresolved { get; set; } = [];
    public List<ArchitectureDecision> Decisions { get; set; } = [];
    public List<PlannedEndpoint> Endpoints { get; set; } = [];
    public List<SearchHit> Provenance { get; set; } = [];
    public string Sql { get; set; } = "";
    public List<string> Statuses { get; set; } = ["Draft", "Submitted", "UnderReview"];
    public string TechnologyRationale { get; set; } = "";
    public int BlueprintVersion { get; set; } = 1;
    public List<IntegrationBoundary> Integrations { get; set; } = [];
}

public sealed class ArchitectureDecision
{
    public string Title { get; set; } = "";
    public string Rationale { get; set; } = "";
    public List<string> RequirementKeys { get; set; } = [];
}

public sealed class ArchitecturePlanningRequest
{
    public Guid ProjectId { get; set; }
    public string JurisdictionCode { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public string? ConfirmedDomainId { get; set; }
    public string? ConfirmedPackVersion { get; set; }
    public bool DomainConfirmed { get; set; }
    public IReadOnlyList<RequirementRecord> Requirements { get; set; } = [];
    public IReadOnlyList<SearchHit> Provenance { get; set; } = [];
    public string? RequestedTechnologyPackId { get; set; }
    public string? RequestedTechnologyPackVersion { get; set; }
    public string? RequestedSliceId { get; set; }
    public IReadOnlyList<IntegrationRequirement>? IntegrationRequirements { get; set; }
}

public interface IArchitecturePlanner
{
    ArchitectureBlueprint Plan(ArchitecturePlanningRequest request);
}
