using EodbFactory.Api;
using EodbFactory.Domain;
using Microsoft.AspNetCore.Mvc;

namespace EodbFactory.Api.Controllers;

[ApiController]
[Route("api/projects")]
public sealed class ProjectsController : ControllerBase
{
    private readonly IFactoryStore _store;

    public ProjectsController(IFactoryStore store) => _store = store;

    [HttpGet]
    public async Task<IReadOnlyList<FactoryProject>> List(CancellationToken cancellationToken) =>
        await _store.ListProjectsAsync(cancellationToken);

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<FactoryProject>> Get(Guid id, CancellationToken cancellationToken)
    {
        var project = await _store.GetProjectAsync(id, cancellationToken);
        return project is null ? NotFound() : project;
    }

    [HttpPost]
    public async Task<ActionResult<FactoryProject>> Create([FromBody] CreateProjectRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Name) || string.IsNullOrWhiteSpace(request.StateCode) || string.IsNullOrWhiteSpace(request.StateName))
        {
            throw new ArgumentException("Name, state code, and state name are required.");
        }

        var project = new FactoryProject
        {
            Id = Guid.NewGuid(),
            Name = request.Name.Trim(),
            StateCode = request.StateCode.Trim(),
            StateName = request.StateName.Trim(),
            CreatedAt = DateTimeOffset.UtcNow
        };
        await _store.AddProjectAsync(project, cancellationToken);
        return CreatedAtAction(nameof(Get), new { id = project.Id }, project);
    }
}

public sealed class CreateProjectRequest
{
    public string Name { get; set; } = "";
    public string StateCode { get; set; } = "";
    public string StateName { get; set; } = "";
}

[ApiController]
[Route("api/projects/{projectId:guid}/documents")]
public sealed class DocumentsController : ControllerBase
{
    private static readonly HashSet<string> Allowed = new(StringComparer.OrdinalIgnoreCase) { ".txt", ".md", ".csv", ".docx", ".xlsx", ".pdf" };
    private readonly IFactoryStore _store;

    public DocumentsController(IFactoryStore store) => _store = store;

    [HttpGet]
    public async Task<IReadOnlyList<RequirementDocument>> List(Guid projectId, CancellationToken cancellationToken) =>
        await _store.ListDocumentsAsync(projectId, cancellationToken);

    [HttpPost]
    [RequestSizeLimit(20_000_000)]
    public async Task<ActionResult<RequirementDocument>> Upload(Guid projectId, IFormFile file, CancellationToken cancellationToken)
    {
        var project = await _store.GetProjectAsync(projectId, cancellationToken) ?? throw new InvalidOperationException("Project was not found.");
        if (file.Length == 0 || file.Length > 20_000_000)
        {
            throw new ArgumentException("Document must be between 1 byte and 20 MB.");
        }

        var extension = Path.GetExtension(file.FileName);
        if (!Allowed.Contains(extension))
        {
            throw new ArgumentException("Use pdf, docx, xlsx, csv, md, or txt.");
        }

        var folder = Path.Combine(FactoryPaths.Combine(null, "data/uploads"), project.Id.ToString("N"));
        Directory.CreateDirectory(folder);
        var stored = Path.Combine(folder, Guid.NewGuid().ToString("N") + extension);
        await using (var stream = System.IO.File.Create(stored))
        {
            await file.CopyToAsync(stream, cancellationToken);
        }

        var document = new RequirementDocument
        {
            Id = Guid.NewGuid(),
            ProjectId = projectId,
            FileName = Path.GetFileName(file.FileName),
            StoredPath = stored,
            MediaType = file.ContentType ?? "application/octet-stream",
            UploadedAt = DateTimeOffset.UtcNow
        };
        await _store.AddDocumentAsync(document, cancellationToken);
        return Ok(document);
    }
}

[ApiController]
[Route("api/orchestration")]
public sealed class OrchestrationController : ControllerBase
{
    private readonly IOrchestrator _orchestrator;
    private readonly IFactoryStore _store;

    public OrchestrationController(IOrchestrator orchestrator, IFactoryStore store)
    {
        _orchestrator = orchestrator;
        _store = store;
    }

    [HttpPost("projects/{projectId:guid}/runs")]
    public async Task<ActionResult> Start(Guid projectId, [FromQuery] string workflow = "requirement-to-project", CancellationToken cancellationToken = default)
    {
        var run = await _orchestrator.StartAsync(projectId, workflow, cancellationToken);
        var tasks = await _store.GetTasksAsync(run.Id, cancellationToken);
        return Ok(new { run, tasks });
    }

