using EodbFactory.Domain;
using Microsoft.AspNetCore.Mvc;

namespace EodbFactory.Api.Controllers;

[ApiController]
[Route("api/projects/{projectId:guid}")]
public sealed class KnowledgeContextController : ControllerBase
{
    private readonly IFactoryStore _store;
    private readonly IKnowledgeIngestion _ingestion;
    private readonly IContextAssembler _context;

    public KnowledgeContextController(IFactoryStore store, IKnowledgeIngestion ingestion, IContextAssembler context)
    {
        _store = store;
        _ingestion = ingestion;
        _context = context;
    }

    [HttpPost("knowledge")]
    public async Task<KnowledgeRegistration> Register(Guid projectId, [FromBody] RegisterKnowledgeBody body, CancellationToken cancellationToken)
    {
        _ = await _store.GetProjectAsync(projectId, cancellationToken) ?? throw new InvalidOperationException("Project was not found.");
        var knowledgeClass = KnowledgeClassParser.Parse(body.KnowledgeClass);
        return await _ingestion.RegisterAsync(new KnowledgeRegistrationRequest
        {
            KnowledgeClass = knowledgeClass,
            FactoryProjectId = knowledgeClass == KnowledgeClass.Document ? projectId : null,
            Text = body.Text,
            DocumentName = body.DocumentName,
            Locator = body.Locator,
            DomainPackId = body.DomainPackId,
            DomainPackVersion = body.DomainPackVersion,
            TechnologyId = body.TechnologyId,
            TechnologyVersion = body.TechnologyVersion,
            Symbol = body.Symbol,
            RequirementKey = body.RequirementKey,
            SourceType = body.SourceType,
            Sensitivity = body.Sensitivity,
            StartLine = body.StartLine,
            EndLine = body.EndLine
        }, cancellationToken);
    }

    [HttpPost("knowledge/documents")]
    public async Task<KnowledgeIngestReport> IngestDocuments(Guid projectId, CancellationToken cancellationToken) =>
        await _ingestion.IngestProjectDocumentsAsync(projectId, cancellationToken);

    [HttpPost("context")]
    public async Task<ContextBundle> Assemble(Guid projectId, [FromBody] AssembleContextBody body, CancellationToken cancellationToken)
    {
        _ = await _store.GetProjectAsync(projectId, cancellationToken) ?? throw new InvalidOperationException("Project was not found.");
        return await _context.AssembleAsync(new ContextRequest
        {
            ProjectId = projectId,
            AgentId = body.AgentId,
            TaskId = body.TaskId,
            TaskText = body.TaskText,
            MaxCharacters = body.MaxCharacters,
            UsePilotEodbScope = false,
            TechnologyId = body.TechnologyId,
            TechnologyVersion = body.TechnologyVersion,
            RepositoryKeys = body.RepositoryKeys
        }, cancellationToken);
    }
}

public sealed class RegisterKnowledgeBody
{
    public string KnowledgeClass { get; set; } = "";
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

public sealed class AssembleContextBody
{
    public string AgentId { get; set; } = "";
    public string? TaskId { get; set; }
    public string? TaskText { get; set; }
    public int? MaxCharacters { get; set; }
    public string? TechnologyId { get; set; }
    public string? TechnologyVersion { get; set; }
    public List<string>? RepositoryKeys { get; set; }
}
