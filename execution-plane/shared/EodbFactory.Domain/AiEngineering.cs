namespace EodbFactory.Domain;

public enum EngineeringTaskStatus
{
    Pending = 0,
    Ready = 1,
    Running = 2,
    Succeeded = 3,
    Failed = 4,
    Blocked = 5,
    Cancelled = 6,
    Rejected = 7
}

public enum ReviewSeverity
{
    Critical = 0,
    High = 1,
    Medium = 2,
    Low = 3,
    Informational = 4
}

public enum CorrectionOutcome
{
    Applied = 0,
    Rejected = 1,
    LimitReached = 2,
    Failed = 3,
    Skipped = 4
}

public sealed class AgentTaskContract
{
    public Guid TaskId { get; set; }
    public Guid WorkflowId { get; set; }
    public Guid ProjectId { get; set; }
    public string AgentId { get; set; } = "";
    public string TaskType { get; set; } = "";
    public string? ConfirmedDomainId { get; set; }
    public string? ConfirmedDomainVersion { get; set; }
    public string? TechnologyId { get; set; }
    public string? TechnologyVersion { get; set; }
    public List<string> RequirementIds { get; set; } = [];
    public string? ContextBundleId { get; set; }
    public List<string> PermittedKnowledgeClasses { get; set; } = [];
    public List<string> InputConstraints { get; set; } = [];
    public string ExpectedOutputSchema { get; set; } = "{}";
    public int TokenBudget { get; set; } = 4000;
    public int MaxRetries { get; set; } = 1;
    public int TimeoutSeconds { get; set; } = 120;
    public EngineeringTaskStatus ExecutionStatus { get; set; } = EngineeringTaskStatus.Pending;
    public string CorrelationId { get; set; } = "";
}

public sealed class AgentTaskResult
{
    public Guid TaskId { get; set; }
    public string AgentId { get; set; } = "";
    public EngineeringTaskStatus ResultStatus { get; set; }
    public List<string> StructuredFindings { get; set; } = [];
    public List<string> RequirementReferences { get; set; } = [];
    public List<string> EvidenceReferences { get; set; } = [];
    public List<string> ProposedActions { get; set; } = [];
    public List<string> Warnings { get; set; } = [];
    public List<string> UnresolvedQuestions { get; set; } = [];
    public double? Confidence { get; set; }
    public string ValidationState { get; set; } = "unvalidated";
    public string? Error { get; set; }
    public string? PayloadJson { get; set; }
}

public sealed class EngineeringGraphNode
{
    public string TaskType { get; set; } = "";
    public string AgentId { get; set; } = "";
    public List<string> DependsOn { get; set; } = [];
    public string? OwnershipPrefix { get; set; }
    public bool RequiresApprovedUpstream { get; set; } = true;
}

public sealed class GenerationPlanComponent
{
    public string ComponentId { get; set; } = "";
    public string ComponentType { get; set; } = "";
    public string Description { get; set; } = "";
    public List<string> RequirementReferences { get; set; } = [];
    public List<string> ArchitectureReferences { get; set; } = [];
    public List<string> DomainEvidenceReferences { get; set; } = [];
    public string? TechnologyCapability { get; set; }
    public List<string> Dependencies { get; set; } = [];
    public List<string> PlannedFilePaths { get; set; } = [];
    public string GenerationStatus { get; set; } = "planned";
}

public sealed class GenerationPlan
{
    public Guid PlanId { get; set; }
    public Guid ProjectId { get; set; }
    public Guid WorkflowId { get; set; }
    public string CorrelationId { get; set; } = "";
    public string? DomainPackId { get; set; }
    public string? DomainPackVersion { get; set; }
    public string? TechnologyPackId { get; set; }
    public string? TechnologyPackVersion { get; set; }
    public string? CapabilityId { get; set; }
    public bool Approved { get; set; }
    public List<string> AcceptedRequirementIds { get; set; } = [];
    public List<GenerationPlanComponent> Components { get; set; } = [];
    public List<string> UnsupportedCapabilities { get; set; } = [];
    public List<string> ExpectedTests { get; set; } = [];
    public List<string> ValidationCriteria { get; set; } = [];
    public List<string> Warnings { get; set; } = [];
    public DateTimeOffset CreatedAt { get; set; }
}

