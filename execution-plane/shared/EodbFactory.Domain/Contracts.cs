using System.Text.Json;

namespace EodbFactory.Domain;

public static class FactoryJson
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    public static string Serialize<T>(T value) => JsonSerializer.Serialize(value, Options);

    public static T Deserialize<T>(string json) =>
        JsonSerializer.Deserialize<T>(json, Options) ?? throw new InvalidOperationException("JSON payload was empty.");
}

public sealed class ParsedSymbol
{
    public string Kind { get; set; } = "";
    public string Name { get; set; } = "";
    public string? NamespaceName { get; set; }
    public int StartLine { get; set; }
    public int EndLine { get; set; }
    public string Text { get; set; } = "";
}

public sealed class IndexRequest
{
    public string ProjectKey { get; set; } = "";
    public string? RelativeSubpath { get; set; }
    public List<string> RelativeFiles { get; set; } = [];
    public int MaxFiles { get; set; } = 200;
}

public sealed class IndexResult
{
    public int FilesRead { get; set; }
    public int Symbols { get; set; }
    public int Chunks { get; set; }
    public List<string> Skipped { get; set; } = [];
}

public sealed class KnowledgeQuery
{
    public string Text { get; set; } = "";
    public string? ProjectKey { get; set; }
    public int Limit { get; set; } = 20;
    public KnowledgeClass? KnowledgeClass { get; set; }
    public Guid? FactoryProjectId { get; set; }
    public string? DomainPackId { get; set; }
    public string? DomainPackVersion { get; set; }
    public string? TechnologyId { get; set; }
    public string? TechnologyVersion { get; set; }
    public string? SourceType { get; set; }
    public string? DocumentName { get; set; }
    public string? RequirementKey { get; set; }
    public IReadOnlyList<string>? RepositoryKeys { get; set; }
    public bool RequireConfirmedDomain { get; set; }

    public bool UsesIsolation() =>
        KnowledgeClass is not null ||
        FactoryProjectId is not null ||
        RepositoryKeys is not null ||
        RequireConfirmedDomain ||
        !string.IsNullOrWhiteSpace(DomainPackId) ||
        !string.IsNullOrWhiteSpace(DomainPackVersion) ||
        !string.IsNullOrWhiteSpace(TechnologyId) ||
        !string.IsNullOrWhiteSpace(TechnologyVersion) ||
        !string.IsNullOrWhiteSpace(SourceType) ||
        !string.IsNullOrWhiteSpace(DocumentName) ||
        !string.IsNullOrWhiteSpace(RequirementKey);
}

public sealed class SearchHit
{
    public string Origin { get; set; } = "";
    public string ProjectKey { get; set; } = "";
    public string Path { get; set; } = "";
    public string? Symbol { get; set; }
    public int? StartLine { get; set; }
    public int? EndLine { get; set; }
    public string? GitCommit { get; set; }
    public string Snippet { get; set; } = "";
    public double Score { get; set; }
    public Guid? ChunkId { get; set; }
    public string? KnowledgeClass { get; set; }
    public string RetrievalMethod { get; set; } = "";
    public string? DomainPackId { get; set; }
    public string? DomainPackVersion { get; set; }
    public string? TechnologyId { get; set; }
    public string? TechnologyVersion { get; set; }
    public string? FactoryProjectId { get; set; }
    public string? SourceType { get; set; }
    public string? DocumentName { get; set; }
    public string? Locator { get; set; }
    public string? ContentHash { get; set; }
    public string? Reason { get; set; }
}

public sealed class ExtractedSegment
{
    public string Locator { get; set; } = "";
    public string Text { get; set; } = "";
}

public sealed class ExtractedDocument
{
    public string FileName { get; set; } = "";
    public List<ExtractedSegment> Segments { get; set; } = [];
}

public sealed class DraftRequirement
{
    public string Text { get; set; } = "";
    public double Confidence { get; set; }
    public bool Ambiguous { get; set; }
    public string Locator { get; set; } = "";
    public string DocumentName { get; set; } = "";
    public string? LineMarker { get; set; }
}

public sealed class AIRequest
{
    public string AgentId { get; set; } = "";
    public string SystemPrompt { get; set; } = "";
    public string UserPrompt { get; set; } = "";
    public bool ContainsSourceCode { get; set; }
    public int MaxTokens { get; set; } = 400;
}

public sealed class AIResponse
{
    public string Text { get; set; } = "";
    public string Provider { get; set; } = "";
    public string Model { get; set; } = "";
    public int InputTokens { get; set; }
    public int OutputTokens { get; set; }
    public decimal EstimatedCostUsd { get; set; }
    public bool UsedFallback { get; set; }
}

public sealed class SolutionBlueprint
{
    public string StateCode { get; set; } = "";
    public string StateName { get; set; } = "";
    public string TargetFramework { get; set; } = "net10.0";
    public string Database { get; set; } = "sqlite";
    public List<string> Modules { get; set; } = [];
    public List<string> Gaps { get; set; } = [];
    public List<string> Statuses { get; set; } = ["Draft", "Submitted", "UnderReview"];
    public string Sql { get; set; } = "";
    public List<PlannedEndpoint> Endpoints { get; set; } = [];
    public List<SearchHit> Provenance { get; set; } = [];
    public bool Approved { get; set; }
    public string ImplementedSlice { get; set; } = "investor-application";
}

