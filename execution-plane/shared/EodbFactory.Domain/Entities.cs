namespace EodbFactory.Domain;

public sealed class FactoryProject
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
    public string StateCode { get; set; } = "";
    public string StateName { get; set; } = "";
    public string Status { get; set; } = "Draft";
    public DateTimeOffset CreatedAt { get; set; }
}

public sealed class RequirementDocument
{
    public Guid Id { get; set; }
    public Guid ProjectId { get; set; }
    public string FileName { get; set; } = "";
    public string StoredPath { get; set; } = "";
    public string MediaType { get; set; } = "";
    public DateTimeOffset UploadedAt { get; set; }
}

public sealed class RequirementRecord
{
    public Guid Id { get; set; }
    public Guid ProjectId { get; set; }
    public string RequirementKey { get; set; } = "";
    public string Text { get; set; } = "";
    public string Classification { get; set; } = "";
    public string? ModuleKey { get; set; }
    public double Confidence { get; set; }
    public bool Ambiguous { get; set; }
    public string SourceDocument { get; set; } = "";
    public string SourceLocator { get; set; } = "";
    public string? GapReason { get; set; }
    [System.Text.Json.Serialization.JsonConverter(typeof(StatementStatusJsonConverter))]
    public StatementStatus? StatementStatus { get; set; }
    public string? StatementRuleId { get; set; }
    public string? StatementBasis { get; set; }
    public string? StatementEvidence { get; set; }
    public string? ClarificationNeeded { get; set; }
    public string? EvidenceRequirementKey { get; set; }
    [System.Text.Json.Serialization.JsonConverter(typeof(StatementReviewJsonConverter))]
    public StatementReviewState? StatementReview { get; set; }
    public string? StatementReviewNote { get; set; }
    [System.Text.Json.Serialization.JsonConverter(typeof(UniversalKindJsonConverter))]
    public UniversalKind? UniversalKind { get; set; }
    public string? DomainPackId { get; set; }
    public string? DomainPackVersion { get; set; }
    public string? DomainLabel { get; set; }
}

public sealed class TraceLink
{
    public Guid Id { get; set; }
    public Guid ProjectId { get; set; }
    public string RequirementKey { get; set; } = "";
    public string? BusinessRuleKey { get; set; }
    public string? ModuleKey { get; set; }
    public string? SourceProject { get; set; }
    public string? SourcePath { get; set; }
    public string? Symbol { get; set; }
    public string? GeneratedComponent { get; set; }
    public string? TestCaseKey { get; set; }
}

public sealed class KnowledgeChunk
{
    public Guid Id { get; set; }
    public string ProjectKey { get; set; } = "";
    public string RelativePath { get; set; } = "";
    public string? Symbol { get; set; }
    public string Kind { get; set; } = "";
    public int? StartLine { get; set; }
    public int? EndLine { get; set; }
    public string? GitCommit { get; set; }
    public string Text { get; set; } = "";
    public string EmbeddingJson { get; set; } = "[]";
    public KnowledgeClass? KnowledgeClass { get; set; }
    public string? FactoryProjectId { get; set; }
    public string? DomainPackId { get; set; }
    public string? DomainPackVersion { get; set; }
    public string? TechnologyId { get; set; }
    public string? TechnologyVersion { get; set; }
    public string? SourceType { get; set; }
    public string? DocumentName { get; set; }
    public string? Locator { get; set; }
    public string? ContentHash { get; set; }
    public string? IndexedAt { get; set; }
    public string? RecordState { get; set; }
    public string? Sensitivity { get; set; }
    public string? RequirementKey { get; set; }
}

public sealed class CodeSymbolRecord
{
    public Guid Id { get; set; }
    public string ProjectKey { get; set; } = "";
    public string RelativePath { get; set; } = "";
    public string Kind { get; set; } = "";
    public string Name { get; set; } = "";
    public string? NamespaceName { get; set; }
    public int StartLine { get; set; }
    public int EndLine { get; set; }
    public string? GitCommit { get; set; }
}

public sealed class OrchestrationRun
{
    public Guid Id { get; set; }
    public Guid ProjectId { get; set; }
    public string WorkflowName { get; set; } = "";
    public TaskState State { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
    public string? OutputPath { get; set; }
    public bool WriteApproved { get; set; }
    public int? RequirementSetVersion { get; set; }
    public int? ValidationReportVersion { get; set; }
    public bool ValidationAccepted { get; set; }
}

public sealed class OrchestrationTask
{
    public Guid Id { get; set; }
    public Guid RunId { get; set; }
    public string AgentId { get; set; } = "";
    public TaskState State { get; set; }
    public string InputJson { get; set; } = "{}";
    public string OutputJson { get; set; } = "{}";
    public string? Error { get; set; }
    public int Attempt { get; set; }
    public bool RequiresApproval { get; set; }
    public string? OwnershipPrefix { get; set; }
    public string DependsOnJson { get; set; } = "[]";
    public bool SystemStep { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public sealed class ApprovalRecord
{
    public Guid Id { get; set; }
    public Guid TaskId { get; set; }
    public Guid ProjectId { get; set; }
    public string Approver { get; set; } = "";
    public string? Comment { get; set; }
    public DateTimeOffset ApprovedAt { get; set; }
    public string? Gate { get; set; }
    public string? ArtifactVersion { get; set; }
    public ApprovalDecision? Decision { get; set; }
}

public sealed class AuditEntry
{
    public Guid Id { get; set; }
    public string Actor { get; set; } = "";
    public string Action { get; set; } = "";
    public string Detail { get; set; } = "";
    public DateTimeOffset At { get; set; }
}

public sealed class AiUsageEntry
{
    public Guid Id { get; set; }
    public string Provider { get; set; } = "";
    public string Model { get; set; } = "";
    public string AgentId { get; set; } = "";
    public int InputTokens { get; set; }
    public int OutputTokens { get; set; }
    public decimal EstimatedCostUsd { get; set; }
    public bool UsedFallback { get; set; }
    public DateTimeOffset At { get; set; }
}

public sealed class GeneratedArtifact
{
    public Guid Id { get; set; }
    public Guid ProjectId { get; set; }
    public Guid? TaskId { get; set; }
    public string Kind { get; set; } = "";
    public string Name { get; set; } = "";
    public string Content { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }
}

public sealed class BlueprintRecord
{
    public Guid ProjectId { get; set; }
    public string Json { get; set; } = "{}";
    public bool Approved { get; set; }
    public string? ApprovedBy { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public int Version { get; set; } = 1;
    public string? DocumentKind { get; set; }
}
