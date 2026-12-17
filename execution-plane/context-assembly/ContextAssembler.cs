using EodbFactory.Domain;

namespace EodbFactory.Context;

public static class AgentKnowledgeAccess
{
    public static IReadOnlyList<KnowledgeClass> ClassesFor(string agentId) => agentId switch
    {
        "requirement-extraction" => [KnowledgeClass.Document],
        "business-analyst" => [KnowledgeClass.Document, KnowledgeClass.Domain],
        "domain-discovery" => [KnowledgeClass.Document],
        "domain-intelligence" => [KnowledgeClass.Domain],
        "source-discovery" => [KnowledgeClass.Implementation, KnowledgeClass.Domain],
        "reusable-module" => [KnowledgeClass.Document, KnowledgeClass.Domain],
        "solution-architect" => [KnowledgeClass.Document, KnowledgeClass.Domain, KnowledgeClass.Technology],
        "database-architect" => [KnowledgeClass.Document, KnowledgeClass.Technology],
        "backend-developer" => [KnowledgeClass.Technology],
        "frontend-developer" => [KnowledgeClass.Technology],
        "api-integration" => [KnowledgeClass.Technology],
        "workflow-developer" => [KnowledgeClass.Document, KnowledgeClass.Technology],
        "documentation" => [KnowledgeClass.Document, KnowledgeClass.Technology],
        "qa-testing" => [KnowledgeClass.Document, KnowledgeClass.Technology],
        "security-review" => [KnowledgeClass.Technology],
        "devops" => [KnowledgeClass.Technology],
        "platform.project-generator" => [KnowledgeClass.Document, KnowledgeClass.Technology],
        "platform.code-review" => [KnowledgeClass.Technology],
        "platform.build-validate" => [KnowledgeClass.Technology],
        "platform.self-correction" => [KnowledgeClass.Technology],
        _ => []
    };

    public static bool IsKnown(string agentId) => ClassesFor(agentId).Count > 0;
}

public sealed class ContextAssembler : IContextAssembler
{
    private readonly IKnowledgeSearch _search;
    private readonly IFactoryStore _store;
    private readonly IDomainDiscoveryService _discovery;
    private readonly ContextBudgetOptions _budget;

    public ContextAssembler(
        IKnowledgeSearch search,
        IFactoryStore store,
        IDomainDiscoveryService discovery,
        ContextBudgetOptions budget)
    {
        _search = search;
        _store = store;
        _discovery = discovery;
        _budget = budget;
    }

