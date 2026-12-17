using EodbFactory.Domain;
using Microsoft.AspNetCore.Mvc;

namespace EodbFactory.Api.Controllers;

[ApiController]
[Route("api/technology-packs")]
public sealed class TechnologyPackController : ControllerBase
{
    private readonly ITechnologyPackRegistry _registry;
    private readonly ITechnologyCompatibilityService _compatibility;

    public TechnologyPackController(ITechnologyPackRegistry registry, ITechnologyCompatibilityService compatibility)
    {
        _registry = registry;
        _compatibility = compatibility;
    }

    [HttpGet]
    public IReadOnlyList<object> List() =>
        _registry.List().Select(Describe).ToList();

    [HttpGet("{technologyId}")]
    public ActionResult<object> Get(string technologyId, [FromQuery] string? version = null)
    {
        var pack = _registry.Find(technologyId, version);
        if (pack is null)
        {
            return NotFound(new { error = $"Technology pack '{technologyId}' was not found." });
        }

        return Ok(Describe(pack.Manifest));
    }

    [HttpGet("{technologyId}/capabilities")]
    public ActionResult<IReadOnlyList<object>> Capabilities(string technologyId, [FromQuery] string? version = null)
    {
        var pack = _registry.Find(technologyId, version);
        if (pack is null)
        {
            return NotFound(new { error = $"Technology pack '{technologyId}' was not found." });
        }

        return Ok(pack.Capabilities.Select(DescribeCapability).ToList());
    }

    [HttpPost("compatibility")]
    public object Compatibility([FromBody] TechnologyCompatibilityBody body)
    {
        var result = _compatibility.Evaluate(new TechnologyCompatibilityRequest
        {
            DomainPackId = body.DomainPackId,
            DomainPackVersion = body.DomainPackVersion,
            DomainConfirmed = body.DomainConfirmed,
            TechnologyPackId = body.TechnologyPackId,
            TechnologyPackVersion = body.TechnologyPackVersion,
            CapabilityId = body.CapabilityId,
            RequestedArchitecturePattern = body.RequestedArchitecturePattern,
            RequestedDatabase = body.RequestedDatabase
        });

        return new
        {
            status = TechnologyCompatibilityStatusParser.Format(result.Status),
            result.DomainPackId,
            result.DomainPackVersion,
            result.TechnologyPackId,
            result.TechnologyPackVersion,
            result.CapabilityId,
            result.Reasons,
            result.UnsupportedCapabilities,
            result.HumanApprovalRequired,
            result.GenerationMayProceed
        };
    }

    private static object Describe(TechnologyPackManifest manifest) => new
    {
        manifest.TechnologyId,
        manifest.Name,
        manifest.Version,
        manifest.Description,
        maturity = TechnologyPackMaturityParser.Format(manifest.Maturity),
        manifest.Runtimes,
        manifest.Frameworks,
        manifest.Databases,
        manifest.ArchitecturePatterns,
        capabilities = manifest.Capabilities.Select(DescribeCapability).ToList(),
        manifest.ManifestLocation,
        manifest.ValidationStatus,
        manifest.GuidancePaths,
        validationRules = manifest.ValidationRules.Select(rule => new { rule.Id, rule.Description }).ToList(),
        manifest.AllowedDomainIds
    };

    private static object DescribeCapability(TechnologyCapability capability) => new
    {
        capability.Id,
        capability.Name,
        capability.Description,
        status = TechnologyCapabilityStatusParser.Format(capability.Status),
        capability.ImplementationComponent
    };
}

public sealed class TechnologyCompatibilityBody
{
    public string? DomainPackId { get; set; }
    public string? DomainPackVersion { get; set; }
    public bool DomainConfirmed { get; set; }
    public string? TechnologyPackId { get; set; }
    public string? TechnologyPackVersion { get; set; }
    public string? CapabilityId { get; set; }
    public string? RequestedArchitecturePattern { get; set; }
    public string? RequestedDatabase { get; set; }
}