public sealed class CodeReviewFinding
{
    public Guid FindingId { get; set; }
    public ReviewSeverity Severity { get; set; }
    public string Category { get; set; } = "";
    public string RelativePath { get; set; } = "";
    public string? Symbol { get; set; }
    public int? StartLine { get; set; }
    public int? EndLine { get; set; }
    public string Explanation { get; set; } = "";
    public string? RequirementReference { get; set; }
    public string Evidence { get; set; } = "";
    public string SuggestedRemediation { get; set; } = "";
    public string ReviewStatus { get; set; } = "open";
}

public sealed class CodeReviewReport
{
    public Guid ReportId { get; set; }
    public Guid ProjectId { get; set; }
    public Guid RunId { get; set; }
    public string CorrelationId { get; set; } = "";
    public string AgentId { get; set; } = "security-review";
    public bool FilesModified { get; set; }
    public bool SelfApprovedCorrection { get; set; }
    public List<CodeReviewFinding> Findings { get; set; } = [];
    public DateTimeOffset CreatedAt { get; set; }
}

public sealed class CorrectionLimits
{
    public int MaxAttemptsPerGeneration { get; set; } = 2;
    public int MaxFilesChangedPerCorrection { get; set; } = 3;
    public int MaxTotalFilesChanged { get; set; } = 6;
    public long MaxGeneratedOutputBytes { get; set; } = 2_000_000;
    public int MaxBuildTestSeconds { get; set; } = 120;
}

