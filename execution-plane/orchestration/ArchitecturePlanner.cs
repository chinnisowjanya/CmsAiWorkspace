using EodbFactory.Domain;
using EodbFactory.DomainPacks;
using EodbFactory.Generation;
using EodbFactory.TechnologyPacks;

namespace EodbFactory.Orchestration;

public sealed class ArchitecturePlanner : IArchitecturePlanner
{
    private readonly ITechnologyPackRegistry _technologies;
    private readonly IDomainPackRegistry _domains;
    private readonly ITechnologyCompatibilityService _compatibility;
    private readonly IIntegrationPlanner? _integrations;

    public ArchitecturePlanner(
        ITechnologyPackRegistry technologies,
        IDomainPackRegistry domains,
        ITechnologyCompatibilityService compatibility,
        IIntegrationPlanner? integrations = null)
    {
        _technologies = technologies;
        _domains = domains;
        _compatibility = compatibility;
        _integrations = integrations;
    }

    public ArchitectureBlueprint Plan(ArchitecturePlanningRequest request)
    {
        var requirements = request.Requirements ?? [];
        var explicitRows = requirements.Where(StatementAssessor.IsGenerationInput).ToList();
        var unresolved = requirements
            .Where(record => record.StatementStatus == StatementStatus.Unresolved)
            .Select(record => record.RequirementKey + ": " + record.Text)
            .ToList();
        var gaps = explicitRows
            .Where(record => record.GapReason is not null)
            .Select(record => record.RequirementKey + ": " + record.GapReason)
            .ToList();
        var modules = explicitRows
            .Select(record => record.ModuleKey)
            .Where(key => !string.IsNullOrWhiteSpace(key))
            .Distinct()
            .Cast<string>()
            .ToList();

        var assumptions = new List<string>();
        var technologyId = string.IsNullOrWhiteSpace(request.RequestedTechnologyPackId)
            ? DotNetTechnologyPack.TechnologyId
            : request.RequestedTechnologyPackId.Trim();
        var technologyVersion = string.IsNullOrWhiteSpace(request.RequestedTechnologyPackVersion)
            ? DotNetTechnologyPack.Version
            : request.RequestedTechnologyPackVersion.Trim();
        if (string.IsNullOrWhiteSpace(request.RequestedTechnologyPackId))
        {
            assumptions.Add("Technology pack defaulted to dotnet 1.0.0 because no technology was requested.");
        }

        var technology = _technologies.Find(technologyId, technologyVersion);
        if (technology is null)
        {
            assumptions.Add($"Requested technology '{technologyId}' is not registered and cannot be generated.");
        }

        var domainId = request.DomainConfirmed ? (request.ConfirmedDomainId ?? "").Trim() : "";
        var packVersion = request.ConfirmedPackVersion?.Trim();
        var ready = true;
        var reasons = new List<string>();
        if (!request.DomainConfirmed || string.IsNullOrWhiteSpace(domainId))
        {
            ready = false;
            reasons.Add("Confirmed domain is required before the blueprint is ready.");
        }
        else if (_domains.Find(domainId, packVersion) is null)
        {
            ready = false;
            reasons.Add($"Domain pack '{domainId}' is not registered. The eodb pack is not a substitute.");
        }

        if (explicitRows.Count == 0)
        {
            ready = false;
            reasons.Add("Approved explicit requirements are required before the blueprint is ready.");
        }

        var sliceId = string.IsNullOrWhiteSpace(request.RequestedSliceId)
            ? (domainId.Equals(EodbDomainPack.DomainId, StringComparison.OrdinalIgnoreCase)
                ? DotNetTechnologyPack.InvestorCapabilityId
                : "modular-monolith-scaffold")
            : request.RequestedSliceId.Trim();

        var compatibility = _compatibility.Evaluate(new TechnologyCompatibilityRequest
        {
            DomainPackId = string.IsNullOrWhiteSpace(domainId) ? null : domainId,
            DomainPackVersion = packVersion,
            DomainConfirmed = request.DomainConfirmed,
            TechnologyPackId = technology?.Manifest.TechnologyId ?? technologyId,
            TechnologyPackVersion = technology?.Manifest.Version ?? technologyVersion,
            CapabilityId = sliceId
        });

        var domainPack = string.IsNullOrWhiteSpace(domainId) ? null : _domains.Find(domainId, packVersion);
        var domainDeclaresScaffold = domainPack?.Manifest.Slices.Any(slice =>
            slice.Id.Equals(DotNetTechnologyPack.ScaffoldCapabilityId, StringComparison.OrdinalIgnoreCase) &&
            slice.Status == DomainSliceStatus.Implemented) == true;

        var isInvestor = domainId.Equals(EodbDomainPack.DomainId, StringComparison.OrdinalIgnoreCase) &&
                         sliceId.Equals(DotNetTechnologyPack.InvestorCapabilityId, StringComparison.OrdinalIgnoreCase) &&
                         compatibility.Status == TechnologyCompatibilityStatus.Compatible;

        var isScaffold = sliceId.Equals(DotNetTechnologyPack.ScaffoldCapabilityId, StringComparison.OrdinalIgnoreCase) &&
                         compatibility.Status == TechnologyCompatibilityStatus.Compatible &&
                         domainDeclaresScaffold &&
                         technology?.IsCapabilityImplemented(DotNetTechnologyPack.ScaffoldCapabilityId) == true;

        var notGenerated = new List<string>();
        if (compatibility.Status != TechnologyCompatibilityStatus.Compatible ||
            (sliceId.Equals(DotNetTechnologyPack.ScaffoldCapabilityId, StringComparison.OrdinalIgnoreCase) && !isScaffold))
        {
            notGenerated.Add(sliceId);
            notGenerated.AddRange(compatibility.UnsupportedCapabilities);
            if (!domainId.Equals(EodbDomainPack.DomainId, StringComparison.OrdinalIgnoreCase))
            {
                notGenerated.Add("investor-application");
                assumptions.Add("Non-EODB domains do not use the investor-application generator.");
            }

            if (sliceId.Equals(DotNetTechnologyPack.ScaffoldCapabilityId, StringComparison.OrdinalIgnoreCase) &&
                !domainDeclaresScaffold &&
                domainPack is not null)
            {
                assumptions.Add($"Domain pack '{domainId}' does not declare modular-monolith-scaffold as an implemented slice.");
            }
        }

        foreach (var module in modules.Where(module => module != "investor-registration" && module != "investor-application"))
        {
            if (!notGenerated.Contains(module, StringComparer.OrdinalIgnoreCase))
            {
                notGenerated.Add(module);
            }
        }

        var slug = string.IsNullOrWhiteSpace(request.JurisdictionCode)
            ? "PROJECT"
            : request.JurisdictionCode.Trim().ToUpperInvariant();
        if (isInvestor)
        {
            slug = $"{slug}-EODB";
        }
        else if (isScaffold && !string.IsNullOrWhiteSpace(slug))
        {
            slug = $"{slug}-SCAFFOLD";
        }

        var decisions = new List<ArchitectureDecision>
        {
            new()
            {
                Title = "Modular monolith default",
                Rationale = "ADR-001 and the only implemented technology pack emit a single deployable host unless a requirement forces a split.",
                RequirementKeys = explicitRows.Take(3).Select(record => record.RequirementKey).ToList()
            }
        };
        if (isInvestor)
        {
            decisions.Add(new ArchitectureDecision
            {
                Title = "Investor-application slice",
                Rationale = "Confirmed domain eodb and implemented capability investor-application authorize the existing ProjectGenerator.",
                RequirementKeys = explicitRows.Where(record => record.ModuleKey == "investor-registration").Select(record => record.RequirementKey).Take(3).ToList()
            });
        }
        else if (isScaffold)
        {
            decisions.Add(new ArchitectureDecision
            {
                Title = "Generic modular-monolith scaffold",
                Rationale = "Confirmed domain pack declares modular-monolith-scaffold and the dotnet technology pack marks GenericScaffoldGenerator implemented.",
                RequirementKeys = explicitRows.Take(3).Select(record => record.RequirementKey).ToList()
            });
        }
        else
        {
            decisions.Add(new ArchitectureDecision
            {
                Title = "Generation unimplemented for this domain/slice",
                Rationale = string.Join(" ", compatibility.Reasons.DefaultIfEmpty("No implemented generation capability is registered for this combination.")),
                RequirementKeys = explicitRows.Take(3).Select(record => record.RequirementKey).ToList()
            });
        }

        foreach (var reason in reasons)
        {
            assumptions.Add(reason);
        }

        var integrationBoundaries = _integrations is null || request.IntegrationRequirements is null
            ? new List<IntegrationBoundary>()
            : _integrations.Plan(request.IntegrationRequirements, technology?.Manifest.TechnologyId ?? technologyId).ToList();
        foreach (var boundary in integrationBoundaries.Where(item => !item.MayGenerate))
        {
            if (!notGenerated.Contains(boundary.CapabilityId, StringComparer.OrdinalIgnoreCase))
            {
                notGenerated.Add(boundary.CapabilityId);
            }

            unresolved.AddRange(boundary.UnresolvedQuestions.Select(question => boundary.RequirementId + ": " + question));
        }

        if (integrationBoundaries.Count > 0)
        {
            decisions.Add(new ArchitectureDecision
            {
                Title = "Integration boundaries",
                Rationale = "Approved integration requirements are planned as modular adapters inside the selected architecture pattern. Unsupported capabilities remain Unimplemented.",
                RequirementKeys = integrationBoundaries.Select(item => item.RequirementId).Distinct().Take(5).ToList()
            });
            assumptions.Add("Integration adapters do not imply live external connectivity.");
        }

        return new ArchitectureBlueprint
        {
            DomainId = domainId,
            PackVersion = packVersion,
            TechnologyPackId = technology?.Manifest.TechnologyId ?? technologyId,
            TechnologyPackVersion = technology?.Manifest.Version ?? technologyVersion,
            SliceId = sliceId,
            TargetFramework = technology?.Manifest.Frameworks.FirstOrDefault(item => item.StartsWith("net", StringComparison.OrdinalIgnoreCase)) ?? "net10.0",
            Database = technology?.Manifest.Databases.FirstOrDefault() ?? "sqlite",
            ArchitecturePattern = technology?.Manifest.ArchitecturePatterns.FirstOrDefault() ?? "modular-monolith",
            OutputSlug = slug,
            JurisdictionCode = request.JurisdictionCode,
            DisplayName = request.DisplayName,
            Ready = ready,
            Approved = false,
            WriteApproved = false,
            Modules = modules,
            Gaps = gaps,
            Assumptions = assumptions,
            NotGenerated = notGenerated.Distinct(StringComparer.OrdinalIgnoreCase).ToList(),
            Unresolved = unresolved.Distinct(StringComparer.Ordinal).ToList(),
            Decisions = decisions,
            Endpoints = isInvestor
                ?
                [
                    new PlannedEndpoint { Method = "POST", Path = "/api/investor-applications", Purpose = "Submit an investor application" },
                    new PlannedEndpoint { Method = "GET", Path = "/api/investor-applications/{id}", Purpose = "Read an investor application" }
                ]
                : isScaffold
                    ?
                    [
                        new PlannedEndpoint { Method = "GET", Path = "/health", Purpose = "Health check" },
                        new PlannedEndpoint { Method = "POST", Path = "/api/records", Purpose = "Create a record from accepted entity requirements" }
                    ]
                    : [],
            Provenance = request.Provenance.Take(8).ToList(),
            Sql = isInvestor ? DatabaseScript.InvestorApplication() : "",
            TechnologyRationale =
                $"Pack {technology?.Manifest.TechnologyId ?? technologyId} " +
                $"{technology?.Manifest.Version ?? technologyVersion}, " +
                $"maturity {(technology is null ? "unavailable" : TechnologyPackMaturityParser.Format(technology.Manifest.Maturity))}, " +
                $"slice {sliceId}. Compatibility: {TechnologyCompatibilityStatusParser.Format(compatibility.Status)}.",
            Integrations = integrationBoundaries
        };
    }
}
