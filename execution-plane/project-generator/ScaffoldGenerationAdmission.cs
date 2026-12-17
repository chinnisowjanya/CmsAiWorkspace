using EodbFactory.Domain;
using EodbFactory.DomainPacks;
using EodbFactory.TechnologyPacks;
using EodbFactory.Validation;

namespace EodbFactory.Generation;

public sealed class ScaffoldGenerationAdmission : IScaffoldGenerationAdmission
{
    private readonly IDomainPackRegistry _domains;
    private readonly ITechnologyPackRegistry _technologies;
    private readonly ITechnologyCompatibilityService _compatibility;

    public ScaffoldGenerationAdmission(
        IDomainPackRegistry domains,
        ITechnologyPackRegistry technologies,
        ITechnologyCompatibilityService compatibility)
    {
        _domains = domains;
        _technologies = technologies;
        _compatibility = compatibility;
    }

    public ScaffoldGenerationResult Evaluate(ScaffoldGenerationRequest request)
    {
        var failures = new List<string>();
        var capabilityId = string.IsNullOrWhiteSpace(request.CapabilityId)
            ? DotNetScaffoldCapability.Id
            : request.CapabilityId.Trim();

        if (!request.DomainConfirmed)
        {
            failures.Add("Domain confirmation is missing.");
        }

        if (string.IsNullOrWhiteSpace(request.DomainPackId))
        {
            failures.Add("Domain pack id is required.");
        }
        else if (_domains.Find(request.DomainPackId, request.DomainPackVersion) is null)
        {
            failures.Add($"Domain pack '{request.DomainPackId}' is not registered. The eodb pack is not a substitute.");
        }
        else
        {
            var domain = _domains.Require(request.DomainPackId, request.DomainPackVersion);
            if (capabilityId.Equals(DotNetScaffoldCapability.Id, StringComparison.OrdinalIgnoreCase))
            {
                var hasSlice = domain.Manifest.Slices.Any(slice =>
                    slice.Id.Equals(DotNetScaffoldCapability.Id, StringComparison.OrdinalIgnoreCase) &&
                    slice.Status == DomainSliceStatus.Implemented);
                if (!hasSlice)
                {
                    failures.Add(
                        domain.Manifest.DomainId.Equals(EodbDomainPack.DomainId, StringComparison.OrdinalIgnoreCase)
                            ? "The eodb domain pack does not declare modular-monolith-scaffold as an implemented slice."
                            : $"Domain pack '{domain.Manifest.DomainId}' does not declare modular-monolith-scaffold as an implemented slice.");
                }
            }
        }

        if (string.IsNullOrWhiteSpace(request.TechnologyPackId))
        {
            failures.Add("Technology pack id is required.");
        }
        else if (!_technologies.IsCapabilityImplemented(request.TechnologyPackId, request.TechnologyPackVersion, capabilityId))
        {
            failures.Add($"Capability '{capabilityId}' is not implemented on technology pack '{request.TechnologyPackId}'.");
        }

        var compatibility = _compatibility.Evaluate(new TechnologyCompatibilityRequest
        {
            DomainPackId = request.DomainPackId,
            DomainPackVersion = request.DomainPackVersion,
            DomainConfirmed = request.DomainConfirmed,
            TechnologyPackId = request.TechnologyPackId,
            TechnologyPackVersion = request.TechnologyPackVersion,
            CapabilityId = capabilityId,
            RequestedArchitecturePattern = request.Blueprint.ArchitecturePattern,
            RequestedDatabase = request.Blueprint.Database
        });
        if (!compatibility.GenerationMayProceed)
        {
            failures.AddRange(compatibility.Reasons);
        }

        if (!request.ArchitectureApproved || !request.Blueprint.Approved)
        {
            failures.Add("Architecture blueprint is not approved.");
        }

        if (!request.WriteApproved || !request.Blueprint.WriteApproved)
        {
            failures.Add("Write approval is missing.");
        }

        if (request.Requirements.Count == 0)
        {
            failures.Add("Accepted generation requirements are required.");
        }
        else if (!request.Requirements.Any(record =>
                     record.StatementStatus != StatementStatus.Unresolved &&
                     StatementAssessor.IsGenerationInput(record)))
        {
            failures.Add("No accepted generation requirements are available.");
        }

        if (string.IsNullOrWhiteSpace(request.DestinationRoot))
        {
            failures.Add("Generation destination is required.");
        }
        else
        {
            try
            {
                ValidateDestination(request.DestinationRoot, request.OutputSlug ?? request.Blueprint.OutputSlug);
            }
            catch (Exception ex) when (ex is InvalidOperationException or ArgumentException)
            {
                failures.Add(ex.Message);
            }
        }

        if (capabilityId.Equals(InvestorGenerationAdmission.InvestorSliceId, StringComparison.OrdinalIgnoreCase))
        {
            failures.Add("The generic scaffold generator does not implement investor-application.");
        }

        if (failures.Count > 0)
        {
            var unsupported = failures.Any(item =>
                item.Contains("not registered", StringComparison.OrdinalIgnoreCase) ||
                item.Contains("not implemented", StringComparison.OrdinalIgnoreCase));
            return new ScaffoldGenerationResult
            {
                GenerationId = request.CorrelationId == Guid.Empty ? Guid.NewGuid() : request.CorrelationId,
                Status = unsupported ? ScaffoldGenerationStatus.Unsupported : ScaffoldGenerationStatus.Blocked,
                DomainPackId = request.DomainPackId,
                DomainPackVersion = request.DomainPackVersion,
                TechnologyPackId = request.TechnologyPackId,
                TechnologyPackVersion = request.TechnologyPackVersion,
                AdmissionFailures = failures,
                Detail = string.Join(" ", failures),
                FilesWritten = false
            };
        }

        return new ScaffoldGenerationResult
        {
            GenerationId = request.CorrelationId == Guid.Empty ? Guid.NewGuid() : request.CorrelationId,
            Status = ScaffoldGenerationStatus.Succeeded,
            DomainPackId = request.DomainPackId,
            DomainPackVersion = request.DomainPackVersion,
            TechnologyPackId = request.TechnologyPackId,
            TechnologyPackVersion = request.TechnologyPackVersion,
            Detail = "Admission checks passed.",
            FilesWritten = false
        };
    }

