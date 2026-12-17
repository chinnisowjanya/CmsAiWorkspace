using EodbFactory.Domain;
using EodbFactory.TechnologyPacks;

namespace EodbFactory.AiEngineering;

public sealed class GenerationPlanBuilder : IGenerationPlanBuilder
{
    public GenerationPlan Build(GenerationPlanRequest request)
    {
        if (request.ProjectId == Guid.Empty)
        {
            throw new ArgumentException("Project id is required.");
        }

        if (!request.ArchitectureApproved || request.Architecture is null || !request.Architecture.Approved)
        {
            throw new InvalidOperationException("Generation plan requires an approved architecture blueprint.");
        }

        var architecture = request.Architecture;
        var accepted = request.Requirements
            .Where(StatementAssessor.IsGenerationInput)
            .Select(record => record.RequirementKey)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var components = new List<GenerationPlanComponent>();
        var unsupported = architecture.NotGenerated.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var warnings = new List<string>(architecture.Unresolved);

        if (accepted.Count == 0)
        {
            warnings.Add("No accepted generation-input requirements were available for the plan.");
        }

        foreach (var module in architecture.Modules)
        {
            components.Add(new GenerationPlanComponent
            {
                ComponentId = "module:" + module,
                ComponentType = "module",
                Description = module,
                RequirementReferences = accepted.Take(3).ToList(),
                ArchitectureReferences = ["blueprint:" + architecture.BlueprintVersion],
                TechnologyCapability = architecture.SliceId,
                PlannedFilePaths = EstimateModulePaths(architecture.OutputSlug, module),
                GenerationStatus = unsupported.Contains(architecture.SliceId, StringComparer.OrdinalIgnoreCase)
                    ? "unsupported"
                    : "planned"
            });
        }

        foreach (var endpoint in architecture.Endpoints)
        {
            components.Add(new GenerationPlanComponent
            {
                ComponentId = "endpoint:" + endpoint.Method + ":" + endpoint.Path,
                ComponentType = "api-endpoint",
                Description = string.IsNullOrWhiteSpace(endpoint.Purpose) ? endpoint.Path : endpoint.Purpose,
                RequirementReferences = accepted.Take(3).ToList(),
                ArchitectureReferences = ["blueprint:" + architecture.BlueprintVersion],
                TechnologyCapability = architecture.SliceId,
                PlannedFilePaths =
                [
                    "api:" + endpoint.Method + ":" + endpoint.Path
                ],
                GenerationStatus = "planned"
            });
        }

        if (architecture.SliceId.Equals(DotNetTechnologyPack.ScaffoldCapabilityId, StringComparison.OrdinalIgnoreCase))
        {
            components.Add(new GenerationPlanComponent
            {
                ComponentId = "scaffold:solution",
                ComponentType = "solution",
                Description = "Domain-neutral modular monolith scaffold.",
                RequirementReferences = accepted,
                ArchitectureReferences = ["blueprint:" + architecture.BlueprintVersion],
                TechnologyCapability = DotNetTechnologyPack.ScaffoldCapabilityId,
                PlannedFilePaths =
                [
                    architecture.OutputSlug + ".sln",
                    "generation-manifest.json",
                    "tests/" + architecture.OutputSlug.Replace("-", ".") + ".UnitTests"
                ],
                GenerationStatus = unsupported.Contains(architecture.SliceId, StringComparer.OrdinalIgnoreCase)
                    ? "unsupported"
                    : "planned"
            });
        }
        else if (architecture.SliceId.Equals(DotNetTechnologyPack.InvestorCapabilityId, StringComparison.OrdinalIgnoreCase))
        {
            components.Add(new GenerationPlanComponent
            {
                ComponentId = "investor:application",
                ComponentType = "application",
                Description = "EODB investor application slice.",
                RequirementReferences = accepted,
                ArchitectureReferences = ["blueprint:" + architecture.BlueprintVersion],
                TechnologyCapability = DotNetTechnologyPack.InvestorCapabilityId,
                PlannedFilePaths = ["docs/blueprint.json", "src"],
                GenerationStatus = "planned"
            });
        }

        DetectDuplicateOwnership(components);

        return new GenerationPlan
        {
            PlanId = Guid.NewGuid(),
            ProjectId = request.ProjectId,
            WorkflowId = request.WorkflowId,
            CorrelationId = string.IsNullOrWhiteSpace(request.CorrelationId)
                ? Guid.NewGuid().ToString("N")
                : request.CorrelationId,
            DomainPackId = request.DomainPackId ?? architecture.DomainId,
            DomainPackVersion = request.DomainPackVersion ?? architecture.PackVersion,
            TechnologyPackId = request.TechnologyPackId ?? architecture.TechnologyPackId,
            TechnologyPackVersion = request.TechnologyPackVersion ?? architecture.TechnologyPackVersion,
            CapabilityId = architecture.SliceId,
            Approved = false,
            AcceptedRequirementIds = accepted,
            Components = components,
            UnsupportedCapabilities = unsupported,
            ExpectedTests = architecture.SliceId.Equals(DotNetTechnologyPack.InvestorCapabilityId, StringComparison.OrdinalIgnoreCase)
                ? ["InvestorName_is_required"]
                : ["domain validation tests"],
            ValidationCriteria =
            [
                "secret-scan",
                "requirement-traceability",
                "path-jail"
            ],
            Warnings = warnings,
            CreatedAt = DateTimeOffset.UtcNow
        };
    }

    private static List<string> EstimateModulePaths(string outputSlug, string moduleKey)
    {
        var safe = string.Concat(moduleKey.Where(ch => char.IsLetterOrDigit(ch) || ch is '-' or '_'));
        var project = outputSlug.Replace("-", ".");
        return
        [
            Path.Combine("src", project + ".Domain", safe + ".cs").Replace('\\', '/'),
            Path.Combine("src", project + ".Application", safe + "Service.cs").Replace('\\', '/')
        ];
    }

    private static void DetectDuplicateOwnership(List<GenerationPlanComponent> components)
    {
        var claimed = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var component in components)
        {
            foreach (var path in component.PlannedFilePaths)
            {
                if (claimed.TryGetValue(path, out var owner) &&
                    !owner.Equals(component.ComponentId, StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidOperationException(
                        $"Duplicate file ownership detected for '{path}' between '{owner}' and '{component.ComponentId}'.");
                }

                claimed[path] = component.ComponentId;
            }
        }
    }
}
