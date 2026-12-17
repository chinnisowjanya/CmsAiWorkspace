using System.Text.Json;
using EodbFactory.AiEngineering;
using EodbFactory.Context;
using EodbFactory.Domain;
using EodbFactory.DomainDiscovery;
using EodbFactory.DomainPacks;
using EodbFactory.Generation;
using EodbFactory.Orchestration;
using EodbFactory.Requirements;
using EodbFactory.TechnologyPacks;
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
    private readonly IGenericApplicationScaffoldGenerator _scaffoldGenerator;
    private readonly IAIModelProvider _models;
    private readonly IDomainDiscoveryService _discovery;
    private readonly IContextAssembler _context;
    private readonly IKnowledgeIngestion _ingestion;
    private readonly ITechnologyPackRegistry _technologies;
    private readonly ITechnologyCompatibilityService _compatibility;
    private readonly IArchitecturePlanner _planner;
    private readonly IValidationReporter _validation;
    private readonly ICodeReviewService _codeReview;
    private readonly ISelfCorrectionEngine _correction;
    private readonly IGenerationPlanBuilder _plans;
    private readonly AiEngineeringOptions _engineering;
    private readonly string _generatedRoot;
    private readonly ContextBudgetOptions _budget;

    public AgentRuntime(
        IReadOnlyList<AgentDefinition> definitions,
        IFactoryStore store,
        IRequirementPipeline pipeline,
        IKnowledgeSearch search,
        IModuleCatalog catalog,
        IProjectGenerator generator,
        IGenericApplicationScaffoldGenerator scaffoldGenerator,
        IAIModelProvider models,
        IDomainDiscoveryService discovery,
        IContextAssembler context,
        IKnowledgeIngestion ingestion,
        ITechnologyPackRegistry technologies,
        ITechnologyCompatibilityService compatibility,
        IArchitecturePlanner planner,
        IValidationReporter validation,
        ICodeReviewService codeReview,
        ISelfCorrectionEngine correction,
        IGenerationPlanBuilder plans,
        AiEngineeringOptions engineering,
        string generatedRoot,
        ContextBudgetOptions budget)
    {
        _definitions = definitions;
        _store = store;
        _pipeline = pipeline;
        _search = search;
        _catalog = catalog;
        _generator = generator;
        _scaffoldGenerator = scaffoldGenerator;
        _models = models;
        _discovery = discovery;
        _context = context;
        _ingestion = ingestion;
        _technologies = technologies;
        _compatibility = compatibility;
        _planner = planner;
        _validation = validation;
        _codeReview = codeReview;
        _correction = correction;
        _plans = plans;
        _engineering = engineering;
        _generatedRoot = generatedRoot;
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
            "solution-architect" => await ArchitectAsync(task, projectId, timeout.Token),
            "database-architect" => await DatabaseAsync(task, projectId, timeout.Token),
            "backend-developer" => Backend(),
            "frontend-developer" => Frontend(),
            "api-integration" => ApiContract(),
            "workflow-developer" => await Workflow(projectId, timeout.Token),
            "documentation" => Documentation(),
            "platform.generation-approval" => await GenerationApprovalAsync(task, projectId, timeout.Token),
            "platform.project-generator" => await GenerateAsync(task, projectId, timeout.Token),
            "platform.code-review" => await CodeReviewAsync(task, projectId, timeout.Token),
            "platform.build-validate" => await BuildValidateAsync(task, projectId, timeout.Token),
            "platform.self-correction" => await SelfCorrectionAsync(task, projectId, timeout.Token),
            "qa-testing" => await QaAsync(projectId, timeout.Token),
            "security-review" => await SecurityAsync(task, timeout.Token),
            "devops" => DevOps(),
            "platform.acceptance" => await AcceptanceAsync(task, projectId, timeout.Token),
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
        if (AgentKnowledgeAccess.IsKnown(task.AgentId))
        {
            var universal = await IsUniversalAsync(task.RunId, cancellationToken);
            var bundle = await _context.AssembleAsync(new ContextRequest
            {
                ProjectId = projectId,
                AgentId = task.AgentId,
                TaskId = task.Id.ToString("D"),
                TaskText = await ContextTaskTextAsync(projectId, task.AgentId, cancellationToken),
                MaxCharacters = Math.Min(_budget.MaxCharacters, definition?.MaxInputCharacters ?? _budget.MaxCharacters),
                // Pilot workflow keeps EODB-scoped context. Universal uses confirmed discovery scope.
                UsePilotEodbScope = !universal
            }, cancellationToken);
            withNarrative["context"] = JsonSerializer.Deserialize<JsonElement>(FactoryJson.Serialize(bundle), FactoryJson.Options);
        }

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
            RequiresApproval = task.RequiresApproval || task.AgentId == "solution-architect" || discoveryNeedsConfirmation
        };
    }

    private async Task<bool> IsUniversalAsync(Guid runId, CancellationToken cancellationToken)
    {
        var run = await _store.GetRunAsync(runId, cancellationToken)
            ?? throw new InvalidOperationException("Run was not found.");
        return run.WorkflowName.Equals(WorkflowCatalog.UniversalDocumentToProject, StringComparison.OrdinalIgnoreCase);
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
        var discovery = await _discovery.GetCurrentAsync(projectId, cancellationToken);
        if (discovery is { ConfirmationStatus: ConfirmationStatus.Confirmed } &&
            !string.Equals(discovery.ConfirmedDomainId, EodbDomainPack.DomainId, StringComparison.OrdinalIgnoreCase))
        {
            return FactoryJson.Serialize(new { modules = Array.Empty<object>(), note = "Confirmed domain is not eodb. EODB catalogue modules are not returned." });
        }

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

    private async Task<string> ArchitectAsync(OrchestrationTask task, Guid projectId, CancellationToken cancellationToken)
    {
        var project = await _store.GetProjectAsync(projectId, cancellationToken)
            ?? throw new InvalidOperationException("Project was not found.");
        var requirements = await _store.ListRequirementsAsync(projectId, cancellationToken);
        var eligible = requirements.Where(StatementAssessor.IsGenerationInput).ToList();
        var hits = await _search.SearchAsync(new KnowledgeQuery { Text = "department approval investor registration common application form", Limit = 8 }, cancellationToken);
        var technology = _technologies.Require(DotNetTechnologyPack.TechnologyId, DotNetTechnologyPack.Version);
        if (await IsUniversalAsync(task.RunId, cancellationToken))
        {
            var discovery = await _discovery.GetCurrentAsync(projectId, cancellationToken);
            var confirmed = discovery is { ConfirmationStatus: ConfirmationStatus.Confirmed };
            var architecture = _planner.Plan(new ArchitecturePlanningRequest
            {
                ProjectId = projectId,
                JurisdictionCode = project.StateCode,
                DisplayName = project.StateName,
                ConfirmedDomainId = discovery?.ConfirmedDomainId ?? discovery?.DetectedDomainId,
                ConfirmedPackVersion = discovery?.ConfirmedPackVersion,
                DomainConfirmed = confirmed,
                Requirements = requirements,
                Provenance = hits,
                RequestedTechnologyPackId = technology.Manifest.TechnologyId,
                RequestedTechnologyPackVersion = technology.Manifest.Version
            });
            await _store.SaveBlueprintAsync(new BlueprintRecord
            {
                ProjectId = projectId,
                Json = FactoryJson.Serialize(architecture),
                Approved = false,
                DocumentKind = ArchitectureBlueprint.DocumentKind,
                Version = 1,
                UpdatedAt = DateTimeOffset.UtcNow
            }, cancellationToken);
            return FactoryJson.Serialize(new
            {
                blueprint = architecture,
                filesWritten = false,
                domainPack = new { id = architecture.DomainId, version = architecture.PackVersion },
                technologyPack = new
                {
                    technology.Manifest.TechnologyId,
                    technology.Manifest.Version,
                    maturity = TechnologyPackMaturityParser.Format(technology.Manifest.Maturity)
                },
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

        var compatibility = _compatibility.Evaluate(new TechnologyCompatibilityRequest
        {
            DomainPackId = EodbDomainPack.DomainId,
            DomainPackVersion = EodbDomainPack.Version,
            DomainConfirmed = true,
            TechnologyPackId = technology.Manifest.TechnologyId,
            TechnologyPackVersion = technology.Manifest.Version,
            CapabilityId = DotNetTechnologyPack.InvestorCapabilityId
        });
        var selection = _compatibility.InspectSelection(new TechnologyCompatibilityRequest
        {
            DomainPackId = EodbDomainPack.DomainId,
            DomainPackVersion = EodbDomainPack.Version,
            DomainConfirmed = true,
            TechnologyPackId = technology.Manifest.TechnologyId,
            TechnologyPackVersion = technology.Manifest.Version,
            CapabilityId = DotNetTechnologyPack.InvestorCapabilityId
        });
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
            DocumentKind = "SolutionBlueprint",
            UpdatedAt = DateTimeOffset.UtcNow
        }, cancellationToken);
        return FactoryJson.Serialize(new
        {
            blueprint,
            domainPack = new { id = EodbDomainPack.DomainId, version = EodbDomainPack.Version },
            technologyPack = new
            {
                technology.Manifest.TechnologyId,
                technology.Manifest.Name,
                technology.Manifest.Version,
                maturity = TechnologyPackMaturityParser.Format(technology.Manifest.Maturity),
                capabilities = technology.Capabilities.Select(capability => new
                {
                    capability.Id,
                    status = TechnologyCapabilityStatusParser.Format(capability.Status),
                    capability.ImplementationComponent
                })
            },
            technologySelection = new
            {
                selection.RequestedTechnologyId,
                selection.SelectedTechnologyId,
                selection.SelectedVersion,
                selection.SelectedArchitecturePattern,
                selection.SelectedDatabase,
                selection.RequiredCapabilities,
                selection.UnsupportedCapabilities,
                selection.Rationale,
                selection.SelectionGeneratesProject
            },
            compatibility = new
            {
                status = TechnologyCompatibilityStatusParser.Format(compatibility.Status),
                compatibility.GenerationMayProceed,
                compatibility.HumanApprovalRequired,
                compatibility.Reasons
            },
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

    private async Task<string> DatabaseAsync(OrchestrationTask task, Guid projectId, CancellationToken cancellationToken)
    {
        if (await IsUniversalAsync(task.RunId, cancellationToken))
        {
            var stored = await _store.GetBlueprintAsync(projectId, cancellationToken);
            if (stored is not null &&
                (string.Equals(stored.DocumentKind, ArchitectureBlueprint.DocumentKind, StringComparison.Ordinal) ||
                 stored.Json.Contains("ArchitectureBlueprint", StringComparison.Ordinal)))
            {
                var architecture = FactoryJson.Deserialize<ArchitectureBlueprint>(stored.Json);
                return FactoryJson.Serialize(new
                {
                    sql = architecture.Sql,
                    note = string.IsNullOrWhiteSpace(architecture.Sql)
                        ? "No investor SQL is emitted for this domain/slice."
                        : "SQL copied from the approved architecture blueprint."
                });
            }
        }

        return FactoryJson.Serialize(new { sql = DatabaseScript.InvestorApplication() });
    }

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

    private async Task<string> GenerationApprovalAsync(OrchestrationTask task, Guid projectId, CancellationToken cancellationToken)
    {
        var stored = await _store.GetBlueprintAsync(projectId, cancellationToken)
            ?? throw new InvalidOperationException("No blueprint is stored for this project.");
        var run = await _store.GetRunAsync(task.RunId, cancellationToken)
            ?? throw new InvalidOperationException("Run was not found.");
        return FactoryJson.Serialize(new
        {
            gate = ApprovalGates.Write,
            architectureApproved = stored.Approved,
            writeApproved = run.WriteApproved,
            filesWritten = false,
            note = "Write approval is required before the generator may create an output directory."
        });
    }

    private async Task<string> GenerateAsync(OrchestrationTask task, Guid projectId, CancellationToken cancellationToken)
    {
        var stored = await _store.GetBlueprintAsync(projectId, cancellationToken)
            ?? throw new InvalidOperationException("No blueprint is stored for this project.");
        if (!stored.Approved)
        {
            throw new InvalidOperationException("Refusing to generate files before the blueprint is approved.");
        }

        var run = await _store.GetRunAsync(task.RunId, cancellationToken)
            ?? throw new InvalidOperationException("Run was not found.");
        var universal = run.WorkflowName.Equals(WorkflowCatalog.UniversalDocumentToProject, StringComparison.OrdinalIgnoreCase);
        if (universal && !run.WriteApproved)
        {
            throw new InvalidOperationException("Refusing to generate files before write approval.");
        }

        ArchitectureBlueprint? architecture = null;
        SolutionBlueprint blueprint;
        if (string.Equals(stored.DocumentKind, ArchitectureBlueprint.DocumentKind, StringComparison.Ordinal) ||
            stored.Json.Contains("ArchitectureBlueprint", StringComparison.Ordinal))
        {
            architecture = FactoryJson.Deserialize<ArchitectureBlueprint>(stored.Json);
            var isInvestorSlice = architecture.DomainId.Equals(EodbDomainPack.DomainId, StringComparison.OrdinalIgnoreCase) &&
                                  architecture.SliceId.Equals(DotNetTechnologyPack.InvestorCapabilityId, StringComparison.OrdinalIgnoreCase);
            var isScaffoldSlice = architecture.SliceId.Equals(DotNetTechnologyPack.ScaffoldCapabilityId, StringComparison.OrdinalIgnoreCase);

            if (isScaffoldSlice)
            {
                return await GenerateScaffoldAsync(task, projectId, run, architecture, cancellationToken);
            }

            if (!isInvestorSlice)
            {
                var report = await PersistValidationAsync(task, projectId, run, architecture, null, generated: false, runUnitTests: false, cancellationToken);
                return FactoryJson.Serialize(new
                {
                    generated = false,
                    outputPath = (string?)null,
                    implementedSlice = architecture.SliceId,
                    notGenerated = architecture.NotGenerated,
                    reason = "Generation is Unimplemented for this domain/slice. The investor generator was not called.",
                    validationReportVersion = report.ReportVersion,
                    filesWritten = false
                });
            }

            blueprint = Adapt(architecture, projectId);
        }
        else
        {
            blueprint = FactoryJson.Deserialize<SolutionBlueprint>(stored.Json);
        }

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

        var compatibility = _compatibility.Evaluate(new TechnologyCompatibilityRequest
        {
            DomainPackId = architecture?.DomainId ?? EodbDomainPack.DomainId,
            DomainPackVersion = architecture?.PackVersion ?? EodbDomainPack.Version,
            DomainConfirmed = true,
            TechnologyPackId = architecture?.TechnologyPackId ?? DotNetTechnologyPack.TechnologyId,
            TechnologyPackVersion = architecture?.TechnologyPackVersion ?? DotNetTechnologyPack.Version,
            CapabilityId = string.IsNullOrWhiteSpace(blueprint.ImplementedSlice)
                ? DotNetTechnologyPack.InvestorCapabilityId
                : blueprint.ImplementedSlice
        });
        if (!compatibility.GenerationMayProceed)
        {
            throw new InvalidOperationException(string.Join(" ", compatibility.Reasons));
        }

        InvestorGenerationAdmission.EnsureAdmitted(
            architecture?.DomainId ?? EodbDomainPack.DomainId,
            architecture?.TechnologyPackId ?? InvestorGenerationAdmission.DotNetPackId,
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
        run.OutputPath = path;
        await _store.UpdateRunAsync(run, cancellationToken);
        await PersistValidationAsync(task, projectId, run, architecture, blueprint, generated: true, runUnitTests: false, cancellationToken);
        return FactoryJson.Serialize(new
        {
            generated = true,
            outputPath = path,
            implementedSlice = blueprint.ImplementedSlice,
            filesWritten = true
        });
    }

    private async Task<string> GenerateScaffoldAsync(
        OrchestrationTask task,
        Guid projectId,
        OrchestrationRun run,
        ArchitectureBlueprint architecture,
        CancellationToken cancellationToken)
    {
        var requirements = await _store.ListRequirementsAsync(projectId, cancellationToken);
        var result = await _scaffoldGenerator.GenerateAsync(new ScaffoldGenerationRequest
        {
            FactoryProjectId = projectId,
            DomainPackId = architecture.DomainId,
            DomainPackVersion = architecture.PackVersion ?? "",
            DomainConfirmed = true,
            TechnologyPackId = architecture.TechnologyPackId,
            TechnologyPackVersion = architecture.TechnologyPackVersion,
            Blueprint = architecture,
            Requirements = requirements,
            CapabilityId = DotNetTechnologyPack.ScaffoldCapabilityId,
            ArchitectureApproved = architecture.Approved,
            WriteApproved = run.WriteApproved && architecture.WriteApproved,
            DestinationRoot = _generatedRoot,
            OutputSlug = architecture.OutputSlug,
            CorrelationId = task.Id
        }, cancellationToken);

        if (result.FilesWritten && !string.IsNullOrWhiteSpace(result.OutputPath))
        {
            await _store.AddArtifactAsync(new GeneratedArtifact
            {
                Id = Guid.NewGuid(),
                ProjectId = projectId,
                TaskId = task.Id,
                Kind = "project",
                Name = result.OutputPath,
                Content = result.OutputPath,
                CreatedAt = DateTimeOffset.UtcNow
            }, cancellationToken);
            run.OutputPath = result.OutputPath;
            await _store.UpdateRunAsync(run, cancellationToken);
        }

        var report = await PersistValidationAsync(
            task,
            projectId,
            run,
            architecture,
            null,
            generated: result.FilesWritten,
            runUnitTests: false,
            cancellationToken);

        return FactoryJson.Serialize(new
        {
            generated = result.FilesWritten,
            outputPath = result.OutputPath,
            implementedSlice = architecture.SliceId,
            status = ScaffoldGenerationStatusParser.Format(result.Status),
            result.Detail,
            result.AdmissionFailures,
            result.UnsupportedRequirements,
            result.Conflicts,
            traceability = result.Traceability,
            validationReportVersion = report.ReportVersion,
            filesWritten = result.FilesWritten,
            reason = result.FilesWritten
                ? null
                : (string.IsNullOrWhiteSpace(result.Detail)
                    ? "Generic scaffold generation did not write files."
                    : result.Detail)
        });
    }

    private async Task<string> AcceptanceAsync(OrchestrationTask task, Guid projectId, CancellationToken cancellationToken)
    {
        var run = await _store.GetRunAsync(task.RunId, cancellationToken)
            ?? throw new InvalidOperationException("Run was not found.");
        var stages = await _store.ListValidationResultsAsync(projectId, run.Id, cancellationToken);
        if (stages.Count == 0)
        {
            var stored = await _store.GetBlueprintAsync(projectId, cancellationToken);
            ArchitectureBlueprint? architecture = null;
            SolutionBlueprint? pilot = null;
            if (stored is not null &&
                (string.Equals(stored.DocumentKind, ArchitectureBlueprint.DocumentKind, StringComparison.Ordinal) ||
                 stored.Json.Contains("ArchitectureBlueprint", StringComparison.Ordinal)))
            {
                architecture = FactoryJson.Deserialize<ArchitectureBlueprint>(stored.Json);
            }
            else if (stored is not null)
            {
                pilot = FactoryJson.Deserialize<SolutionBlueprint>(stored.Json);
            }

            var report = await PersistValidationAsync(
                task,
                projectId,
                run,
                architecture,
                pilot,
                generated: !string.IsNullOrWhiteSpace(run.OutputPath),
                runUnitTests: false,
                cancellationToken);
            stages = report.Stages.ToList();
        }

        return FactoryJson.Serialize(new
        {
            gate = ApprovalGates.Acceptance,
            reportVersion = run.ValidationReportVersion ?? 1,
            stages = stages.Select(stage => new
            {
                stage.StageNumber,
                stage.StageName,
                status = ValidationStageStatusParser.Format(stage.Status),
                stage.Detail
            }),
            productionReady = false,
            note = "Acceptance acknowledges the validation report. It does not mark the software production-ready."
        });
    }

    private async Task<ValidationReport> PersistValidationAsync(
        OrchestrationTask task,
        Guid projectId,
        OrchestrationRun run,
        ArchitectureBlueprint? architecture,
        SolutionBlueprint? pilot,
        bool generated,
        bool runUnitTests,
        CancellationToken cancellationToken)
    {
        var requirements = await _store.ListRequirementsAsync(projectId, cancellationToken);
        var report = await _validation.EvaluateAsync(new ValidationEvaluationRequest
        {
            ProjectId = projectId,
            RunId = run.Id,
            OutputPath = run.OutputPath,
            GeneratedRoot = _generatedRoot,
            Architecture = architecture,
            PilotBlueprint = pilot,
            Requirements = requirements,
            SolutionWasGenerated = generated,
            RunUnitTests = runUnitTests
        }, cancellationToken);
        await _store.ReplaceValidationResultsAsync(projectId, run.Id, report.Stages, cancellationToken);
        run.ValidationReportVersion = report.ReportVersion;
        await _store.UpdateRunAsync(run, cancellationToken);
        return report;
    }

    private static SolutionBlueprint Adapt(ArchitectureBlueprint architecture, Guid projectId) =>
        new()
        {
            StateCode = architecture.JurisdictionCode,
            StateName = architecture.DisplayName,
            TargetFramework = architecture.TargetFramework,
            Database = architecture.Database,
            Modules = architecture.Modules.ToList(),
            Gaps = architecture.Gaps.ToList(),
            Statuses = architecture.Statuses.ToList(),
            Sql = architecture.Sql,
            Endpoints = architecture.Endpoints.ToList(),
            Provenance = architecture.Provenance.ToList(),
            Approved = architecture.Approved,
            ImplementedSlice = architecture.SliceId
        };

    private async Task<string> CodeReviewAsync(OrchestrationTask task, Guid projectId, CancellationToken cancellationToken)
    {
        var run = await _store.GetRunAsync(task.RunId, cancellationToken)
            ?? throw new InvalidOperationException("Run was not found.");
        var requirements = await _store.ListRequirementsAsync(projectId, cancellationToken);
        var stored = await _store.GetBlueprintAsync(projectId, cancellationToken);
        ArchitectureBlueprint? architecture = null;
        if (stored is not null &&
            (string.Equals(stored.DocumentKind, ArchitectureBlueprint.DocumentKind, StringComparison.Ordinal) ||
             stored.Json.Contains("ArchitectureBlueprint", StringComparison.Ordinal)))
        {
            architecture = FactoryJson.Deserialize<ArchitectureBlueprint>(stored.Json);
        }

        GenerationPlan? plan = null;
        if (architecture is not null && architecture.Approved)
        {
            try
            {
                plan = _plans.Build(new GenerationPlanRequest
                {
                    ProjectId = projectId,
                    WorkflowId = run.Id,
                    CorrelationId = run.Id.ToString("N"),
                    Architecture = architecture,
                    Requirements = requirements,
                    ArchitectureApproved = true
                });
            }
            catch
            {
                plan = null;
            }
        }

        var report = _codeReview.Review(new CodeReviewRequest
        {
            ProjectId = projectId,
            RunId = run.Id,
            CorrelationId = run.Id.ToString("N"),
            OutputPath = run.OutputPath ?? "",
            Architecture = architecture,
            Plan = plan,
            Requirements = requirements
        });

        foreach (var finding in report.Findings)
        {
            await _store.AddReviewFindingAsync(new ReviewFindingRecord
            {
                Id = finding.FindingId,
                ProjectId = projectId,
                RunId = run.Id,
                TaskId = task.Id,
                Severity = finding.Severity.ToString(),
                Category = finding.Category,
                RelativePath = finding.RelativePath,
                Symbol = finding.Symbol,
                StartLine = finding.StartLine,
                EndLine = finding.EndLine,
                Summary = finding.Explanation,
                Detail = finding.Evidence,
                Status = finding.ReviewStatus,
                CorrelationId = report.CorrelationId,
                CreatedAt = report.CreatedAt
            }, cancellationToken);
        }

        return FactoryJson.Serialize(new
        {
            reportId = report.ReportId,
            filesModified = report.FilesModified,
            selfApprovedCorrection = report.SelfApprovedCorrection,
            findingCount = report.Findings.Count,
            criticalCount = report.Findings.Count(item => item.Severity == ReviewSeverity.Critical),
            findings = report.Findings
        });
    }

    private async Task<string> BuildValidateAsync(OrchestrationTask task, Guid projectId, CancellationToken cancellationToken)
    {
        var run = await _store.GetRunAsync(task.RunId, cancellationToken)
            ?? throw new InvalidOperationException("Run was not found.");
        var stored = await _store.GetBlueprintAsync(projectId, cancellationToken);
        ArchitectureBlueprint? architecture = null;
        SolutionBlueprint? pilot = null;
        if (stored is not null &&
            (string.Equals(stored.DocumentKind, ArchitectureBlueprint.DocumentKind, StringComparison.Ordinal) ||
             stored.Json.Contains("ArchitectureBlueprint", StringComparison.Ordinal)))
        {
            architecture = FactoryJson.Deserialize<ArchitectureBlueprint>(stored.Json);
        }
        else if (stored is not null)
        {
            pilot = FactoryJson.Deserialize<SolutionBlueprint>(stored.Json);
        }

        var generated = !string.IsNullOrWhiteSpace(run.OutputPath) && Directory.Exists(run.OutputPath);
        var report = await PersistValidationAsync(
            task,
            projectId,
            run,
            architecture,
            pilot,
            generated,
            runUnitTests: generated,
            cancellationToken);

        var unit = report.Stages.FirstOrDefault(stage => stage.StageName == "unit-tests");
        return FactoryJson.Serialize(new
        {
            validationReportVersion = report.ReportVersion,
            unitTestStatus = unit is null ? "Skipped" : ValidationStageStatusParser.Format(unit.Status),
            unitTestDetail = unit?.Detail,
            hasFailures = report.HasFailures,
            stages = report.Stages.Select(stage => new
            {
                stage.StageNumber,
                stage.StageName,
                status = ValidationStageStatusParser.Format(stage.Status),
                stage.Detail
            })
        });
    }

    private async Task<string> SelfCorrectionAsync(OrchestrationTask task, Guid projectId, CancellationToken cancellationToken)
    {
        var run = await _store.GetRunAsync(task.RunId, cancellationToken)
            ?? throw new InvalidOperationException("Run was not found.");
        var prior = await _store.ListCorrectionAttemptsAsync(projectId, run.Id, cancellationToken);
        var stages = await _store.ListValidationResultsAsync(projectId, run.Id, cancellationToken);
        var failed = stages.FirstOrDefault(stage => stage.Status == ValidationStageStatus.Failed &&
                                                    (stage.StageName == "unit-tests" || stage.StageName == "build-validation"));

        if (failed is null || string.IsNullOrWhiteSpace(run.OutputPath) || !Directory.Exists(run.OutputPath))
        {
            return FactoryJson.Serialize(new
            {
                outcome = CorrectionOutcome.Skipped.ToString(),
                detail = "No actionable build/test failure evidence was present; correction skipped.",
                attemptCount = prior.Count
            });
        }

        // Platform does not invent file patches from model text. Without an authorized structured
        // proposal, correction stops safely and preserves the failure report.
        var proposal = new CorrectionProposal
        {
            ProposalId = Guid.NewGuid(),
            RunId = run.Id,
            ProjectId = projectId,
            FailureEvidence = failed.Detail,
            FailureSource = failed.StageName,
            Authorized = false,
            Description = "Automatic model-authored patches are not authorized without a structured correction proposal."
        };

        var result = _correction.Apply(new SelfCorrectionRequest
        {
            ProjectId = projectId,
            RunId = run.Id,
            CorrelationId = run.Id.ToString("N"),
            GeneratedProjectRoot = run.OutputPath,
            FactoryGeneratedRoot = _generatedRoot,
            Proposal = proposal,
            PriorAttempts = prior.Count,
            PriorFilesChanged = 0,
            Limits = _engineering.Correction,
            Rebuild = false,
            Actor = "platform.self-correction"
        });

        if (result.Attempt is not null)
        {
            await _store.AddCorrectionAttemptAsync(result.Attempt, cancellationToken);
        }

        await _store.AddAuditAsync(new AuditEntry
        {
            Id = Guid.NewGuid(),
            Actor = "platform.self-correction",
            Action = "correction-evaluated",
            Detail = result.Detail,
            At = DateTimeOffset.UtcNow
        }, cancellationToken);

        return FactoryJson.Serialize(new
        {
            outcome = result.Outcome.ToString(),
            result.AttemptNumber,
            result.Detail,
            result.RebuildExecuted,
            result.RebuildSucceeded,
            filesModified = result.ModifiedFiles,
            acceptanceBlocked = result.Outcome is CorrectionOutcome.LimitReached or CorrectionOutcome.Failed or CorrectionOutcome.Rejected
        });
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
            discoveryId = view.Id,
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