    [HttpGet("runs/{runId:guid}")]
    public async Task<ActionResult> Get(Guid runId, CancellationToken cancellationToken)
    {
        var run = await _orchestrator.GetAsync(runId, cancellationToken);
        if (run is null)
        {
            return NotFound();
        }

        var tasks = await _store.GetTasksAsync(runId, cancellationToken);
        return Ok(new { run, tasks });
    }

    [HttpPost("tasks/{taskId:guid}/approve")]
    public async Task<ActionResult> Approve(Guid taskId, [FromBody] ApprovalRequest request, CancellationToken cancellationToken)
    {
        var run = await _orchestrator.ApproveAsync(taskId, request.Approver, request.Comment, cancellationToken);
        var tasks = await _store.GetTasksAsync(run.Id, cancellationToken);
        return Ok(new { run, tasks });
    }
}

public sealed class ApprovalRequest
{
    public string Approver { get; set; } = "";
    public string? Comment { get; set; }
}

[ApiController]
[Route("api/knowledge")]
public sealed class KnowledgeController : ControllerBase
{
    private readonly IKnowledgeSearch _search;
    private readonly IFactoryStore _store;

    public KnowledgeController(IKnowledgeSearch search, IFactoryStore store)
    {
        _search = search;
        _store = store;
    }

    [HttpGet("search")]
    public async Task<IReadOnlyList<SearchHit>> Search(
        [FromQuery] string q,
        [FromQuery] string? projectKey,
        [FromQuery] int limit = 20,
        [FromQuery] string? knowledgeClass = null,
        [FromQuery] Guid? factoryProjectId = null,
        [FromQuery] string? domainPackId = null,
        [FromQuery] string? domainPackVersion = null,
        [FromQuery] string? technologyId = null,
        [FromQuery] string? technologyVersion = null,
        [FromQuery] string? sourceType = null,
        [FromQuery] string? documentName = null,
        [FromQuery] string? requirementKey = null,
        [FromQuery] string? repositoryKeys = null,
        [FromQuery] bool requireConfirmedDomain = false,
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<string>? keys = repositoryKeys is null
            ? null
            : string.IsNullOrWhiteSpace(repositoryKeys)
                ? []
                : repositoryKeys.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return await _search.SearchAsync(new KnowledgeQuery
        {
            Text = q,
            ProjectKey = projectKey,
            Limit = limit,
            KnowledgeClass = string.IsNullOrWhiteSpace(knowledgeClass) ? null : KnowledgeClassParser.Parse(knowledgeClass),
            FactoryProjectId = factoryProjectId,
            DomainPackId = domainPackId,
            DomainPackVersion = domainPackVersion,
            TechnologyId = technologyId,
            TechnologyVersion = technologyVersion,
            SourceType = sourceType,
            DocumentName = documentName,
            RequirementKey = requirementKey,
            RepositoryKeys = keys,
            RequireConfirmedDomain = requireConfirmedDomain
        }, cancellationToken);
    }

    [HttpGet("symbols")]
    public async Task<IReadOnlyList<CodeSymbolRecord>> Symbols([FromQuery] string? projectKey, [FromQuery] string? name, CancellationToken cancellationToken) =>
        await _store.ListSymbolsAsync(projectKey, name, cancellationToken);
}

[ApiController]
[Route("api/source-projects")]
public sealed class SourceIndexController : ControllerBase
{
    private readonly ISourceIndexer _indexer;
    private readonly ISourceManifest _manifest;

    public SourceIndexController(ISourceIndexer indexer, ISourceManifest manifest)
    {
        _indexer = indexer;
        _manifest = manifest;
    }

    [HttpGet]
    public IReadOnlyList<SourceProjectEntry> List() => _manifest.Projects;

    [HttpPost("index")]
    public async Task<IndexResult> Index([FromBody] IndexRequest request, CancellationToken cancellationToken) =>
        await _indexer.IndexAsync(request, cancellationToken);
}

[ApiController]
[Route("api/agents")]
public sealed class AgentsController : ControllerBase
{
    private readonly IAgentRuntime _runtime;

    public AgentsController(IAgentRuntime runtime) => _runtime = runtime;

    [HttpGet]
    public IReadOnlyList<AgentDefinition> List() => _runtime.Definitions;
}

[ApiController]
[Route("api/projects/{projectId:guid}/domain-discovery")]
public sealed class DomainDiscoveryController : ControllerBase
{
    private readonly IDomainDiscoveryService _discovery;

