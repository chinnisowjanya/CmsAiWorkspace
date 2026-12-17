namespace EodbFactory.Domain;

public sealed class ContextBudgetOptions
{
    public int MaxCharacters { get; set; } = 8000;

    public void EnsureValid()
    {
        if (MaxCharacters < 200)
        {
            throw new InvalidOperationException("Context:MaxCharacters must be at least 200.");
        }
    }
}

public static class ContextSize
{
    public const string TokenEstimate = "ceil(characters / 4)";

    public static int Measure(string? text) => text?.Length ?? 0;

    public static int Evidence(SearchHit hit) =>
        Measure(hit.Snippet) + Measure(hit.Path) + Measure(hit.Symbol) + Measure(hit.ContentHash) +
        Measure(hit.DocumentName) + Measure(hit.Locator) + Measure(hit.KnowledgeClass) + 16;

    public static int Fact(ContextFact fact) =>
        Measure(fact.Text) + Measure(fact.RequirementKey) + Measure(fact.SourceDocument) + Measure(fact.SourceLocator) + 16;

    public static int Tokens(int characters) => characters <= 0 ? 0 : (characters + 3) / 4;
}

public sealed class ContextRequest
{
    public Guid ProjectId { get; set; }
    public string AgentId { get; set; } = "";
    public string? TaskId { get; set; }
    public string? TaskText { get; set; }
    public int? MaxCharacters { get; set; }
    public bool UsePilotEodbScope { get; set; }
    public string? TechnologyId { get; set; }
    public string? TechnologyVersion { get; set; }
    public IReadOnlyList<string>? RepositoryKeys { get; set; }
}

public sealed class ContextBundle
{
    public Guid Id { get; set; }
    public string? TaskId { get; set; }
    public string AgentId { get; set; } = "";
    public Guid ProjectId { get; set; }
    public string? DomainPackId { get; set; }
    public string? DomainPackVersion { get; set; }
    public string? TechnologyId { get; set; }
    public string? TechnologyVersion { get; set; }
    public List<string> RequirementReferences { get; set; } = [];
    public List<ContextFact> ApprovedFacts { get; set; } = [];
    public List<ContextFact> Unresolved { get; set; } = [];
    public List<ContextFact> NotApproved { get; set; } = [];
    public List<SearchHit> Evidence { get; set; } = [];
    public List<ContextExclusion> Exclusions { get; set; } = [];
    public List<ContextConflict> Conflicts { get; set; } = [];
    public List<string> PermittedClasses { get; set; } = [];
    public int BudgetCharacters { get; set; }
    public int UsedCharacters { get; set; }
    public int EstimatedTokens { get; set; }
    public string TokenEstimate { get; set; } = ContextSize.TokenEstimate;
    public DateTimeOffset CreatedAt { get; set; }
}

public sealed class ContextFact
{
    public string RequirementKey { get; set; } = "";
    public string? StatementStatus { get; set; }
    public string Text { get; set; } = "";
    public string SourceDocument { get; set; } = "";
    public string SourceLocator { get; set; } = "";
    public bool Approved { get; set; }
    public bool Unresolved { get; set; }
}

public sealed class ContextExclusion
{
    public string Category { get; set; } = "";
    public string Reason { get; set; } = "";
    public int Count { get; set; }
}

public sealed class ContextConflict
{
    public string Symbol { get; set; } = "";
    public string Path { get; set; } = "";
    public List<string> EvidenceKeys { get; set; } = [];
    public string Note { get; set; } = "Retrieved sources disagree. The score did not select a winner.";
}

public interface IContextAssembler
{
    Task<ContextBundle> AssembleAsync(ContextRequest request, CancellationToken cancellationToken);
}

public sealed class KnowledgeRegistrationRequest
{
    public KnowledgeClass KnowledgeClass { get; set; }
    public Guid? FactoryProjectId { get; set; }
    public string Text { get; set; } = "";
    public string? DocumentName { get; set; }
    public string? Locator { get; set; }
    public string? DomainPackId { get; set; }
    public string? DomainPackVersion { get; set; }
    public string? TechnologyId { get; set; }
    public string? TechnologyVersion { get; set; }
    public string? Symbol { get; set; }
    public string? RequirementKey { get; set; }
    public string? SourceType { get; set; }
    public string? Sensitivity { get; set; }
    public int? StartLine { get; set; }
    public int? EndLine { get; set; }
}

public sealed class KnowledgeRegistration
{
    public Guid Id { get; set; }
    public string Action { get; set; } = "";
    public string ContentHash { get; set; } = "";
    public string KnowledgeClass { get; set; } = "";
}

public sealed class KnowledgeIngestReport
{
    public int Created { get; set; }
    public int Unchanged { get; set; }
    public int Superseded { get; set; }
    public int SkippedSecrets { get; set; }
    public List<string> Failures { get; set; } = [];
}

public interface IKnowledgeIngestion
{
    Task<KnowledgeRegistration> RegisterAsync(KnowledgeRegistrationRequest request, CancellationToken cancellationToken);
    Task<KnowledgeIngestReport> IngestProjectDocumentsAsync(Guid projectId, CancellationToken cancellationToken);
}
