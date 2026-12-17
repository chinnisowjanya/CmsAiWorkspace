namespace EodbFactory.Domain;

public enum ValidationStageStatus
{
    Passed = 0,
    Failed = 1,
    Skipped = 2,
    Unimplemented = 3
}

public static class ValidationStageStatusParser
{
    public static string Format(ValidationStageStatus status) => status switch
    {
        ValidationStageStatus.Passed => nameof(ValidationStageStatus.Passed),
        ValidationStageStatus.Failed => nameof(ValidationStageStatus.Failed),
        ValidationStageStatus.Skipped => nameof(ValidationStageStatus.Skipped),
        ValidationStageStatus.Unimplemented => nameof(ValidationStageStatus.Unimplemented),
        _ => throw new InvalidOperationException($"Validation stage status '{status}' is invalid.")
    };

    public static ValidationStageStatus Parse(string? text) => text switch
    {
        nameof(ValidationStageStatus.Passed) => ValidationStageStatus.Passed,
        nameof(ValidationStageStatus.Failed) => ValidationStageStatus.Failed,
        nameof(ValidationStageStatus.Skipped) => ValidationStageStatus.Skipped,
        nameof(ValidationStageStatus.Unimplemented) => ValidationStageStatus.Unimplemented,
        _ => throw new InvalidOperationException($"Validation stage status '{text}' is invalid.")
    };

    public static ValidationStageStatus? ParseStored(string? text) =>
        string.IsNullOrWhiteSpace(text) ? null : Parse(text);
}

public static class ValidationStages
{
    public const int Count = 11;

    public static readonly string[] Names =
    [
        "requirement-completeness",
        "architecture-consistency",
        "database-consistency",
        "api-contract",
        "code-quality",
        "unit-tests",
        "integration-tests",
        "security-checks",
        "dependency-checks",
        "build-validation",
        "generated-artifact-validation"
    ];
}

public sealed class ValidationResult
{
    public Guid Id { get; set; }
    public Guid ProjectId { get; set; }
    public Guid RunId { get; set; }
    public int StageNumber { get; set; }
    public string StageName { get; set; } = "";
    public ValidationStageStatus Status { get; set; }
    public string Detail { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }
}

public sealed class ValidationReport
{
    public Guid ProjectId { get; set; }
    public Guid RunId { get; set; }
    public int ReportVersion { get; set; } = 1;
    public IReadOnlyList<ValidationResult> Stages { get; set; } = [];
    public bool HasFailures => Stages.Any(stage => stage.Status == ValidationStageStatus.Failed);
    public bool HasSkippedOrUnimplemented =>
        Stages.Any(stage => stage.Status is ValidationStageStatus.Skipped or ValidationStageStatus.Unimplemented);
}

public sealed class ValidationEvaluationRequest
{
    public Guid ProjectId { get; set; }
    public Guid RunId { get; set; }
    public string? OutputPath { get; set; }
    public string? GeneratedRoot { get; set; }
    public ArchitectureBlueprint? Architecture { get; set; }
    public SolutionBlueprint? PilotBlueprint { get; set; }
    public IReadOnlyList<RequirementRecord> Requirements { get; set; } = [];
    public bool SolutionWasGenerated { get; set; }
    public bool RunUnitTests { get; set; }
}

public interface IValidationReporter
{
    Task<ValidationReport> EvaluateAsync(ValidationEvaluationRequest request, CancellationToken cancellationToken);
}

public enum ApprovalDecision
{
    Approved = 0,
    Rejected = 1,
    Invalidated = 2
}

public static class ApprovalDecisionParser
{
    public static string Format(ApprovalDecision decision) => decision switch
    {
        ApprovalDecision.Approved => nameof(ApprovalDecision.Approved),
        ApprovalDecision.Rejected => nameof(ApprovalDecision.Rejected),
        ApprovalDecision.Invalidated => nameof(ApprovalDecision.Invalidated),
        _ => throw new InvalidOperationException($"Approval decision '{decision}' is invalid.")
    };

    public static ApprovalDecision Parse(string? text) => text switch
    {
        nameof(ApprovalDecision.Approved) => ApprovalDecision.Approved,
        nameof(ApprovalDecision.Rejected) => ApprovalDecision.Rejected,
        nameof(ApprovalDecision.Invalidated) => ApprovalDecision.Invalidated,
        null or "" => ApprovalDecision.Approved,
        _ => throw new InvalidOperationException($"Approval decision '{text}' is invalid.")
    };

    public static ApprovalDecision? ParseStored(string? text) =>
        string.IsNullOrWhiteSpace(text) ? ApprovalDecision.Approved : Parse(text);
}

public static class ApprovalGates
{
    public const string Domain = "domain";
    public const string Requirements = "requirements";
    public const string Architecture = "architecture";
    public const string Write = "write";
    public const string Correction = "correction";
    public const string Acceptance = "acceptance";
}
