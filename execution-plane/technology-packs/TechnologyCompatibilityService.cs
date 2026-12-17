using EodbFactory.Domain;
using EodbFactory.DomainPacks;

namespace EodbFactory.TechnologyPacks;

public sealed class TechnologyCompatibilityService : ITechnologyCompatibilityService
{
    private readonly IDomainPackRegistry _domains;
    private readonly ITechnologyPackRegistry _technologies;

    public TechnologyCompatibilityService(IDomainPackRegistry domains, ITechnologyPackRegistry technologies)
    {
        _domains = domains;
        _technologies = technologies;
    }

    public TechnologyCompatibilityResult Evaluate(TechnologyCompatibilityRequest request)
    {
        var domainId = Clean(request.DomainPackId);
        var domainVersion = Clean(request.DomainPackVersion);
        var technologyId = Clean(request.TechnologyPackId);
        var technologyVersion = Clean(request.TechnologyPackVersion);
        var capabilityId = Clean(request.CapabilityId) ?? DotNetTechnologyPack.InvestorCapabilityId;
        var reasons = new List<string>();
        var unsupported = new List<string>();

        if (domainId is null)
        {
            return Result(
                TechnologyCompatibilityStatus.RequiresConfirmation,
                "",
                domainVersion,
                technologyId ?? "",
                technologyVersion,
                capabilityId,
                ["A confirmed domain pack id is required. The eodb pack is not assumed."],
                unsupported,
                humanApprovalRequired: true,
                generationMayProceed: false);
        }

        if (!request.DomainConfirmed)
        {
            return Result(
                TechnologyCompatibilityStatus.RequiresConfirmation,
                domainId,
                domainVersion,
                technologyId ?? "",
                technologyVersion,
                capabilityId,
                ["Domain confirmation is missing. Generation is not authorized."],
                unsupported,
                humanApprovalRequired: true,
                generationMayProceed: false);
        }

        IDomainPack? domainPack;
        try
        {
            domainPack = _domains.Find(domainId, domainVersion);
        }
        catch (InvalidOperationException ex)
        {
            return Result(
                TechnologyCompatibilityStatus.Unsupported,
                domainId,
                domainVersion,
                technologyId ?? "",
                technologyVersion,
                capabilityId,
                [ex.Message],
                unsupported,
                humanApprovalRequired: false,
                generationMayProceed: false);
        }

        if (domainPack is null)
        {
            return Result(
                TechnologyCompatibilityStatus.Unsupported,
                domainId,
                domainVersion,
                technologyId ?? "",
                technologyVersion,
                capabilityId,
                [$"Domain pack '{domainId}' is not registered. The eodb pack is not a substitute."],
                unsupported,
                humanApprovalRequired: false,
                generationMayProceed: false);
        }

        domainId = domainPack.Manifest.DomainId;
        domainVersion = domainPack.Manifest.Version;

        if (technologyId is null)
        {
            return Result(
                TechnologyCompatibilityStatus.Unsupported,
                domainId,
                domainVersion,
                "",
                technologyVersion,
                capabilityId,
                ["A technology pack id is required. The dotnet pack is not assumed."],
                unsupported,
                humanApprovalRequired: false,
                generationMayProceed: false);
        }

        ITechnologyPack? technologyPack;
        try
        {
            technologyPack = _technologies.Find(technologyId, technologyVersion);
        }
        catch (InvalidOperationException ex)
        {
            return Result(
                TechnologyCompatibilityStatus.Unsupported,
                domainId,
                domainVersion,
                technologyId,
                technologyVersion,
                capabilityId,
                [ex.Message],
                unsupported,
                humanApprovalRequired: false,
                generationMayProceed: false);
        }

        if (technologyPack is null)
        {
            return Result(
                TechnologyCompatibilityStatus.Unsupported,
                domainId,
                domainVersion,
                technologyId,
                technologyVersion,
                capabilityId,
                [$"Technology pack '{technologyId}' is not registered. The dotnet pack is not a substitute."],
                unsupported,
                humanApprovalRequired: false,
                generationMayProceed: false);
        }

        technologyId = technologyPack.Manifest.TechnologyId;
        technologyVersion = technologyPack.Manifest.Version;

        // Generic modular-monolith-scaffold is domain-neutral at the tech-pack layer; domain pack
        // slice registration is enforced separately by ScaffoldGenerationAdmission.
        var isScaffoldCapability = capabilityId.Equals(
            DotNetTechnologyPack.ScaffoldCapabilityId,
            StringComparison.OrdinalIgnoreCase);
        if (!isScaffoldCapability &&
            !technologyPack.Manifest.AllowedDomainIds.Contains(domainId, StringComparer.OrdinalIgnoreCase))
        {
            return Result(
                TechnologyCompatibilityStatus.Incompatible,
                domainId,
                domainVersion,
                technologyId,
                technologyVersion,
                capabilityId,
                [$"Domain '{domainId}' is not allowed for technology pack '{technologyId}'."],
                unsupported,
                humanApprovalRequired: false,
                generationMayProceed: false);
        }

        var capability = technologyPack.FindCapability(capabilityId);
        if (capability is null)
        {
            unsupported.Add(capabilityId);
            return Result(
                TechnologyCompatibilityStatus.Unsupported,
                domainId,
                domainVersion,
                technologyId,
                technologyVersion,
                capabilityId,
                [$"Capability '{capabilityId}' is not listed on technology pack '{technologyId}'."],
                unsupported,
                humanApprovalRequired: false,
                generationMayProceed: false);
        }

        if (capability.Status != TechnologyCapabilityStatus.Implemented ||
            string.IsNullOrWhiteSpace(capability.ImplementationComponent))
        {
            unsupported.Add(capability.Id);
            reasons.Add(
                $"Capability '{capability.Id}' status is {TechnologyCapabilityStatusParser.Format(capability.Status)}. Planned or unimplemented capabilities do not authorize generation.");
            return Result(
                TechnologyCompatibilityStatus.Unsupported,
                domainId,
                domainVersion,
                technologyId,
                technologyVersion,
                capability.Id,
                reasons,
                unsupported,
                humanApprovalRequired: false,
                generationMayProceed: false);
        }

        if (capability.Id.Equals(DotNetTechnologyPack.InvestorCapabilityId, StringComparison.OrdinalIgnoreCase) &&
            !domainId.Equals(EodbDomainPack.DomainId, StringComparison.OrdinalIgnoreCase))
        {
            return Result(
                TechnologyCompatibilityStatus.Incompatible,
                domainId,
                domainVersion,
                technologyId,
                technologyVersion,
                capability.Id,
                ["The investor-application capability requires domain eodb."],
                unsupported,
                humanApprovalRequired: false,
                generationMayProceed: false);
        }

        var architecture = Clean(request.RequestedArchitecturePattern);
        if (architecture is not null &&
            !technologyPack.Manifest.ArchitecturePatterns.Contains(architecture, StringComparer.OrdinalIgnoreCase))
        {
            reasons.Add($"Architecture pattern '{architecture}' is not listed on technology pack '{technologyId}'.");
            return Result(
                TechnologyCompatibilityStatus.Unsupported,
                domainId,
                domainVersion,
                technologyId,
                technologyVersion,
                capability.Id,
                reasons,
                unsupported,
                humanApprovalRequired: false,
                generationMayProceed: false);
        }

        var database = Clean(request.RequestedDatabase);
        if (database is not null &&
            !technologyPack.Manifest.Databases.Contains(database, StringComparer.OrdinalIgnoreCase))
        {
            reasons.Add($"Database '{database}' is not listed on technology pack '{technologyId}'.");
            return Result(
                TechnologyCompatibilityStatus.Unsupported,
                domainId,
                domainVersion,
                technologyId,
                technologyVersion,
                capability.Id,
                reasons,
                unsupported,
                humanApprovalRequired: false,
                generationMayProceed: false);
        }

        if (capability.Id.Equals(DotNetTechnologyPack.InvestorCapabilityId, StringComparison.OrdinalIgnoreCase))
        {
            var admission = InvestorGenerationAdmission.Evaluate(domainId, technologyId, capability.Id);
            if (admission.Status != GenerationAdmissionStatus.Admitted)
            {
                reasons.Add(admission.Reason);
                unsupported.Add(capability.Id);
                return Result(
                    TechnologyCompatibilityStatus.Unsupported,
                    domainId,
                    domainVersion,
                    technologyId,
                    technologyVersion,
                    capability.Id,
                    reasons,
                    unsupported,
                    humanApprovalRequired: false,
                    generationMayProceed: false);
            }
        }

        reasons.Add(
            $"Compatible: domain '{domainId}'@{domainVersion}, technology '{technologyId}'@{technologyVersion}, capability '{capability.Id}' backed by {capability.ImplementationComponent}.");
        reasons.Add("Human approval at solution-architect remains required before files are written.");
        return Result(
            TechnologyCompatibilityStatus.Compatible,
            domainId,
            domainVersion,
            technologyId,
            technologyVersion,
            capability.Id,
            reasons,
            unsupported,
            humanApprovalRequired: true,
            generationMayProceed: true);
    }