public sealed class CorrectionProposal
{
    public Guid ProposalId { get; set; }
    public Guid RunId { get; set; }
    public Guid ProjectId { get; set; }
    public string FailureEvidence { get; set; } = "";
    public string FailureSource { get; set; } = "";
    public List<string> TargetRelativePaths { get; set; } = [];
    public string Description { get; set; } = "";
    public Dictionary<string, string> FilePatches { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public bool RemovesTests { get; set; }
    public bool ChangesArchitecture { get; set; }
    public bool ChangesRequirements { get; set; }
    public bool ChangesDomain { get; set; }
    public bool ChangesTechnology { get; set; }
    public bool Authorized { get; set; }
}

public sealed class CorrectionAttemptRecord
{
    public Guid Id { get; set; }
    public Guid ProjectId { get; set; }
    public Guid RunId { get; set; }
    public Guid? FindingId { get; set; }
    public Guid ProposalId { get; set; }
    public int AttemptNumber { get; set; }
    public string Actor { get; set; } = "";
    public string Detail { get; set; } = "";
    public CorrectionOutcome Outcome { get; set; }
    public string CorrelationId { get; set; } = "";
    public DateTimeOffset At { get; set; }
}

public sealed class ReviewFindingRecord
{
    public Guid Id { get; set; }
    public Guid ProjectId { get; set; }
    public Guid RunId { get; set; }
    public Guid? TaskId { get; set; }
    public string Severity { get; set; } = "";
    public string Category { get; set; } = "";
    public string RelativePath { get; set; } = "";
    public string? Symbol { get; set; }
    public int? StartLine { get; set; }
    public int? EndLine { get; set; }
    public string Summary { get; set; } = "";
    public string Detail { get; set; } = "";
    public string Status { get; set; } = "open";
    public string CorrelationId { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }
}

public sealed class SelfCorrectionResult
{
    public CorrectionOutcome Outcome { get; set; }
    public int AttemptNumber { get; set; }
    public List<string> ModifiedFiles { get; set; } = [];
    public string Detail { get; set; } = "";
    public bool RebuildExecuted { get; set; }
    public bool RebuildSucceeded { get; set; }
    public string? RebuildOutput { get; set; }
    public CorrectionAttemptRecord? Attempt { get; set; }
}

public sealed class ModelRoutingDecision
{
    public string TaskType { get; set; } = "";
    public string AgentId { get; set; } = "";
    public string SelectedProvider { get; set; } = "";
    public string SelectedModel { get; set; } = "";
    public string Reason { get; set; } = "";
    public bool RoutingImplemented { get; set; }
    public List<string> Limitations { get; set; } = [];
}

public sealed class AiEngineeringOptions
{
    public int MaxParallelTasks { get; set; } = 2;
    public int MaxRetries { get; set; } = 1;
    public int ModelRequestTimeoutSeconds { get; set; } = 60;
    public int TaskTimeoutSeconds { get; set; } = 180;
    public int MaxModelCallsPerWorkflow { get; set; } = 40;
    public int MaxGenerationsPerWorkflow { get; set; } = 1;
    public CorrectionLimits Correction { get; set; } = new();
}

public interface IAgentContractValidator
{
    void EnsureValid(AgentTaskContract contract);
    void EnsureValidResult(AgentTaskContract contract, AgentTaskResult result);
}

public interface IGenerationPlanBuilder
{
    GenerationPlan Build(GenerationPlanRequest request);
}

public sealed class GenerationPlanRequest
{
    public Guid ProjectId { get; set; }
    public Guid WorkflowId { get; set; }
    public string CorrelationId { get; set; } = "";
    public ArchitectureBlueprint? Architecture { get; set; }
    public IReadOnlyList<RequirementRecord> Requirements { get; set; } = [];
    public string? DomainPackId { get; set; }
    public string? DomainPackVersion { get; set; }
    public string? TechnologyPackId { get; set; }
    public string? TechnologyPackVersion { get; set; }
    public bool ArchitectureApproved { get; set; }
}

public interface ICodeReviewService
{
    CodeReviewReport Review(CodeReviewRequest request);
}

public sealed class CodeReviewRequest
{
    public Guid ProjectId { get; set; }
    public Guid RunId { get; set; }
    public string CorrelationId { get; set; } = "";
    public string OutputPath { get; set; } = "";
    public ArchitectureBlueprint? Architecture { get; set; }
    public GenerationPlan? Plan { get; set; }
    public IReadOnlyList<RequirementRecord> Requirements { get; set; } = [];
}

public interface ISelfCorrectionEngine
{
    SelfCorrectionResult Apply(SelfCorrectionRequest request);
}

public sealed class SelfCorrectionRequest
{
    public Guid ProjectId { get; set; }
    public Guid RunId { get; set; }
    public string CorrelationId { get; set; } = "";
    public string GeneratedProjectRoot { get; set; } = "";
    public string FactoryGeneratedRoot { get; set; } = "";
    public CorrectionProposal Proposal { get; set; } = new();
    public int PriorAttempts { get; set; }
    public int PriorFilesChanged { get; set; }
    public CorrectionLimits Limits { get; set; } = new();
    public bool Rebuild { get; set; } = true;
    public string Actor { get; set; } = "platform.self-correction";
}

public interface IModelRouter
{
    ModelRoutingDecision Route(string taskType, string agentId, int contextCharacters, bool requiresStructuredOutput);
}

public interface IEngineeringCollaborationService
{
    Task<EngineeringCollaborationResult> ExecuteAsync(EngineeringCollaborationRequest request, CancellationToken cancellationToken);
}

public sealed class EngineeringCollaborationRequest
{
    public Guid ProjectId { get; set; }
    public Guid WorkflowId { get; set; }
    public string CorrelationId { get; set; } = "";
    public string? ConfirmedDomainId { get; set; }
    public string? ConfirmedDomainVersion { get; set; }
    public string? TechnologyId { get; set; }
    public string? TechnologyVersion { get; set; }
    public ArchitectureBlueprint? Architecture { get; set; }
    public IReadOnlyList<RequirementRecord> Requirements { get; set; } = [];
    public bool ArchitectureApproved { get; set; }
    public bool FailArchitecture { get; set; }
    public bool InjectInvalidOutput { get; set; }
    public string? InvalidAgentId { get; set; }
}

public sealed class EngineeringCollaborationResult
{
    public string CorrelationId { get; set; } = "";
    public EngineeringTaskStatus Status { get; set; }
    public List<AgentTaskResult> TaskResults { get; set; } = [];
    public GenerationPlan? Plan { get; set; }
    public List<string> BlockedTasks { get; set; } = [];
    public List<string> Warnings { get; set; } = [];
    public string Detail { get; set; } = "";
}