    public static string ResolveOutputPath(string destinationRoot, string? outputSlug)
    {
        var root = Path.GetFullPath(destinationRoot);
        var slug = string.IsNullOrWhiteSpace(outputSlug) ? "GeneratedApplication" : outputSlug.Trim();
        if (Path.IsPathRooted(slug) ||
            slug.Contains("..", StringComparison.Ordinal) ||
            slug.IndexOfAny(['/', '\\', ':', '"', '<', '>', '|']) >= 0 ||
            slug.Any(character => char.IsControl(character)) ||
            !slug.All(character => char.IsLetterOrDigit(character) || character is '-' or '_'))
        {
            throw new InvalidOperationException("Output slug must be a relative folder name without path separators or traversal.");
        }

        var full = Path.GetFullPath(Path.Combine(root, slug));
        var rootWithSlash = root.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        if (!full.StartsWith(rootWithSlash, comparison))
        {
            throw new InvalidOperationException("Path escapes the allowed root.");
        }

        if (Directory.Exists(full) || File.Exists(full))
        {
            throw new InvalidOperationException($"Generated project already exists at {full}. The factory will not overwrite it.");
        }

        return full;
    }

    private static void ValidateDestination(string destinationRoot, string? outputSlug)
    {
        if (!string.IsNullOrWhiteSpace(outputSlug) && Path.IsPathRooted(outputSlug))
        {
            throw new InvalidOperationException("Absolute output paths are rejected.");
        }

        _ = ResolveOutputPath(destinationRoot, outputSlug);
    }
}