    public TechnologySelection InspectSelection(TechnologyCompatibilityRequest request)
    {
        var evaluation = Evaluate(request);
        var technology = string.IsNullOrWhiteSpace(evaluation.TechnologyPackId)
            ? null
            : _technologies.Find(evaluation.TechnologyPackId, evaluation.TechnologyPackVersion);
        var unsupported = evaluation.UnsupportedCapabilities.ToList();
        if (technology is not null)
        {
            foreach (var capability in technology.Capabilities.Where(item => item.Status != TechnologyCapabilityStatus.Implemented))
            {
                if (!unsupported.Contains(capability.Id, StringComparer.OrdinalIgnoreCase))
                {
                    unsupported.Add(capability.Id);
                }
            }
        }

        var selected = evaluation.Status == TechnologyCompatibilityStatus.Compatible ? technology : null;
        return new TechnologySelection
        {
            RequestedTechnologyId = Clean(request.TechnologyPackId),
            SelectedTechnologyId = selected?.Manifest.TechnologyId,
            SelectedVersion = selected?.Manifest.Version,
            RequestedArchitecturePattern = Clean(request.RequestedArchitecturePattern),
            SelectedArchitecturePattern = selected?.Manifest.ArchitecturePatterns.FirstOrDefault(),
            RequestedDatabase = Clean(request.RequestedDatabase),
            SelectedDatabase = selected?.Manifest.Databases.FirstOrDefault(),
            RequiredCapabilities = string.IsNullOrWhiteSpace(evaluation.CapabilityId) ? [] : [evaluation.CapabilityId],
            UnsupportedCapabilities = unsupported,
            Rationale = string.Join(" ", evaluation.Reasons),
            SelectionGeneratesProject = false
        };
    }

    private static TechnologyCompatibilityResult Result(
        TechnologyCompatibilityStatus status,
        string domainPackId,
        string? domainPackVersion,
        string technologyPackId,
        string? technologyPackVersion,
        string capabilityId,
        IReadOnlyList<string> reasons,
        IReadOnlyList<string> unsupported,
        bool humanApprovalRequired,
        bool generationMayProceed) =>
        new()
        {
            Status = status,
            DomainPackId = domainPackId,
            DomainPackVersion = domainPackVersion,
            TechnologyPackId = technologyPackId,
            TechnologyPackVersion = technologyPackVersion,
            CapabilityId = capabilityId,
            Reasons = reasons.ToList(),
            UnsupportedCapabilities = unsupported.ToList(),
            HumanApprovalRequired = humanApprovalRequired,
            GenerationMayProceed = generationMayProceed && status == TechnologyCompatibilityStatus.Compatible
        };

    private static string? Clean(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
