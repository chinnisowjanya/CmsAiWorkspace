using System.Diagnostics;
using System.Text.Json;
using EodbFactory.Domain;
using EodbFactory.DomainPacks;
using EodbFactory.Generation;
using EodbFactory.Requirements;
using EodbFactory.Validation;

namespace EodbFactory.Mcp;

public sealed class McpHost : IMcpHost
{
    private readonly IKnowledgeSearch _search;
    private readonly IModuleCatalog _catalog;
    private readonly IRequirementPipeline _pipeline;
    private readonly IFactoryStore _store;
    private readonly IProjectGenerator _generator;
    private readonly ISourceIndexer _indexer;
    private readonly string _generatedRoot;

    public McpHost(
        IKnowledgeSearch search,
        IModuleCatalog catalog,
        IRequirementPipeline pipeline,
        IFactoryStore store,
        IProjectGenerator generator,
        ISourceIndexer indexer,
        string generatedRoot)
    {
        _search = search;
        _catalog = catalog;
        _pipeline = pipeline;
        _store = store;
        _generator = generator;
        _indexer = indexer;
        _generatedRoot = generatedRoot;
    }

    public object ListTools() => new
    {
        tools = ToolNames.Select(name => new
        {
            name,
            description = name.Replace('_', ' '),
            inputSchema = new { type = "object" }
        })
    };

    public async Task<object> CallAsync(string name, JsonElement arguments, CancellationToken cancellationToken)
    {
        if (!ToolNames.Contains(name))
        {
            throw new InvalidOperationException($"Tool '{name}' is not registered.");
        }

        var result = name switch
        {
            "search_source_code" => await Search(arguments, "index", cancellationToken),
            "get_class_details" => await Search(arguments, "index", cancellationToken),
            "get_method_implementation" => await Method(arguments, cancellationToken),
            "find_api_endpoint" => await Search(arguments, null, cancellationToken),
            "find_database_object" => await Search(arguments, null, cancellationToken),
            "get_project_dependencies" => Dependencies(arguments),
            "search_eodb_module" => Modules(arguments),
            "get_business_rules" => await Rules(arguments, cancellationToken),
            "find_similar_workflow" => _catalog.Find("approval-routing")?.Sources ?? [],
            "compare_state_implementations" => Compare(arguments),
            "extract_requirements" => await Extract(arguments, cancellationToken),
            "classify_requirements" => Classify(arguments),
            "map_requirement_to_module" => Map(arguments),
            "generate_traceability_matrix" => await Matrix(arguments, cancellationToken),
            "create_project_blueprint" => await Blueprint(arguments, cancellationToken),
            "generate_database_schema" => DatabaseScript.InvestorApplication(),
            "generate_api_contract" => new[] { "POST /api/investor-applications", "GET /api/investor-applications/{id}" },
            "generate_project_structure" => await Generate(arguments, cancellationToken),
            "generate_module" => await Generate(arguments, cancellationToken),
            "run_build" => await Dotnet(arguments, "build", cancellationToken),
            "run_tests" => await Dotnet(arguments, "test", cancellationToken),
            _ => throw new InvalidOperationException($"Tool '{name}' has no implementation.")
        };

        await _store.AddAuditAsync(new AuditEntry
        {
            Id = Guid.NewGuid(),
            Actor = "mcp",
            Action = name,
            Detail = "ok",
            At = DateTimeOffset.UtcNow
        }, cancellationToken);
        return new { content = new[] { new { type = "text", text = FactoryJson.Serialize(result) } }, isError = false };
    }

    private static readonly string[] ToolNames =
    [
        "search_source_code", "get_class_details", "get_method_implementation", "find_api_endpoint",
        "find_database_object", "get_project_dependencies", "search_eodb_module", "get_business_rules",
        "find_similar_workflow", "compare_state_implementations", "extract_requirements", "classify_requirements",
        "map_requirement_to_module", "generate_traceability_matrix", "create_project_blueprint",
        "generate_database_schema", "generate_api_contract", "generate_project_structure", "generate_module",
        "run_build", "run_tests"
    ];

    private async Task<object> Search(JsonElement arguments, string? origin, CancellationToken cancellationToken)
    {
        var query = QueryFrom(arguments, Required(arguments, "query"), 10);
        var hits = await _search.SearchAsync(query, cancellationToken);
        if (origin is null || query.UsesIsolation())
        {
            return hits;
        }

        return hits.Where(hit => hit.Origin == origin || hit.Origin == "catalog").ToList();
    }

