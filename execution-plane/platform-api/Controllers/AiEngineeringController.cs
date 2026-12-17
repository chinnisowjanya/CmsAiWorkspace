using EodbFactory.AiEngineering;
using EodbFactory.Domain;
using Microsoft.AspNetCore.Mvc;

namespace EodbFactory.Api.Controllers;

[ApiController]
[Route("api/projects/{projectId:guid}/engineering")]
public sealed class AiEngineeringController : ControllerBase
{
    private readonly IFactoryStore _store;
    private readonly IEngineeringCollaborationService _collaboration;
    private readonly ISelfCorrectionEngine _correction;
    private readonly IModelRouter _router;
    private readonly AiEngineeringOptions _options;
    private readonly string _generatedRoot;

    public AiEngineeringController(
        IFactoryStore store,
        IEngineeringCollaborationService collaboration,
        ISelfCorrectionEngine correction,
        IModelRouter router,
        AiEngineeringOptions options,
        IConfiguration configuration)
    {
        _store = store;
        _collaboration = collaboration;
        _correction = correction;
        _router = router;
        _options = options;
        _generatedRoot = FactoryPaths.Combine(configuration["Factory:GeneratedProjectsPath"], "generated-projects");
    }

    [HttpPost("collaborate")]
    public async Task<ActionResult<object>> Collaborate(Guid projectId, [FromBody] CollaborateBody? body, CancellationToken cancellationToken)
    {
        var project = await _store.GetProjectAsync(projectId, cancellationToken);
        if (project is null)
        {
            return NotFound(new { error = "Project was not found." });
        }

        var requirements = await _store.ListRequirementsAsync(projectId, cancellationToken);
        var stored = await _store.GetBlueprintAsync(projectId, cancellationToken);
        ArchitectureBlueprint? architecture = null;
        if (stored is not null &&
            (string.Equals(stored.DocumentKind, ArchitectureBlueprint.DocumentKind, StringComparison.Ordinal) ||
             stored.Json.Contains("ArchitectureBlueprint", StringComparison.Ordinal)))
        {
            architecture = FactoryJson.Deserialize<ArchitectureBlueprint>(stored.Json);
        }

        var result = await _collaboration.ExecuteAsync(new EngineeringCollaborationRequest
        {
            ProjectId = projectId,
            WorkflowId = body?.WorkflowId ?? Guid.NewGuid(),
            CorrelationId = body?.CorrelationId ?? Guid.NewGuid().ToString("N"),
            ConfirmedDomainId = body?.DomainPackId ?? architecture?.DomainId,
            ConfirmedDomainVersion = body?.DomainPackVersion ?? architecture?.PackVersion,
            TechnologyId = body?.TechnologyPackId ?? architecture?.TechnologyPackId ?? "dotnet",
            TechnologyVersion = body?.TechnologyPackVersion ?? architecture?.TechnologyPackVersion ?? "1.0.0",
            Architecture = architecture,
            Requirements = requirements,
            ArchitectureApproved = architecture?.Approved == true || body?.ArchitectureApproved == true,
            FailArchitecture = body?.FailArchitecture == true,
            InjectInvalidOutput = body?.InjectInvalidOutput == true,
            InvalidAgentId = body?.InvalidAgentId
        }, cancellationToken);

        return Ok(result);
    }

    [HttpGet("review-findings")]
    public async Task<ActionResult<object>> Findings(Guid projectId, [FromQuery] Guid? runId, CancellationToken cancellationToken)
    {
        var findings = await _store.ListReviewFindingsAsync(projectId, runId, cancellationToken);
        return Ok(findings);
    }

    [HttpGet("corrections")]
    public async Task<ActionResult<object>> Corrections(Guid projectId, [FromQuery] Guid? runId, CancellationToken cancellationToken)
    {
        var attempts = await _store.ListCorrectionAttemptsAsync(projectId, runId, cancellationToken);
        return Ok(attempts);
    }