    public async Task<ContextBundle> AssembleAsync(ContextRequest request, CancellationToken cancellationToken)
    {
        if (request.ProjectId == Guid.Empty)
        {
            throw new ArgumentException("Project id is required.");
        }

        if (!AgentKnowledgeAccess.IsKnown(request.AgentId))
        {
            throw new ArgumentException("Agent is not registered for context assembly.");
        }

        _budget.EnsureValid();
        var requested = request.MaxCharacters ?? _budget.MaxCharacters;
        if (requested < 1)
        {
            throw new ArgumentException("Context budget must be positive.");
        }

        var classes = AgentKnowledgeAccess.ClassesFor(request.AgentId);
        var exclusions = new List<ContextExclusion>();
        foreach (KnowledgeClass knowledgeClass in Enum.GetValues<KnowledgeClass>())
        {
            if (!classes.Contains(knowledgeClass))
            {
                Add(exclusions, KnowledgeClassParser.Format(knowledgeClass), "Not permitted for this agent.", 1);
            }
        }

        var domain = await DomainScopeAsync(request, classes, exclusions, cancellationToken);
        var technology = TechnologyScope(request, classes, exclusions);
        var technologyId = technology.TechnologyId;
        var technologyVersion = technology.TechnologyVersion;

        var hits = new List<SearchHit>();
        var taskText = request.TaskText?.Trim() ?? "";
        if (taskText.Length == 0)
        {
            Add(exclusions, "retrieval", "No task text was supplied, so retrieval was not run.", 1);
        }
        else
        {
            foreach (var knowledgeClass in classes)
            {
                if (knowledgeClass == KnowledgeClass.Domain && domain.PackId is null)
                {
                    continue;
                }

                if (knowledgeClass == KnowledgeClass.Technology && technologyId is null)
                {
                    continue;
                }

                IReadOnlyList<string>? repositories = null;
                if (knowledgeClass == KnowledgeClass.Implementation)
                {
                    repositories = request.UsePilotEodbScope ? null : request.RepositoryKeys ?? [];
                    if (repositories is { Count: 0 })
                    {
                        Add(exclusions, "Implementation", "No authorized repositories are registered for this project.", 1);
                    }
                }

                var found = await _search.SearchAsync(new KnowledgeQuery
                {
                    Text = taskText,
                    Limit = 12,
                    KnowledgeClass = knowledgeClass,
                    FactoryProjectId = knowledgeClass == KnowledgeClass.Document ? request.ProjectId : null,
                    DomainPackId = knowledgeClass == KnowledgeClass.Domain ? domain.PackId : null,
                    DomainPackVersion = knowledgeClass == KnowledgeClass.Domain ? domain.PackVersion : null,
                    RequireConfirmedDomain = knowledgeClass == KnowledgeClass.Domain && !request.UsePilotEodbScope,
                    TechnologyId = knowledgeClass == KnowledgeClass.Technology ? technologyId : null,
                    TechnologyVersion = knowledgeClass == KnowledgeClass.Technology ? technologyVersion : null,
                    RepositoryKeys = repositories
                }, cancellationToken);
                hits.AddRange(found);
            }
        }

        var secretHits = hits.Where(hit => KnowledgeText.ContainsSecret(hit.Snippet) || KnowledgeText.ContainsSecret(hit.Symbol)).ToList();
        Add(exclusions, "secret", "A retrieved item contained a secret marker and was omitted.", secretHits.Count);
        var visible = Dedup(hits.Except(secretHits));
        var facts = await FactsAsync(request, exclusions, cancellationToken);
        var max = Math.Min(requested, _budget.MaxCharacters);
        var used = 0;
        var includedFacts = new List<ContextFact>();
        var budgetOmissions = 0;
        foreach (var fact in facts)
        {
            var size = ContextSize.Fact(fact);
            if (used + size > max)
            {
                budgetOmissions++;
                continue;
            }

            used += size;
            includedFacts.Add(fact);
        }

        var includedHits = new List<SearchHit>();
        foreach (var hit in visible.OrderByDescending(hit => ConflictPriority(hit, visible)).ThenByDescending(hit => hit.Score))
        {
            var size = ContextSize.Evidence(hit);
            if (used + size > max)
            {
                budgetOmissions++;
                continue;
            }

            used += size;
            includedHits.Add(hit);
        }

        Add(exclusions, "budget", "The item did not fit in the context budget and was omitted with its citation.", budgetOmissions);
        var included = includedHits.ToHashSet();
        return new ContextBundle
        {
            Id = Guid.NewGuid(),
            TaskId = request.TaskId,
            AgentId = request.AgentId,
            ProjectId = request.ProjectId,
            DomainPackId = domain.PackId,
            DomainPackVersion = domain.PackVersion,
            TechnologyId = technologyId,
            TechnologyVersion = technologyVersion,
            RequirementReferences = includedFacts.Select(fact => fact.RequirementKey).Where(key => key.Length > 0).Distinct().ToList(),
            ApprovedFacts = includedFacts.Where(fact => fact.Approved).ToList(),
            Unresolved = includedFacts.Where(fact => fact.Unresolved).ToList(),
            NotApproved = includedFacts.Where(fact => !fact.Approved && !fact.Unresolved).ToList(),
            Evidence = includedHits,
            Exclusions = exclusions,
            Conflicts = ConflictsOf(visible, included),
            PermittedClasses = classes.Select(KnowledgeClassParser.Format).ToList(),
            BudgetCharacters = max,
            UsedCharacters = used,
            EstimatedTokens = ContextSize.Tokens(used),
            CreatedAt = DateTimeOffset.UtcNow
        };
    }

    private async Task<(string? PackId, string? PackVersion)> DomainScopeAsync(
        ContextRequest request,
        IReadOnlyList<KnowledgeClass> classes,
        List<ContextExclusion> exclusions,
        CancellationToken cancellationToken)
    {
        if (!classes.Contains(KnowledgeClass.Domain))
        {
            return (null, null);
        }

        if (request.UsePilotEodbScope)
        {
            return ("eodb", "1.0.0");
        }

        var current = await _discovery.GetCurrentAsync(request.ProjectId, cancellationToken);
        if (current is { ConfirmationStatus: ConfirmationStatus.Confirmed } &&
            !string.IsNullOrWhiteSpace(current.ConfirmedPackId) &&
            !string.IsNullOrWhiteSpace(current.ConfirmedPackVersion))
        {
            return (current.ConfirmedPackId, current.ConfirmedPackVersion);
        }

        Add(exclusions, "Domain", "Domain is not confirmed. Domain-pack knowledge is not used as a fallback.", 1);
        return (null, null);
    }

    private static (string? TechnologyId, string? TechnologyVersion) TechnologyScope(
        ContextRequest request,
        IReadOnlyList<KnowledgeClass> classes,
        List<ContextExclusion> exclusions)
    {
        if (!classes.Contains(KnowledgeClass.Technology))
        {
            return (null, null);
        }

        if (!string.IsNullOrWhiteSpace(request.TechnologyId))
        {
            var version = string.IsNullOrWhiteSpace(request.TechnologyVersion) ? null : request.TechnologyVersion.Trim();
            return (request.TechnologyId.Trim(), version);
        }

        if (request.UsePilotEodbScope)
        {
            return ("dotnet", "1.0.0");
        }

        Add(exclusions, "Technology", "No technology is selected. Technology knowledge was not retrieved.", 1);
        return (null, null);
    }