    private async Task<object> Method(JsonElement arguments, CancellationToken cancellationToken)
    {
        var name = Required(arguments, "name");
        var hits = await _search.SearchAsync(QueryFrom(arguments, name, 5), cancellationToken);
        var indexed = hits.Where(hit => hit.Origin == "index").ToList();
        if (indexed.Count > 0)
        {
            return indexed;
        }

        return new
        {
            message = "No indexed method body is stored. Catalogue notes are not source code.",
            hits
        };
    }

    private object Dependencies(JsonElement arguments)
    {
        var key = Required(arguments, "projectKey");
        var modules = _catalog.Modules.SelectMany(module => module.Sources.Where(source => source.ProjectKey.Equals(key, StringComparison.OrdinalIgnoreCase))
            .Select(source => new { module = module.Key, source.Path, source.Symbol }));
        return modules;
    }

    private object Modules(JsonElement arguments)
    {
        var query = Required(arguments, "query");
        return _catalog.Match(query, 5).Select(match => new { match.Module.Key, match.Module.Name, match.Module.Commonality, match.Score });
    }

    private async Task<object> Rules(JsonElement arguments, CancellationToken cancellationToken)
    {
        var projectId = Guid.Parse(Required(arguments, "projectId"));
        var links = await _store.ListTraceLinksAsync(projectId, cancellationToken);
        return links.Where(link => link.BusinessRuleKey is not null).ToList();
    }

    private object Compare(JsonElement arguments)
    {
        var key = Required(arguments, "moduleKey");
        var module = _catalog.Find(key) ?? throw new InvalidOperationException($"Module '{key}' is not in the catalogue.");
        return new
        {
            module.Key,
            module.Commonality,
            note = "Paths were recorded during discovery. Behaviour was not proven identical.",
            sources = module.Sources
        };
    }

    private async Task<object> Extract(JsonElement arguments, CancellationToken cancellationToken)
    {
        var projectId = Guid.Parse(Required(arguments, "projectId"));
        return await _pipeline.AnalyzeProjectAsync(projectId, cancellationToken);
    }

    private object Classify(JsonElement arguments)
    {
        var text = Required(arguments, "text");
        var match = _catalog.Match(text, 1).FirstOrDefault();
        return new
        {
            classification = RequirementPipeline.Classify(text, match),
            universalKind = UniversalKindParser.Format(UniversalKindAssessor.Assess(text)),
            domainPackId = EodbDomainPack.DomainId,
            domainLabel = EodbDomainPack.DomainLabelFor(text, match),
            module = match?.Module.Key,
            confidence = match?.Score ?? 0
        };
    }

    private object Map(JsonElement arguments)
    {
        var text = Required(arguments, "text");
        return _catalog.Match(text, 3).Select(match => new { match.Module.Key, match.Score, match.Module.Commonality });
    }

    private async Task<object> Matrix(JsonElement arguments, CancellationToken cancellationToken)
    {
        var projectId = Guid.Parse(Required(arguments, "projectId"));
        return await _store.ListTraceLinksAsync(projectId, cancellationToken);
    }

    private async Task<object> Blueprint(JsonElement arguments, CancellationToken cancellationToken)
    {
        var projectId = Guid.Parse(Required(arguments, "projectId"));
        var blueprint = await _store.GetBlueprintAsync(projectId, cancellationToken);
        return blueprint ?? throw new InvalidOperationException("No blueprint has been stored. Run the architect agent first.");
    }

    private async Task<object> Generate(JsonElement arguments, CancellationToken cancellationToken)
    {
        var projectId = Guid.Parse(Required(arguments, "projectId"));
        var stored = await _store.GetBlueprintAsync(projectId, cancellationToken)
            ?? throw new InvalidOperationException("No blueprint is stored.");
        if (!stored.Approved)
        {
            throw new InvalidOperationException("Blueprint is not approved.");
        }

        var model = FactoryJson.Deserialize<SolutionBlueprint>(stored.Json);
        model.Approved = true;
        if (string.IsNullOrWhiteSpace(model.Sql))
        {
            model.Sql = DatabaseScript.InvestorApplication();
        }

        InvestorGenerationAdmission.EnsureAdmitted(
            EodbDomainPack.DomainId,
            InvestorGenerationAdmission.DotNetPackId,
            model.ImplementedSlice);
        var path = await _generator.GenerateAsync(model, cancellationToken);
        return new { path };
    }

