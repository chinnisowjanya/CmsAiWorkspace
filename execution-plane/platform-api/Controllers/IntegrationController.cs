using EodbFactory.Domain;
using EodbFactory.IntegrationEngineering;
using Microsoft.AspNetCore.Mvc;

namespace EodbFactory.Api.Controllers;

[ApiController]
[Route("api/projects/{projectId:guid}/integrations")]
public sealed class IntegrationController : ControllerBase
{
    private readonly IFactoryStore _store;
    private readonly IIntegrationRequirementDiscoverer _discoverer;
    private readonly IIntegrationPlanner _planner;
    private readonly IIntegrationGenerator _generator;
    private readonly IIntegrationValidator _validator;
    private readonly IIntegrationCapabilityRegistry _capabilities;
    private readonly IArchitecturePlanner _architecture;
    private readonly string _generatedRoot;

    public IntegrationController(
        IFactoryStore store,
        IIntegrationRequirementDiscoverer discoverer,
        IIntegrationPlanner planner,
        IIntegrationGenerator generator,
        IIntegrationValidator validator,
        IIntegrationCapabilityRegistry capabilities,
        IArchitecturePlanner architecture,
        IConfiguration configuration)
    {
        _store = store;
        _discoverer = discoverer;
        _planner = planner;
        _generator = generator;
        _validator = validator;
        _capabilities = capabilities;
        _architecture = architecture;
        _generatedRoot = FactoryPaths.Combine(configuration["Factory:GeneratedProjectsPath"], "generated-projects");
    }

    [HttpGet("~/api/integration-capabilities")]
    public ActionResult<object> Capabilities([FromQuery] string? technologyPackId = "dotnet") =>
        Ok(_capabilities.List(technologyPackId).Select(item => new
        {
            item.Id,
            item.Name,
            integrationType = item.IntegrationType.ToString(),
            state = item.State.ToString(),
            item.Description,
            item.ImplementationComponent,
            item.SupportedAuthMethods,
            note = item.State == IntegrationCapabilityState.Implemented
                ? "Implemented generation does not claim live external connectivity."
                : "Not an implemented generation capability."
        }));

    [HttpPost("discover")]
    public async Task<ActionResult<object>> Discover(Guid projectId, [FromBody] DiscoverBody? body, CancellationToken cancellationToken)
    {
        var project = await _store.GetProjectAsync(projectId, cancellationToken);
        if (project is null)
        {
            return NotFound(new { error = "Project was not found." });
        }

        var requirements = await _store.ListRequirementsAsync(projectId, cancellationToken);
        var discovered = _discoverer.Discover(projectId, requirements, body?.Contracts);
        var records = discovered.Select(item => new IntegrationRequirementRecord
        {
            Id = item.Id,
            ProjectId = projectId,
            RequirementId = item.RequirementId,
            PayloadJson = FactoryJson.Serialize(item),
            StatementStatus = item.StatementStatus?.ToString() ?? "",
            GenerationEligible = item.GenerationEligible,
            CreatedAt = item.CreatedAt,
            UpdatedAt = DateTimeOffset.UtcNow
        }).ToList();
        await _store.ReplaceIntegrationRequirementsAsync(projectId, records, cancellationToken);
        return Ok(new
        {
            count = discovered.Count,
            eligible = discovered.Count(item => item.GenerationEligible),
            requirements = discovered
        });
    }

    [HttpGet]
    public async Task<ActionResult<object>> List(Guid projectId, CancellationToken cancellationToken)
    {
        var records = await _store.ListIntegrationRequirementsAsync(projectId, cancellationToken);
        var items = records.Select(record => FactoryJson.Deserialize<IntegrationRequirement>(record.PayloadJson)).ToList();
        return Ok(items);
    }

    [HttpGet("plan")]
    public async Task<ActionResult<object>> Plan(Guid projectId, CancellationToken cancellationToken)
    {
        var items = await LoadRequirements(projectId, cancellationToken);
        var boundaries = _planner.Plan(items);
        return Ok(new { boundaries });
    }