public sealed class PlannedEndpoint
{
    public string Method { get; set; } = "POST";
    public string Path { get; set; } = "";
    public string Purpose { get; set; } = "";
}

public sealed class EodbModuleSource
{
    public string ProjectKey { get; set; } = "";
    public string Path { get; set; } = "";
    public string Symbol { get; set; } = "";
    public string Note { get; set; } = "";
}

public sealed class EodbModule
{
    public string Key { get; set; } = "";
    public string Name { get; set; } = "";
    public string Commonality { get; set; } = "";
    public List<string> Keywords { get; set; } = [];
    public List<EodbModuleSource> Sources { get; set; } = [];
}

public sealed class ModuleMatch
{
    public EodbModule Module { get; set; } = new();
    public double Score { get; set; }
}

public sealed class AgentDefinition
{
    public string AgentId { get; set; } = "";
    public string AgentName { get; set; } = "";
    public string Description { get; set; } = "";
    public List<string> Capabilities { get; set; } = [];
    public JsonSchemaDocument InputSchema { get; set; } = new();
    public JsonSchemaDocument OutputSchema { get; set; } = new();
    public List<string> AllowedTools { get; set; } = [];
    public List<string> KnowledgeScopes { get; set; } = [];
    public int MaxInputCharacters { get; set; } = 100000;
    public int TimeoutSeconds { get; set; } = 120;
}