    private async Task<object> Dotnet(JsonElement arguments, string verb, CancellationToken cancellationToken)
    {
        var relative = Required(arguments, "projectPath");
        var full = Path.GetFullPath(Path.IsPathRooted(relative) ? relative : Path.Combine(_generatedRoot, relative));
        var root = Path.GetFullPath(_generatedRoot);
        var rootWithSlash = root.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        if (!full.StartsWith(rootWithSlash, StringComparison.OrdinalIgnoreCase) && !full.Equals(root, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Build and test tools can only run inside generated-projects.");
        }

        var start = new ProcessStartInfo
        {
            FileName = "dotnet",
            WorkingDirectory = root,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };
        start.ArgumentList.Add(verb);
        start.ArgumentList.Add(full);
        using var process = Process.Start(start) ?? throw new InvalidOperationException("dotnet could not be started.");
        var stdoutTask = process.StandardOutput.ReadToEndAsync(cancellationToken);
        var stderrTask = process.StandardError.ReadToEndAsync(cancellationToken);
        await process.WaitForExitAsync(cancellationToken);
        var stdout = await stdoutTask;
        var stderr = await stderrTask;
        return new { exitCode = process.ExitCode, stdout, stderr };
    }

    private static string Required(JsonElement arguments, string name)
    {
        if (arguments.ValueKind != JsonValueKind.Object || !arguments.TryGetProperty(name, out var value) || value.ValueKind != JsonValueKind.String)
        {
            throw new ArgumentException($"Tool argument '{name}' is required.");
        }

        var text = value.GetString();
        if (string.IsNullOrWhiteSpace(text))
        {
            throw new ArgumentException($"Tool argument '{name}' is required.");
        }

        return text;
    }

    private static string? Optional(JsonElement arguments, string name) =>
        arguments.ValueKind == JsonValueKind.Object && arguments.TryGetProperty(name, out var value) ? value.GetString() : null;

    private static KnowledgeQuery QueryFrom(JsonElement arguments, string text, int limit)
    {
        var query = new KnowledgeQuery { Text = text, ProjectKey = Optional(arguments, "projectKey"), Limit = limit };
        var knowledgeClass = Optional(arguments, "knowledgeClass");
        if (!string.IsNullOrWhiteSpace(knowledgeClass))
        {
            query.KnowledgeClass = KnowledgeClassParser.Parse(knowledgeClass);
        }

        var factoryProject = Optional(arguments, "factoryProjectId");
        if (!string.IsNullOrWhiteSpace(factoryProject))
        {
            if (!Guid.TryParse(factoryProject, out var projectId))
            {
                throw new ArgumentException("factoryProjectId is not a project id.");
            }

            query.FactoryProjectId = projectId;
        }

        query.DomainPackId = Optional(arguments, "domainPackId");
        query.DomainPackVersion = Optional(arguments, "domainPackVersion");
        query.TechnologyId = Optional(arguments, "technologyId");
        query.TechnologyVersion = Optional(arguments, "technologyVersion");
        query.SourceType = Optional(arguments, "sourceType");
        query.DocumentName = Optional(arguments, "documentName");
        query.RequirementKey = Optional(arguments, "requirementKey");
        if (arguments.ValueKind == JsonValueKind.Object &&
            arguments.TryGetProperty("requireConfirmedDomain", out var required) &&
            (required.ValueKind == JsonValueKind.True ||
             (required.ValueKind == JsonValueKind.String && bool.TryParse(required.GetString(), out var parsed) && parsed)))
        {
            query.RequireConfirmedDomain = true;
        }

        if (arguments.ValueKind == JsonValueKind.Object && arguments.TryGetProperty("repositoryKeys", out var keys))
        {
            if (keys.ValueKind != JsonValueKind.String)
            {
                throw new ArgumentException("repositoryKeys must be a comma-separated string.");
            }

            var value = keys.GetString() ?? "";
            query.RepositoryKeys = string.IsNullOrWhiteSpace(value)
                ? []
                : value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        }

        return query;
    }
}
