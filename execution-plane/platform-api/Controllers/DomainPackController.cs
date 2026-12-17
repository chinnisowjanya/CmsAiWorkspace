using System.Text.Json;
using EodbFactory.Domain;
using EodbFactory.DomainPacks;
using Microsoft.AspNetCore.Mvc;

namespace EodbFactory.Api.Controllers;

[ApiController]
[Route("api/domain-packs")]
public sealed class DomainPackController : ControllerBase
{
    private readonly IDomainPackRegistry _packs;
    private readonly string _factoryRoot;

    public DomainPackController(IDomainPackRegistry packs)
    {
        _packs = packs;
        _factoryRoot = FactoryPaths.Root;
    }

    [HttpGet]
    public ActionResult<object> List() =>
        Ok(_packs.List().Select(DescribeManifest).ToList());

    [HttpGet("{domainId}")]
    public ActionResult<object> Get(string domainId, [FromQuery] string? version)
    {
        var pack = _packs.Find(domainId, version);
        return pack is null
            ? NotFound(new { error = $"Domain pack '{domainId}' was not found. The eodb pack is not a substitute." })
            : Ok(DescribePack(pack));
    }

    [HttpGet("{domainId}/glossary")]
    public async Task<ActionResult<object>> Glossary(string domainId, [FromQuery] string? version, CancellationToken cancellationToken)
    {
        var pack = _packs.Find(domainId, version);
        if (pack is null)
        {
            return NotFound(new { error = $"Domain pack '{domainId}' was not found." });
        }

        var paths = pack.Manifest.GlossaryPaths;
        var sections = new List<object>();
        foreach (var relative in paths)
        {
            var full = Path.GetFullPath(Path.Combine(_factoryRoot, relative));
            if (!System.IO.File.Exists(full))
            {
                continue;
            }

            sections.Add(new
            {
                path = relative.Replace('\\', '/'),
                verificationStatus = "curated",
                text = await System.IO.File.ReadAllTextAsync(full, cancellationToken)
            });
        }

        return Ok(new
        {
            pack.Manifest.DomainId,
            pack.Manifest.Version,
            verificationStatus = "curated",
            note = "Glossary content is curated or illustrative unless a source marks it verified.",
            sections
        });
    }

    [HttpGet("{domainId}/capabilities")]
    public async Task<ActionResult<object>> Capabilities(string domainId, [FromQuery] string? version, CancellationToken cancellationToken)
    {
        var pack = _packs.Find(domainId, version);
        if (pack is null)
        {
            return NotFound(new { error = $"Domain pack '{domainId}' was not found." });
        }

        object? catalogue = null;
        if (!string.IsNullOrWhiteSpace(pack.Manifest.CapabilityCataloguePath))
        {
            var full = Path.GetFullPath(Path.Combine(_factoryRoot, pack.Manifest.CapabilityCataloguePath));
            if (System.IO.File.Exists(full))
            {
                catalogue = JsonSerializer.Deserialize<object>(await System.IO.File.ReadAllTextAsync(full, cancellationToken));
            }
        }

        return Ok(new
        {
            pack.Manifest.DomainId,
            pack.Manifest.Version,
            verificationStatus = "curated",
            note = "Catalogue capabilities are not implemented generation capabilities.",
            slices = pack.Manifest.Slices.Select(slice => new
            {
                slice.Id,
                status = slice.Status.ToString(),
                implementedSoftware = slice.Status == DomainSliceStatus.Implemented
            }),
            catalogue
        });
    }

    private static object DescribeManifest(DomainPackManifest manifest) => new
    {
        manifest.DomainId,
        manifest.Version,
        maturity = manifest.Maturity.ToString(),
        manifest.DisplayName,
        manifest.Description,
        slices = manifest.Slices.Select(slice => new { slice.Id, status = slice.Status.ToString() }),
        classifications = manifest.Classifications
    };

    private static object DescribePack(IDomainPack pack) => new
    {
        pack.Manifest.DomainId,
        pack.Manifest.Version,
        maturity = pack.Manifest.Maturity.ToString(),
        pack.Manifest.DisplayName,
        pack.Manifest.Description,
        pack.Manifest.Classifications,
        slices = pack.Manifest.Slices.Select(slice => new { slice.Id, status = slice.Status.ToString() }),
        knowledgeSources = pack.KnowledgeSources.Select(source => new { source.Kind, source.RelativePath }),
        moduleCount = pack.Modules.Count,
        catalogues = new
        {
            entities = pack.Manifest.EntityCataloguePath,
            processes = pack.Manifest.ProcessCataloguePath,
            rules = pack.Manifest.RuleCataloguePath,
            capabilities = pack.Manifest.CapabilityCataloguePath,
            integrations = pack.Manifest.IntegrationCataloguePath,
            classificationGuidance = pack.Manifest.ClassificationGuidancePath
        },
        verificationStatus = pack.Manifest.Maturity == DomainPackMaturity.Established ? "curated" : "curated",
        note = "Draft packs load for discovery and isolation. Catalogue entries are not verified business requirements."
    };
}