    public DomainDiscoveryController(IDomainDiscoveryService discovery) => _discovery = discovery;

    [HttpPost]
    public async Task<DomainDiscoveryView> Start(Guid projectId, CancellationToken cancellationToken) =>
        await _discovery.StartAsync(projectId, cancellationToken);

    [HttpGet]
    public async Task<ActionResult<DomainDiscoveryView>> Current(Guid projectId, CancellationToken cancellationToken)
    {
        var view = await _discovery.GetCurrentAsync(projectId, cancellationToken);
        return view is null ? NotFound() : view;
    }

    [HttpPost("{discoveryId:guid}/confirm")]
    public async Task<DomainDiscoveryView> Confirm(Guid projectId, Guid discoveryId, [FromBody] DomainConfirmationRequest request, CancellationToken cancellationToken) =>
        await _discovery.ConfirmAsync(projectId, discoveryId, request.DomainId, request.Actor, request.Note, cancellationToken);

    [HttpPost("{discoveryId:guid}/reject")]
    public async Task<DomainDiscoveryView> Reject(Guid projectId, Guid discoveryId, [FromBody] DomainConfirmationRequest request, CancellationToken cancellationToken) =>
        await _discovery.RejectAsync(projectId, discoveryId, request.Actor, request.Note, cancellationToken);

    [HttpPost("{discoveryId:guid}/reassess")]
    public async Task<DomainDiscoveryView> Reassess(Guid projectId, Guid discoveryId, [FromBody] DomainConfirmationRequest request, CancellationToken cancellationToken) =>
        await _discovery.ReassessAsync(projectId, discoveryId, request.Actor, request.Note, cancellationToken);
}

public sealed class DomainConfirmationRequest
{
    public string? DomainId { get; set; }
    public string? Actor { get; set; }
    public string? Note { get; set; }
}

[ApiController]
[Route("api/projects/{projectId:guid}/requirements")]
public sealed class RequirementsController : ControllerBase
{
    private readonly IFactoryStore _store;

    public RequirementsController(IFactoryStore store) => _store = store;

    [HttpGet]
    public async Task<IReadOnlyList<RequirementRecord>> List(Guid projectId, CancellationToken cancellationToken) =>
        await _store.ListRequirementsAsync(projectId, cancellationToken);

    [HttpGet("trace")]
    public async Task<IReadOnlyList<TraceLink>> Trace(Guid projectId, CancellationToken cancellationToken) =>
        await _store.ListTraceLinksAsync(projectId, cancellationToken);

    [HttpPost("{requirementKey}/review")]
    public async Task<RequirementRecord> Review(Guid projectId, string requirementKey, [FromBody] StatementReviewRequest? request, CancellationToken cancellationToken)
    {
        if (request is null || string.IsNullOrWhiteSpace(request.Decision))
        {
            throw new ArgumentException("Decision must be Accepted or Rejected.");
        }

        return await _store.ReviewStatementAsync(projectId, requirementKey, request.Decision, request.Note, cancellationToken);
    }
}

[ApiController]
[Route("mcp")]
public sealed class McpController : ControllerBase
{
    private readonly IMcpHost _host;

    public McpController(IMcpHost host) => _host = host;

    [HttpPost]
    public async Task<IActionResult> Post([FromBody] McpCall request, CancellationToken cancellationToken)
    {
        try
        {
            object? result = request.Method switch
            {
                "initialize" => new { protocolVersion = "2024-11-05", serverInfo = new { name = "eodb-factory", version = "0.1.0" }, capabilities = new { tools = new { } } },
                "tools/list" => _host.ListTools(),
                "tools/call" => await _host.CallAsync(request.Params.GetProperty("name").GetString() ?? "", request.Params.GetProperty("arguments"), cancellationToken),
                "ping" => new { },
                _ => null
            };
            if (result is null)
            {
                return Ok(new { jsonrpc = "2.0", id = request.Id, error = new { code = -32601, message = "Method not found." } });
            }

            return Ok(new { jsonrpc = "2.0", id = request.Id, result });
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or FileNotFoundException or FormatException)
        {
            return Ok(new { jsonrpc = "2.0", id = request.Id, error = new { code = -32602, message = ex.Message } });
        }
    }
}

public sealed class McpCall
{
    public string Jsonrpc { get; set; } = "2.0";
    public object? Id { get; set; }
    public string Method { get; set; } = "";
    public System.Text.Json.JsonElement Params { get; set; }
}