    private async Task<List<ContextFact>> FactsAsync(ContextRequest request, List<ContextExclusion> exclusions, CancellationToken cancellationToken)
    {
        var mode = FactMode(request.AgentId);
        if (mode == RequirementFacts.None)
        {
            return [];
        }

        var records = await _store.ListRequirementsAsync(request.ProjectId, cancellationToken);
        var facts = new List<ContextFact>();
        var withheld = 0;
        var redacted = 0;
        foreach (var record in records.OrderBy(item => item.RequirementKey, StringComparer.Ordinal))
        {
            var secret = KnowledgeText.ContainsSecret(record.Text);
            var accepted = record.StatementReview == StatementReviewState.Accepted;
            var suggested = record.StatementStatus is StatementStatus.Suggested or StatementStatus.Inferred && !accepted;
            if (secret)
            {
                redacted++;
            }

            if (mode == RequirementFacts.Generation && suggested && !secret)
            {
                withheld++;
                continue;
            }

            var unresolved = !secret && record.StatementStatus == StatementStatus.Unresolved;
            var approved = !secret && !unresolved && !suggested &&
                           (record.StatementStatus is null or StatementStatus.Explicit || accepted);
            facts.Add(new ContextFact
            {
                RequirementKey = record.RequirementKey,
                StatementStatus = record.StatementStatus is null ? null : StatementStatusParser.Format(record.StatementStatus.Value),
                Text = secret ? "[redacted]" : record.Text,
                SourceDocument = KnowledgeText.PublicReference(record.SourceDocument),
                SourceLocator = record.SourceLocator,
                Approved = approved,
                Unresolved = unresolved
            });
        }

        Add(exclusions, "secret", "A requirement contained a secret marker and its text was redacted.", redacted);
        Add(exclusions, "statement", "Suggested or inferred text was withheld because it is not an approved fact.", withheld);
        return facts;
    }

    private static RequirementFacts FactMode(string agentId) => agentId switch
    {
        "business-analyst" or "solution-architect" => RequirementFacts.Labeled,
        "platform.project-generator" or "qa-testing" or "workflow-developer" or "documentation" or
            "database-architect" or "reusable-module" or "domain-intelligence" => RequirementFacts.Generation,
        _ => RequirementFacts.None
    };

    private static int ConflictPriority(SearchHit hit, IReadOnlyList<SearchHit> hits)
    {
        if (string.IsNullOrWhiteSpace(hit.Symbol))
        {
            return 0;
        }

        var siblings = hits.Where(item => item.Symbol == hit.Symbol && item.Path == hit.Path).Select(item => item.Snippet).Distinct(StringComparer.Ordinal).Count();
        return siblings > 1 ? 1 : 0;
    }

    private static List<SearchHit> Dedup(IEnumerable<SearchHit> hits) =>
        hits.OrderByDescending(hit => hit.Score)
            .ThenBy(hit => hit.Origin, StringComparer.Ordinal)
            .GroupBy(hit => hit.Origin + "|" + hit.Path + "|" + (hit.Symbol ?? "") + "|" + (hit.ContentHash ?? hit.Snippet))
            .Select(group => group.First())
            .ToList();

    private static List<ContextConflict> ConflictsOf(IReadOnlyList<SearchHit> hits, HashSet<SearchHit> included)
    {
        var conflicts = new List<ContextConflict>();
        foreach (var group in hits.Where(hit => !string.IsNullOrWhiteSpace(hit.Symbol)).GroupBy(hit => hit.Symbol + "|" + hit.Path))
        {
            if (group.Select(hit => hit.Snippet).Distinct(StringComparer.Ordinal).Count() < 2)
            {
                continue;
            }

            var omitted = group.Any(hit => !included.Contains(hit));
            conflicts.Add(new ContextConflict
            {
                Symbol = group.First().Symbol ?? "",
                Path = group.First().Path,
                EvidenceKeys = group.Select(EvidenceKey).Distinct(StringComparer.Ordinal).ToList(),
                Note = omitted
                    ? "Retrieved sources disagree. The score did not select a winner. Part of the evidence was omitted because the context budget was full."
                    : "Retrieved sources disagree. The score did not select a winner."
            });
        }

        return conflicts;
    }

    private static string EvidenceKey(SearchHit hit) =>
        (hit.ChunkId?.ToString("D") ?? hit.Origin) + "|" + hit.Path + "|" + (hit.Symbol ?? "");

    private static void Add(List<ContextExclusion> exclusions, string category, string reason, int count)
    {
        if (count <= 0)
        {
            return;
        }

        var existing = exclusions.FirstOrDefault(item => item.Category == category && item.Reason == reason);
        if (existing is null)
        {
            exclusions.Add(new ContextExclusion { Category = category, Reason = reason, Count = count });
            return;
        }

        existing.Count += count;
    }

    private enum RequirementFacts
    {
        None = 0,
        Labeled = 1,
        Generation = 2
    }
}