    [HttpPost("preview-architecture")]
    public async Task<ActionResult<object>> PreviewArchitecture(Guid projectId, [FromBody] PreviewBody? body, CancellationToken cancellationToken)
    {
        var project = await _store.GetProjectAsync(projectId, cancellationToken);
        if (project is null)
        {
            return NotFound(new { error = "Project was not found." });
        }

        var requirements = await _store.ListRequirementsAsync(projectId, cancellationToken);
        var integrations = await LoadRequirements(projectId, cancellationToken);
        var blueprint = _architecture.Plan(new ArchitecturePlanningRequest
        {
            ProjectId = projectId,
            JurisdictionCode = project.StateCode,
            DisplayName = project.Name,
            DomainConfirmed = body?.DomainConfirmed == true,
            ConfirmedDomainId = body?.DomainPackId,
            ConfirmedPackVersion = body?.DomainPackVersion,
            Requirements = requirements,
            IntegrationRequirements = integrations
        });
        return Ok(new
        {
            blueprint.DomainId,
            blueprint.SliceId,
            integrations = blueprint.Integrations,
            blueprint.NotGenerated,
            blueprint.Unresolved,
            note = "Preview only. Architecture approval and write approval remain required."
        });
    }

    [HttpPost("generate")]
    public async Task<ActionResult<object>> Generate(Guid projectId, [FromBody] GenerateBody body, CancellationToken cancellationToken)
    {
        var items = await LoadRequirements(projectId, cancellationToken);
        var result = _generator.Generate(new IntegrationGenerationRequest
        {
            ProjectId = projectId,
            RunId = body.RunId,
            CorrelationId = body.CorrelationId ?? Guid.NewGuid().ToString("N"),
            DestinationRoot = body.OutputPath ?? "",
            OutputSlug = body.OutputSlug ?? "",
            ProjectIdToken = body.ProjectIdToken ?? "App",
            Architecture = body.ArchitectureJson is null
                ? null
                : FactoryJson.Deserialize<ArchitectureBlueprint>(body.ArchitectureJson),
            Requirements = items,
            ArchitectureApproved = body.ArchitectureApproved,
            WriteApproved = body.WriteApproved,
            DomainPackId = body.DomainPackId,
            TechnologyPackId = body.TechnologyPackId ?? "dotnet"
        });

        var validation = _validator.Validate(new IntegrationValidationRequest
        {
            ProjectId = projectId,
            RunId = body.RunId,
            Requirements = items,
            Boundaries = _planner.Plan(items),
            Generation = result,
            OutputPath = body.OutputPath,
            RunUnitTests = false
        });

        return Ok(new { generation = result, validation, generatedRoot = _generatedRoot });
    }

    [HttpGet("validation")]
    public async Task<ActionResult<object>> Validation(Guid projectId, CancellationToken cancellationToken)
    {
        var items = await LoadRequirements(projectId, cancellationToken);
        var report = _validator.Validate(new IntegrationValidationRequest
        {
            ProjectId = projectId,
            Requirements = items,
            Boundaries = _planner.Plan(items),
            RunUnitTests = false
        });
        return Ok(report);
    }

    private async Task<List<IntegrationRequirement>> LoadRequirements(Guid projectId, CancellationToken cancellationToken)
    {
        var records = await _store.ListIntegrationRequirementsAsync(projectId, cancellationToken);
        return records.Select(record => FactoryJson.Deserialize<IntegrationRequirement>(record.PayloadJson)).ToList();
    }

    public sealed class DiscoverBody
    {
        public Dictionary<string, string>? Contracts { get; set; }
    }

    public sealed class PreviewBody
    {
        public bool? DomainConfirmed { get; set; }
        public string? DomainPackId { get; set; }
        public string? DomainPackVersion { get; set; }
    }

    public sealed class GenerateBody
    {
        public Guid RunId { get; set; }
        public string? CorrelationId { get; set; }
        public string? OutputPath { get; set; }
        public string? OutputSlug { get; set; }
        public string? ProjectIdToken { get; set; }
        public string? ArchitectureJson { get; set; }
        public bool ArchitectureApproved { get; set; }
        public bool WriteApproved { get; set; }
        public string? DomainPackId { get; set; }
        public string? TechnologyPackId { get; set; }
    }
}
