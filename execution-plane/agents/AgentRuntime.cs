using System.Text.Json;
using EodbFactory.Context;
using EodbFactory.Domain;
using EodbFactory.DomainDiscovery;
using EodbFactory.DomainPacks;
using EodbFactory.Generation;
using EodbFactory.Requirements;
using EodbFactory.Validation;

namespace EodbFactory.Agents;

public sealed class AgentRuntime : IAgentRuntime
{
    private readonly IReadOnlyList<AgentDefinition> _definitions;
    private readonly IFactoryStore _store;
    private readonly IRequirementPipeline _pipeline;
    private readonly IKnowledgeSearch _search;
    private readonly IModuleCatalog _catalog;
    private readonly IProjectGenerator _generator;
    private readonly IAIModelProvider _models;
    private readonly IDomainDiscoveryService _discovery;
    private readonly IContextAssembler _context;
    private readonly IKnowledgeIngestion _ingestion;
    private readonly ContextBudgetOptions _budget;

    public AgentRuntime(
        IReadOnlyList<AgentDefinition> definitions,
        IFactoryStore store,
        IRequirementPipeline pipeline,
        IKnowledgeSearch search,
        IModuleCatalog catalog,
        IProjectGenerator generator,
        IAIModelProvider models,
        IDomainDiscoveryService discovery,
        IContextAssembler context,
        IKnowledgeIngestion ingestion,
        ContextBudgetOptions budget)
    {
        _definitions = definitions;
        _store = store;
        _pipeline = pipeline;
        _search = search;
        _catalog = catalog;
        _generator = generator;
        _models = models;
        _discovery = discovery;
        _context = context;
        _ingestion = ingestion;
        _budget = budget;
    }

    public IReadOnlyList<AgentDefinition> Definitions => _definitions;

    public Task<bool> HealthCheckAsync(CancellationToken cancellationToken)
    {
        var ids = _definitions.Select(definition => definition.AgentId).ToList();
        var healthy = ids.Distinct(StringComparer.Ordinal).Count() == ids.Count &&
                      ids.All(AgentCatalogLoader.HasHandler) &&
                      AgentCatalogLoader.RequiredIds.All(id => ids.Contains(id, StringComparer.Ordinal));
        return Task.FromResult(healthy);
    }

    public async Task<AgentExecutionResult> ExecuteAsync(OrchestrationTask task, Guid projectId, CancellationToken cancellationToken)
    {
        var definition = _definitions.FirstOrDefault(item => item.AgentId == task.AgentId);
        if (definition is not null)
        {
            JsonSchemaValidator.Ensure(task.InputJson, definition.InputSchema, task.AgentId + " input");
        }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(definition?.TimeoutSeconds ?? 180));
        var discoveryNeedsConfirmation = false;
        var output = task.AgentId switch
        {
            "requirement-extraction" => await ExtractAsync(projectId, timeout.Token),
            "business-analyst" => await SummariseAsync(projectId, timeout.Token),
            "domain-intelligence" => await DomainAsync(projectId, timeout.Token),
            "domain-discovery" => await DiscoverDomainAsync(projectId, value => discoveryNeedsConfirmation = value, timeout.Token),
            "source-discovery" => await DiscoverAsync(projectId, timeout.Token),
            "reusable-module" => await MapModulesAsync(projectId, timeout.Token),
            "solution-architect" => await ArchitectAsync(projectId, timeout.Token),
            "database-architect" => Database(),
            "backend-developer" => Backend(),
            "frontend-developer" => Frontend(),
            "api-integration" => ApiContract(),
            "workflow-developer" => await Workflow(projectId, timeout.Token),
            "documentation" => Documentation(),
            "platform.project-generator" => await GenerateAsync(task, projectId, timeout.Token),
            "qa-testing" => await QaAsync(projectId, timeout.Token),
            "security-review" => await SecurityAsync(task, timeout.Token),
            "devops" => DevOps(),
            _ => throw new InvalidOperationException($"No handler is registered for agent '{task.AgentId}'.")
        };

        if (definition is not null)
        {
            JsonSchemaValidator.Ensure(output, definition.OutputSchema, task.AgentId + " output");
        }