    [HttpGet("routing")]
    public ActionResult<object> Routing([FromQuery] string taskType = "architecture", [FromQuery] string agentId = "solution-architect")
    {
        var decision = _router.Route(taskType, agentId, contextCharacters: 2000, requiresStructuredOutput: true);
        return Ok(new
        {
            decision,
            options = new
            {
                _options.MaxParallelTasks,
                _options.MaxRetries,
                _options.MaxModelCallsPerWorkflow,
                correction = _options.Correction
            },
            note = decision.RoutingImplemented
                ? "Provider preference metadata is available."
                : "Model routing metadata only; Mock provider does not switch live models."
        });
    }

    [HttpPost("correct")]
    public async Task<ActionResult<object>> Correct(Guid projectId, [FromBody] CorrectBody body, CancellationToken cancellationToken)
    {
        if (body.RunId == Guid.Empty || string.IsNullOrWhiteSpace(body.OutputPath))
        {
            return BadRequest(new { error = "Run id and output path are required." });
        }

        var prior = await _store.ListCorrectionAttemptsAsync(projectId, body.RunId, cancellationToken);
        var proposal = new CorrectionProposal
        {
            ProposalId = body.ProposalId == Guid.Empty ? Guid.NewGuid() : body.ProposalId,
            RunId = body.RunId,
            ProjectId = projectId,
            FailureEvidence = body.FailureEvidence ?? "",
            FailureSource = body.FailureSource ?? "unit-tests",
            TargetRelativePaths = body.Files?.Keys.ToList() ?? [],
            Description = body.Description ?? "",
            FilePatches = body.Files ?? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase),
            RemovesTests = body.RemovesTests,
            ChangesArchitecture = body.ChangesArchitecture,
            ChangesRequirements = body.ChangesRequirements,
            ChangesDomain = body.ChangesDomain,
            ChangesTechnology = body.ChangesTechnology,
            Authorized = body.Authorized
        };

        var result = _correction.Apply(new SelfCorrectionRequest
        {
            ProjectId = projectId,
            RunId = body.RunId,
            CorrelationId = body.CorrelationId ?? body.RunId.ToString("N"),
            GeneratedProjectRoot = body.OutputPath,
            FactoryGeneratedRoot = _generatedRoot,
            Proposal = proposal,
            PriorAttempts = prior.Count,
            PriorFilesChanged = body.PriorFilesChanged,
            Limits = _options.Correction,
            Rebuild = body.Rebuild,
            Actor = body.Actor ?? "human-authorized-correction"
        });

        if (result.Attempt is not null)
        {
            await _store.AddCorrectionAttemptAsync(result.Attempt, cancellationToken);
        }

        return Ok(result);
    }

    public sealed class CollaborateBody
    {
        public Guid? WorkflowId { get; set; }
        public string? CorrelationId { get; set; }
        public string? DomainPackId { get; set; }
        public string? DomainPackVersion { get; set; }
        public string? TechnologyPackId { get; set; }
        public string? TechnologyPackVersion { get; set; }
        public bool? ArchitectureApproved { get; set; }
        public bool? FailArchitecture { get; set; }
        public bool? InjectInvalidOutput { get; set; }
        public string? InvalidAgentId { get; set; }
    }

    public sealed class CorrectBody
    {
        public Guid RunId { get; set; }
        public Guid ProposalId { get; set; }
        public string? OutputPath { get; set; }
        public string? FailureEvidence { get; set; }
        public string? FailureSource { get; set; }
        public string? Description { get; set; }
        public string? CorrelationId { get; set; }
        public string? Actor { get; set; }
        public bool Authorized { get; set; }
        public bool Rebuild { get; set; }
        public bool RemovesTests { get; set; }
        public bool ChangesArchitecture { get; set; }
        public bool ChangesRequirements { get; set; }
        public bool ChangesDomain { get; set; }
        public bool ChangesTechnology { get; set; }
        public int PriorFilesChanged { get; set; }
        public Dictionary<string, string>? Files { get; set; }
    }
}
