using EodbFactory.Domain;
using Microsoft.AspNetCore.Mvc;

namespace EodbFactory.Api.Controllers;

[ApiController]
[Route("api/projects/{projectId:guid}")]
public sealed class ValidationController : ControllerBase
{
    private readonly IFactoryStore _store;

    public ValidationController(IFactoryStore store) => _store = store;

    [HttpGet("validation")]
    public async Task<ActionResult<object>> Latest(Guid projectId, [FromQuery] Guid? runId, CancellationToken cancellationToken)
    {
        _ = await _store.GetProjectAsync(projectId, cancellationToken) ?? throw new InvalidOperationException("Project was not found.");
        var stages = await _store.ListValidationResultsAsync(projectId, runId, cancellationToken);
        if (stages.Count == 0)
        {
            return NotFound(new { error = "No validation report is stored for this project." });
        }

        var selectedRun = runId ?? stages[0].RunId;
        var reportStages = stages.Where(stage => stage.RunId == selectedRun).OrderBy(stage => stage.StageNumber).ToList();
        return Ok(new
        {
            projectId,
            runId = selectedRun,
            stageCount = reportStages.Count,
            productionReady = false,
            stages = reportStages.Select(stage => new
            {
                stage.StageNumber,
                stage.StageName,
                status = ValidationStageStatusParser.Format(stage.Status),
                stage.Detail,
                stage.CreatedAt
            })
        });
    }

    [HttpGet("blueprint")]
    public async Task<ActionResult<object>> Blueprint(Guid projectId, CancellationToken cancellationToken)
    {
        var blueprint = await _store.GetBlueprintAsync(projectId, cancellationToken);
        return blueprint is null
            ? NotFound(new { error = "No blueprint is stored for this project." })
            : Ok(new
            {
                blueprint.ProjectId,
                blueprint.Approved,
                blueprint.ApprovedBy,
                blueprint.Version,
                blueprint.DocumentKind,
                blueprint.UpdatedAt,
                document = FactoryJson.Deserialize<object>(blueprint.Json)
            });
    }

    [HttpGet("generation")]
    public async Task<ActionResult<object>> Generation(Guid projectId, CancellationToken cancellationToken)
    {
        _ = await _store.GetProjectAsync(projectId, cancellationToken) ?? throw new InvalidOperationException("Project was not found.");
        var artifacts = await _store.ListArtifactsAsync(projectId, cancellationToken);
        var project = artifacts.FirstOrDefault(item => item.Kind == "project");
        if (project is null || string.IsNullOrWhiteSpace(project.Content) || !Directory.Exists(project.Content))
        {
            return NotFound(new { error = "No generated project artifact is stored for this project." });
        }

        var manifestPath = Path.Combine(project.Content, "generation-manifest.json");
        object? manifest = null;
        if (System.IO.File.Exists(manifestPath))
        {
            manifest = FactoryJson.Deserialize<object>(await System.IO.File.ReadAllTextAsync(manifestPath, cancellationToken));
        }

        return Ok(new
        {
            projectId,
            outputPath = project.Content,
            hasManifest = manifest is not null,
            manifest
        });
    }
}