        var narrative = await NarrateAsync(task.AgentId, timeout.Token);
        using var document = JsonDocument.Parse(output);
        var withNarrative = new Dictionary<string, object?>();
        foreach (var property in document.RootElement.EnumerateObject())
        {
            withNarrative[property.Name] = JsonSerializer.Deserialize<object>(property.Value.GetRawText(), FactoryJson.Options);
        }

        withNarrative["narrative"] = narrative.Text;
        var bundle = await _context.AssembleAsync(new ContextRequest
        {
            ProjectId = projectId,
            AgentId = task.AgentId,
            TaskId = task.Id.ToString("D"),
            TaskText = await ContextTaskTextAsync(projectId, task.AgentId, cancellationToken),
            MaxCharacters = Math.Min(_budget.MaxCharacters, definition?.MaxInputCharacters ?? _budget.MaxCharacters),
            UsePilotEodbScope = true
        }, cancellationToken);
        withNarrative["context"] = JsonSerializer.Deserialize<JsonElement>(FactoryJson.Serialize(bundle), FactoryJson.Options);
        await _store.AddAiUsageAsync(new AiUsageEntry
        {
            Id = Guid.NewGuid(),
            Provider = narrative.Provider,
            Model = narrative.Model,
            AgentId = task.AgentId,
            InputTokens = narrative.InputTokens,
            OutputTokens = narrative.OutputTokens,
            EstimatedCostUsd = narrative.EstimatedCostUsd,
            UsedFallback = narrative.UsedFallback,
            At = DateTimeOffset.UtcNow
        }, cancellationToken);