public sealed class JsonSchemaDocument
{
    public string Type { get; set; } = "object";
    public List<string> Required { get; set; } = [];
    public Dictionary<string, JsonSchemaProperty> Properties { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}

public sealed class JsonSchemaProperty
{
    public string Type { get; set; } = "string";
}

public sealed class AgentExecutionResult
{
    public string OutputJson { get; set; } = "{}";
    public bool RequiresApproval { get; set; }
}

public sealed class SourceProjectEntry
{
    public string Key { get; set; } = "";
    public string State { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public string RootPath { get; set; } = "";
    public string GitCommit { get; set; } = "";
    public string Branch { get; set; } = "";
    public bool ReadOnly { get; set; } = true;
}

public interface IFactoryStore
{
    Task<FactoryProject> AddProjectAsync(FactoryProject project, CancellationToken cancellationToken);
    Task<FactoryProject?> GetProjectAsync(Guid id, CancellationToken cancellationToken);
    Task<IReadOnlyList<FactoryProject>> ListProjectsAsync(CancellationToken cancellationToken);
    Task UpdateProjectAsync(FactoryProject project, CancellationToken cancellationToken);
    Task AddDocumentAsync(RequirementDocument document, CancellationToken cancellationToken);
    Task<IReadOnlyList<RequirementDocument>> ListDocumentsAsync(Guid projectId, CancellationToken cancellationToken);
    Task SaveRequirementsAsync(Guid projectId, IReadOnlyList<RequirementRecord> requirements, IReadOnlyList<TraceLink> links, CancellationToken cancellationToken);
    Task<IReadOnlyList<RequirementRecord>> ListRequirementsAsync(Guid projectId, CancellationToken cancellationToken);
    Task<IReadOnlyList<TraceLink>> ListTraceLinksAsync(Guid projectId, CancellationToken cancellationToken);
    Task<RequirementRecord> ReviewStatementAsync(Guid projectId, string requirementKey, string decision, string? note, CancellationToken cancellationToken);
    Task SaveRunAsync(OrchestrationRun run, IReadOnlyList<OrchestrationTask> tasks, CancellationToken cancellationToken);
    Task<OrchestrationRun?> GetRunAsync(Guid id, CancellationToken cancellationToken);
    Task<IReadOnlyList<OrchestrationRun>> ListRunsAsync(Guid? projectId, CancellationToken cancellationToken);
    Task UpdateRunAsync(OrchestrationRun run, CancellationToken cancellationToken);
    Task<IReadOnlyList<OrchestrationTask>> GetTasksAsync(Guid runId, CancellationToken cancellationToken);
    Task<OrchestrationTask?> GetTaskAsync(Guid taskId, CancellationToken cancellationToken);
    Task UpdateTaskAsync(OrchestrationTask task, CancellationToken cancellationToken);
    Task AddApprovalAsync(ApprovalRecord record, CancellationToken cancellationToken);
    Task<IReadOnlyList<ApprovalRecord>> ListApprovalsAsync(Guid projectId, CancellationToken cancellationToken);
    Task InvalidateApprovalsAsync(Guid projectId, IReadOnlyList<string> gates, CancellationToken cancellationToken);
    Task ReplaceValidationResultsAsync(Guid projectId, Guid runId, IReadOnlyList<ValidationResult> results, CancellationToken cancellationToken);
    Task<IReadOnlyList<ValidationResult>> ListValidationResultsAsync(Guid projectId, Guid? runId, CancellationToken cancellationToken);
    Task AddAuditAsync(AuditEntry entry, CancellationToken cancellationToken);
    Task<IReadOnlyList<AuditEntry>> ListAuditsAsync(int limit, CancellationToken cancellationToken);
    Task AddAiUsageAsync(AiUsageEntry entry, CancellationToken cancellationToken);
    Task ReplaceIndexedAsync(string projectKey, IReadOnlyCollection<string>? exactPaths, string? pathPrefix, IReadOnlyList<KnowledgeChunk> chunks, IReadOnlyList<CodeSymbolRecord> symbols, CancellationToken cancellationToken);
    Task<IReadOnlyList<KnowledgeChunk>> ListChunksAsync(string? projectKey, CancellationToken cancellationToken);
    Task SaveKnowledgeChunkAsync(KnowledgeChunk chunk, CancellationToken cancellationToken);
    Task<IReadOnlyList<CodeSymbolRecord>> ListSymbolsAsync(string? projectKey, string? name, CancellationToken cancellationToken);
    Task AddArtifactAsync(GeneratedArtifact artifact, CancellationToken cancellationToken);
    Task<IReadOnlyList<GeneratedArtifact>> ListArtifactsAsync(Guid projectId, CancellationToken cancellationToken);
    Task SaveBlueprintAsync(BlueprintRecord record, CancellationToken cancellationToken);
    Task<BlueprintRecord?> GetBlueprintAsync(Guid projectId, CancellationToken cancellationToken);
    Task AddReviewFindingAsync(ReviewFindingRecord finding, CancellationToken cancellationToken);
    Task<IReadOnlyList<ReviewFindingRecord>> ListReviewFindingsAsync(Guid projectId, Guid? runId, CancellationToken cancellationToken);
    Task AddCorrectionAttemptAsync(CorrectionAttemptRecord attempt, CancellationToken cancellationToken);
    Task<IReadOnlyList<CorrectionAttemptRecord>> ListCorrectionAttemptsAsync(Guid projectId, Guid? runId, CancellationToken cancellationToken);
    Task ReplaceIntegrationRequirementsAsync(Guid projectId, IReadOnlyList<IntegrationRequirementRecord> records, CancellationToken cancellationToken);
    Task<IReadOnlyList<IntegrationRequirementRecord>> ListIntegrationRequirementsAsync(Guid projectId, CancellationToken cancellationToken);
}

public interface IAIModelProvider
{
    string Name { get; }
    Task<AIResponse> GenerateAsync(AIRequest request, CancellationToken cancellationToken);
}

public interface IModuleCatalog
{
    IReadOnlyList<EodbModule> Modules { get; }
    EodbModule? Find(string key);
    IReadOnlyList<ModuleMatch> Match(string text, int limit = 3);
}

public interface IKnowledgeSearch
{
    Task<IReadOnlyList<SearchHit>> SearchAsync(KnowledgeQuery query, CancellationToken cancellationToken);
}

public interface ICSharpParser
{
    IReadOnlyList<ParsedSymbol> Parse(string source, bool signaturesOnly);
}

public interface ISourceIndexer
{
    Task<IndexResult> IndexAsync(IndexRequest request, CancellationToken cancellationToken);
}

public interface IDocumentIntelligence
{
    Task<ExtractedDocument> ExtractAsync(string path, CancellationToken cancellationToken);
}

public interface IRequirementExtractor
{
    IReadOnlyList<DraftRequirement> Extract(ExtractedDocument document);
}

public interface IRequirementPipeline
{
    Task<RequirementAnalysis> AnalyzeProjectAsync(Guid projectId, CancellationToken cancellationToken);
}

public sealed class RequirementAnalysis
{
    public List<RequirementRecord> Requirements { get; set; } = [];
    public List<TraceLink> Links { get; set; } = [];
}

public interface IProjectGenerator
{
    Task<string> GenerateAsync(SolutionBlueprint blueprint, CancellationToken cancellationToken);
}

public interface IAgentRuntime
{
    IReadOnlyList<AgentDefinition> Definitions { get; }
    Task<bool> HealthCheckAsync(CancellationToken cancellationToken);
    Task<AgentExecutionResult> ExecuteAsync(OrchestrationTask task, Guid projectId, CancellationToken cancellationToken);
}

public interface IOrchestrator
{
    Task<OrchestrationRun> StartAsync(Guid projectId, string workflowName, CancellationToken cancellationToken);
    Task<OrchestrationRun> ApproveAsync(Guid taskId, string approver, string? comment, CancellationToken cancellationToken);
    Task<OrchestrationRun?> GetAsync(Guid runId, CancellationToken cancellationToken);
}

public interface ISourceManifest
{
    IReadOnlyList<SourceProjectEntry> Projects { get; }
    SourceProjectEntry? Find(string key);
}

public interface IMcpHost
{
    object ListTools();
    Task<object> CallAsync(string name, JsonElement arguments, CancellationToken cancellationToken);
}