        return new AgentExecutionResult
        {
            OutputJson = FactoryJson.Serialize(withNarrative),
            RequiresApproval = task.AgentId == "solution-architect" || discoveryNeedsConfirmation
        };
    }

    private async Task<string> ContextTaskTextAsync(Guid projectId, string agentId, CancellationToken cancellationToken)
    {
        var requirements = await _store.ListRequirementsAsync(projectId, cancellationToken);
        var text = string.Join('\n', requirements
            .Where(StatementAssessor.IsGenerationInput)
            .Where(record => !KnowledgeText.ContainsSecret(record.Text))
            .Take(8)
            .Select(record => record.Text));
        return string.IsNullOrWhiteSpace(text) ? agentId : text;
    }

    private async Task<string> ExtractAsync(Guid projectId, CancellationToken cancellationToken)
    {
        await _ingestion.IngestProjectDocumentsAsync(projectId, cancellationToken);
        var analysis = await _pipeline.AnalyzeProjectAsync(projectId, cancellationToken);
        return FactoryJson.Serialize(new
        {
            requirements = analysis.Requirements.Select(record => new
            {
                record.RequirementKey,
                record.Text,
                record.Classification,
                record.ModuleKey,
                record.Confidence,
                record.Ambiguous,
                record.GapReason,
                record.SourceDocument,
                record.SourceLocator,
                statementStatus = record.StatementStatus is null ? null : StatementStatusParser.Format(record.StatementStatus.Value),
                record.StatementRuleId,
                record.StatementBasis,
                record.StatementEvidence,
                record.ClarificationNeeded,
                record.EvidenceRequirementKey,
                statementReview = record.StatementReview is null ? null : StatementReviewParser.Format(record.StatementReview.Value),
                universalKind = record.UniversalKind is null ? null : UniversalKindParser.Format(record.UniversalKind.Value),
                record.DomainPackId,
                record.DomainPackVersion,
                record.DomainLabel
            })
        });
    }

    private async Task<string> SummariseAsync(Guid projectId, CancellationToken cancellationToken)
    {
        var requirements = await _store.ListRequirementsAsync(projectId, cancellationToken);
        var counted = requirements.Where(StatementAssessor.IsGenerationInput).ToList();
        var counts = counted.GroupBy(record => record.Classification).ToDictionary(group => group.Key, group => group.Count());
        var statuses = requirements.GroupBy(record => record.StatementStatus is null ? "unrecorded" : StatementStatusParser.Format(record.StatementStatus.Value))
            .ToDictionary(group => group.Key, group => group.Count());
        return FactoryJson.Serialize(new
        {
            summary = $"{counted.Count} requirements classified from uploaded documents.",
            classifications = counts,
            statementStatuses = statuses,
            universalKinds = requirements.GroupBy(record => record.UniversalKind is null ? "unrecorded" : UniversalKindParser.Format(record.UniversalKind.Value))
                .ToDictionary(group => group.Key, group => group.Count())
        });
    }

    private async Task<string> DomainAsync(Guid projectId, CancellationToken cancellationToken)
    {
        var requirements = await _store.ListRequirementsAsync(projectId, cancellationToken);
        var eligible = requirements.Where(StatementAssessor.IsGenerationInput).ToList();
        var keys = eligible.Select(record => record.ModuleKey).Where(key => !string.IsNullOrWhiteSpace(key)).Distinct().ToList();
        var modules = keys.Select(key => _catalog.Find(key!)).Where(module => module is not null).Select(module => new
        {
            module!.Key,
            module.Name,
            module.Commonality,
            sources = module.Sources.Select(source => new { source.ProjectKey, source.Path, source.Symbol, source.Note })
        });
        return FactoryJson.Serialize(new { modules });
    }

    private async Task<string> DiscoverAsync(Guid projectId, CancellationToken cancellationToken)
    {
        var requirements = await _store.ListRequirementsAsync(projectId, cancellationToken);
        var hits = new List<SearchHit>();
        foreach (var requirement in requirements.Where(StatementAssessor.IsGenerationInput).Take(12))
        {
            var found = await _search.SearchAsync(new KnowledgeQuery { Text = requirement.Text, Limit = 4 }, cancellationToken);
            hits.AddRange(found);
        }

        var distinct = hits
            .GroupBy(hit => hit.ProjectKey + "|" + hit.Path + "|" + hit.Symbol)
            .Select(group => group.OrderByDescending(hit => hit.Score).First())
            .Take(20)
            .ToList();
        return FactoryJson.Serialize(new { hits = distinct });
    }

    private async Task<string> MapModulesAsync(Guid projectId, CancellationToken cancellationToken)
    {
        var requirements = await _store.ListRequirementsAsync(projectId, cancellationToken);
        var mappings = requirements.Select(record => new
        {
            record.RequirementKey,
            record.ModuleKey,
            record.Classification,
            reusability = record.ModuleKey is null ? "none" : record.Classification == "state-specific" ? "cite" : "pattern",
            record.GapReason,
            statementStatus = record.StatementStatus is null ? null : StatementStatusParser.Format(record.StatementStatus.Value),
            statementReview = record.StatementReview is null ? null : StatementReviewParser.Format(record.StatementReview.Value),
            universalKind = record.UniversalKind is null ? null : UniversalKindParser.Format(record.UniversalKind.Value),
            record.DomainPackId,
            record.DomainLabel
        });
        return FactoryJson.Serialize(new { mappings, gaps = requirements.Where(record => record.GapReason is not null).Select(record => record.RequirementKey) });
    }

    private async Task<string> ArchitectAsync(Guid projectId, CancellationToken cancellationToken)
    {
        var project = await _store.GetProjectAsync(projectId, cancellationToken)
            ?? throw new InvalidOperationException("Project was not found.");
        var requirements = await _store.ListRequirementsAsync(projectId, cancellationToken);
        var eligible = requirements.Where(StatementAssessor.IsGenerationInput).ToList();
        var hits = await _search.SearchAsync(new KnowledgeQuery { Text = "department approval investor registration common application form", Limit = 8 }, cancellationToken);
        var blueprint = new SolutionBlueprint
        {
            StateCode = project.StateCode,
            StateName = project.StateName,
            Modules = eligible.Select(record => record.ModuleKey).Where(key => !string.IsNullOrWhiteSpace(key)).Distinct().Cast<string>().ToList(),
            Gaps = eligible.Where(record => record.GapReason is not null).Select(record => record.RequirementKey + ": " + record.GapReason).ToList(),
            Provenance = hits.Take(8).ToList(),
            Approved = false,
            Sql = DatabaseScript.InvestorApplication(),
            Endpoints =
            [
                new PlannedEndpoint { Method = "POST", Path = "/api/investor-applications", Purpose = "Submit an investor application" },
                new PlannedEndpoint { Method = "GET", Path = "/api/investor-applications/{id}", Purpose = "Read an investor application" }
            ]
        };
        await _store.SaveBlueprintAsync(new BlueprintRecord
        {
            ProjectId = projectId,
            Json = FactoryJson.Serialize(blueprint),
            Approved = false,
            UpdatedAt = DateTimeOffset.UtcNow
        }, cancellationToken);
        return FactoryJson.Serialize(new
        {
            blueprint,
            statementReview = requirements.Select(record => new
            {
                record.RequirementKey,
                statementStatus = record.StatementStatus is null ? null : StatementStatusParser.Format(record.StatementStatus.Value),
                statementReview = record.StatementReview is null ? null : StatementReviewParser.Format(record.StatementReview.Value),
                record.ClarificationNeeded,
                universalKind = record.UniversalKind is null ? null : UniversalKindParser.Format(record.UniversalKind.Value),
                record.DomainPackId,
                record.DomainLabel
            })
        });
    }

    private static string Database() => FactoryJson.Serialize(new { sql = DatabaseScript.InvestorApplication() });

    private static string Backend() => FactoryJson.Serialize(new
    {
        services = new[] { "InvestorApplicationRules" },
        note = "Validation only. No state fee formula is included."
    });

    private static string Frontend() => FactoryJson.Serialize(new
    {
        pages = new[] { "Index", "Apply" },
        technology = "ASP.NET Core Razor Pages"
    });

    private static string ApiContract() => FactoryJson.Serialize(new
    {
        endpoints = new[]
        {
            new { method = "POST", path = "/api/investor-applications" },
            new { method = "GET", path = "/api/investor-applications/{id}" }
        }
    });

    private async Task<string> Workflow(Guid projectId, CancellationToken cancellationToken)
    {
        var requirements = await _store.ListRequirementsAsync(projectId, cancellationToken);
        var statuses = new List<string> { "Draft", "Submitted", "UnderReview" };
        if (requirements.Where(StatementAssessor.IsGenerationInput).Any(record => record.Text.Contains("reject", StringComparison.OrdinalIgnoreCase)))
        {
            statuses.Add("Rejected");
        }

        return FactoryJson.Serialize(new { statuses });
    }

    private static string Documentation() => FactoryJson.Serialize(new
    {
        sections = new[] { "Purpose", "Implemented slice", "Provenance", "Run" }
    });

    private async Task<string> GenerateAsync(OrchestrationTask task, Guid projectId, CancellationToken cancellationToken)
    {
        var stored = await _store.GetBlueprintAsync(projectId, cancellationToken)
            ?? throw new InvalidOperationException("No blueprint is stored for this project.");
        if (!stored.Approved)
        {
            throw new InvalidOperationException("Refusing to generate files before the blueprint is approved.");
        }

        var blueprint = FactoryJson.Deserialize<SolutionBlueprint>(stored.Json);
        blueprint.Approved = true;
        var tasks = await _store.GetTasksAsync(task.RunId, cancellationToken);
        var sql = ReadProperty(tasks, "database-architect", "sql");
        if (!string.IsNullOrWhiteSpace(sql))
        {
            blueprint.Sql = sql;
        }

        var statuses = ReadArray(tasks, "workflow-developer", "statuses");
        if (statuses.Count > 0)
        {
            blueprint.Statuses = statuses;
        }

        InvestorGenerationAdmission.EnsureAdmitted(
            EodbDomainPack.DomainId,
            InvestorGenerationAdmission.DotNetPackId,
            blueprint.ImplementedSlice);
        var path = await _generator.GenerateAsync(blueprint, cancellationToken);
        await _store.AddArtifactAsync(new GeneratedArtifact
        {
            Id = Guid.NewGuid(),
            ProjectId = projectId,
            TaskId = task.Id,
            Kind = "project",
            Name = path,
            Content = path,
            CreatedAt = DateTimeOffset.UtcNow
        }, cancellationToken);
        return FactoryJson.Serialize(new { outputPath = path, implementedSlice = blueprint.ImplementedSlice });
    }

    private async Task<string> QaAsync(Guid projectId, CancellationToken cancellationToken)
    {
        var links = await _store.ListTraceLinksAsync(projectId, cancellationToken);
        var cases = links.Select(link => link.TestCaseKey).Where(key => !string.IsNullOrWhiteSpace(key)).Distinct().ToList();
        if (cases.Count == 0)
        {
            cases.Add("TC-investor-name-required");
        }

        return FactoryJson.Serialize(new { testCases = cases });
    }

    private async Task<string> SecurityAsync(OrchestrationTask task, CancellationToken cancellationToken)
    {
        var tasks = await _store.GetTasksAsync(task.RunId, cancellationToken);
        var path = ReadProperty(tasks, "platform.project-generator", "outputPath");
        var findings = string.IsNullOrWhiteSpace(path) ? ["Generated path was missing."] : SecretScan.ScanDirectory(path).ToList();
        if (findings.Count > 0)
        {
            throw new InvalidOperationException("Security review found secret-shaped content: " + string.Join(", ", findings));
        }

        return FactoryJson.Serialize(new { findings });
    }

    private static string DevOps() => FactoryJson.Serialize(new
    {
        deployment = "No deployment was performed. A person must approve any release outside this machine. The factory has no production credentials."
    });

    private async Task<string> DiscoverDomainAsync(Guid projectId, Action<bool> confirmation, CancellationToken cancellationToken)
    {
        var view = await _discovery.StartAsync(projectId, cancellationToken);
        confirmation(view.ConfirmationStatus == ConfirmationStatus.Pending);
        return FactoryJson.Serialize(new
        {
            discoveryStatus = DiscoveryStatusParser.Format(view.DiscoveryStatus),
            confirmationStatus = ConfirmationStatusParser.Format(view.ConfirmationStatus),
            packAvailability = PackAvailabilityParser.Format(view.PackAvailability),
            view.Confidence,
            view.DetectedDomainId,
            view.DetectedSubdomain,
            view.CandidatePackId,
            view.CandidatePackVersion,
            alternatives = view.Alternatives,
            evidence = view.Evidence,
            view.Reason,
            generation = view.Generation,
            identityVerified = false
        });
    }

    private async Task<AIResponse> NarrateAsync(string agentId, CancellationToken cancellationToken)
    {
        return await _models.GenerateAsync(new AIRequest
        {
            AgentId = agentId,
            SystemPrompt = "You are an EODB factory agent. Do not invent requirements, procedure names, fees, or source code. Statement status is only Explicit, Inferred, Suggested, or Unresolved. Universal kind is not a domain module. Do not treat a suggestion as an approved requirement. Domain discovery does not approve a domain or authorize generation.",
            UserPrompt = $"Agent {agentId} finished a tool-backed step. Write two sentences that say the structured output is authoritative and must be cited from provenance.",
            ContainsSourceCode = false,
            MaxTokens = 120
        }, cancellationToken);
    }

    private static string? ReadProperty(IReadOnlyList<OrchestrationTask> tasks, string agentId, string property)
    {
        var task = tasks.FirstOrDefault(item => item.AgentId == agentId && item.State == TaskState.Completed);
        if (task is null || string.IsNullOrWhiteSpace(task.OutputJson))
        {
            return null;
        }

        using var document = JsonDocument.Parse(task.OutputJson);
        return document.RootElement.TryGetProperty(property, out var value) ? value.GetString() : null;
    }

    private static List<string> ReadArray(IReadOnlyList<OrchestrationTask> tasks, string agentId, string property)
    {
        var task = tasks.FirstOrDefault(item => item.AgentId == agentId && item.State == TaskState.Completed);
        if (task is null)
        {
            return [];
        }

        using var document = JsonDocument.Parse(task.OutputJson);
        if (!document.RootElement.TryGetProperty(property, out var value) || value.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        return value.EnumerateArray().Select(item => item.GetString() ?? "").Where(item => item.Length > 0).ToList();
    }
}
