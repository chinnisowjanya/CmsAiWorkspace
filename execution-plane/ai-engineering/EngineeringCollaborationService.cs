using EodbFactory.Domain;

namespace EodbFactory.AiEngineering;

public sealed class EngineeringCollaborationService : IEngineeringCollaborationService
{
    private readonly IAgentContractValidator _contracts;
    private readonly IGenerationPlanBuilder _plans;
    private readonly AiEngineeringOptions _options;

    public EngineeringCollaborationService(
        IAgentContractValidator contracts,
        IGenerationPlanBuilder plans,
        AiEngineeringOptions options)
    {
        _contracts = contracts;
        _plans = plans;
        _options = options;
    }

    public static IReadOnlyList<EngineeringGraphNode> DefaultGraph { get; } =
    [
        new() { TaskType = "requirement-analysis", AgentId = "business-analyst", OwnershipPrefix = "analysis/requirements" },
        new() { TaskType = "domain-interpretation", AgentId = "domain-intelligence", DependsOn = ["requirement-analysis"], OwnershipPrefix = "analysis/domain" },
        new() { TaskType = "architecture", AgentId = "solution-architect", DependsOn = ["domain-interpretation"], OwnershipPrefix = "blueprint" },
        new() { TaskType = "data-design", AgentId = "database-architect", DependsOn = ["architecture"], OwnershipPrefix = "spec/database", RequiresApprovedUpstream = true },
        new() { TaskType = "api-design", AgentId = "api-integration", DependsOn = ["architecture"], OwnershipPrefix = "spec/api", RequiresApprovedUpstream = true },
        new() { TaskType = "generation-plan", AgentId = "backend-developer", DependsOn = ["data-design", "api-design"], OwnershipPrefix = "plan", RequiresApprovedUpstream = true }
    ];

    public Task<EngineeringCollaborationResult> ExecuteAsync(
        EngineeringCollaborationRequest request,
        CancellationToken cancellationToken)
    {
        var correlation = string.IsNullOrWhiteSpace(request.CorrelationId)
            ? Guid.NewGuid().ToString("N")
            : request.CorrelationId;
        var results = new List<AgentTaskResult>();
        var blocked = new List<string>();
        var warnings = new List<string>();
        var completed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var failed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        GenerationPlan? plan = null;

        var pending = DefaultGraph.ToDictionary(node => node.TaskType, StringComparer.OrdinalIgnoreCase);
        while (pending.Count > 0)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var ready = pending.Values
                .Where(node => node.DependsOn.All(dep => completed.Contains(dep)))
                .Where(node => !node.DependsOn.Any(dep => failed.Contains(dep)))
                .OrderBy(node => node.TaskType, StringComparer.OrdinalIgnoreCase)
                .ToList();

            if (ready.Count == 0)
            {
                foreach (var leftover in pending.Values)
                {
                    blocked.Add(leftover.TaskType);
                    results.Add(Fail(request, leftover, correlation, "Blocked by failed or incomplete upstream task.", EngineeringTaskStatus.Blocked));
                }

                break;
            }

            var batch = TakeCompatible(ready, _options.MaxParallelTasks);
            foreach (var node in batch)
            {
                pending.Remove(node.TaskType);
                if (node.RequiresApprovedUpstream &&
                    node.DependsOn.Contains("architecture", StringComparer.OrdinalIgnoreCase) &&
                    !request.ArchitectureApproved)
                {
                    failed.Add(node.TaskType);
                    blocked.Add(node.TaskType);
                    results.Add(Fail(request, node, correlation, "Downstream task cannot consume unapproved architecture.", EngineeringTaskStatus.Blocked));
                    continue;
                }

                if (request.FailArchitecture && node.TaskType.Equals("architecture", StringComparison.OrdinalIgnoreCase))
                {
                    failed.Add(node.TaskType);
                    results.Add(Fail(request, node, correlation, "Architecture task failed by fixture.", EngineeringTaskStatus.Failed));
                    continue;
                }

                if (request.InjectInvalidOutput &&
                    string.Equals(request.InvalidAgentId ?? "solution-architect", node.AgentId, StringComparison.OrdinalIgnoreCase))
                {
                    var invalid = new AgentTaskResult
                    {
                        TaskId = Guid.NewGuid(),
                        AgentId = "wrong-agent",
                        ResultStatus = EngineeringTaskStatus.Succeeded,
                        ValidationState = "rejected",
                        Error = "Malformed agent identity."
                    };
                    try
                    {
                        var contract = ContractFor(request, node, correlation);
                        _contracts.EnsureValidResult(contract, invalid);
                        results.Add(invalid);
                    }
                    catch (Exception ex)
                    {
                        failed.Add(node.TaskType);
                        results.Add(Fail(request, node, correlation, ex.Message, EngineeringTaskStatus.Rejected));
                    }

                    continue;
                }

                var executed = ExecuteNode(request, node, correlation, ref plan);
                results.Add(executed);
                if (executed.ResultStatus == EngineeringTaskStatus.Succeeded)
                {
                    completed.Add(node.TaskType);
                }
                else
                {
                    failed.Add(node.TaskType);
                }
            }
        }

        var status = failed.Count > 0
            ? EngineeringTaskStatus.Failed
            : blocked.Count > 0
                ? EngineeringTaskStatus.Blocked
                : EngineeringTaskStatus.Succeeded;

        if (plan is not null && request.ArchitectureApproved)
        {
            plan.Approved = false;
            warnings.Add("Generation plan produced; human write/architecture approval remains required before generation.");
        }

        return Task.FromResult(new EngineeringCollaborationResult
        {
            CorrelationId = correlation,
            Status = status,
            TaskResults = results,
            Plan = plan,
            BlockedTasks = blocked,
            Warnings = warnings,
            Detail = status == EngineeringTaskStatus.Succeeded
                ? "Engineering collaboration completed with structured outputs."
                : "Engineering collaboration stopped due to failure or blocked dependencies."
        });
    }

    private AgentTaskResult ExecuteNode(
        EngineeringCollaborationRequest request,
        EngineeringGraphNode node,
        string correlation,
        ref GenerationPlan? plan)
    {
        var contract = ContractFor(request, node, correlation);
        _contracts.EnsureValid(contract);

        var payload = node.TaskType switch
        {
            "requirement-analysis" => FactoryJson.Serialize(new
            {
                summary = "Accepted requirements analyzed for dependencies and ambiguity.",
                requirementIds = request.Requirements.Select(r => r.RequirementKey).ToList(),
                unresolved = request.Requirements.Where(r => r.StatementStatus == StatementStatus.Unresolved)
                    .Select(r => r.RequirementKey).ToList()
            }),
            "domain-interpretation" => FactoryJson.Serialize(new
            {
                domainId = request.ConfirmedDomainId,
                packVersion = request.ConfirmedDomainVersion,
                note = "Domain interpretation uses confirmed pack knowledge only.",
                inventedRules = Array.Empty<string>()
            }),
            "architecture" => FactoryJson.Serialize(new
            {
                approved = request.ArchitectureApproved,
                sliceId = request.Architecture?.SliceId,
                unsupported = request.Architecture?.NotGenerated ?? []
            }),
            "data-design" => FactoryJson.Serialize(new
            {
                entities = request.Architecture?.Modules ?? [],
                database = request.Architecture?.Database ?? "sqlite"
            }),
            "api-design" => FactoryJson.Serialize(new
            {
                endpoints = request.Architecture?.Endpoints.Select(e => e.Method + " " + e.Path).ToList() ?? []
            }),
            "generation-plan" => BuildPlanPayload(request, ref plan),
            _ => "{}"
        };

        var result = new AgentTaskResult
        {
            TaskId = contract.TaskId,
            AgentId = contract.AgentId,
            ResultStatus = EngineeringTaskStatus.Succeeded,
            StructuredFindings = [$"{node.TaskType} completed"],
            RequirementReferences = request.Requirements.Select(r => r.RequirementKey).Take(10).ToList(),
            EvidenceReferences = [$"correlation:{correlation}"],
            ProposedActions = node.TaskType.Equals("generation-plan", StringComparison.OrdinalIgnoreCase)
                ? ["Await human write approval before generation."]
                : [],
            Warnings = [],
            UnresolvedQuestions = request.Requirements
                .Where(r => r.StatementStatus == StatementStatus.Unresolved)
                .Select(r => r.RequirementKey)
                .Take(5)
                .ToList(),
            Confidence = 0.7,
            ValidationState = "schema-validated",
            PayloadJson = payload
        };
        _contracts.EnsureValidResult(contract, result);
        return result;
    }

    private string BuildPlanPayload(EngineeringCollaborationRequest request, ref GenerationPlan? plan)
    {
        plan = _plans.Build(new GenerationPlanRequest
        {
            ProjectId = request.ProjectId,
            WorkflowId = request.WorkflowId,
            CorrelationId = request.CorrelationId,
            Architecture = request.Architecture,
            Requirements = request.Requirements,
            DomainPackId = request.ConfirmedDomainId,
            DomainPackVersion = request.ConfirmedDomainVersion,
            TechnologyPackId = request.TechnologyId,
            TechnologyPackVersion = request.TechnologyVersion,
            ArchitectureApproved = request.ArchitectureApproved
        });
        return FactoryJson.Serialize(plan);
    }

    private static AgentTaskContract ContractFor(
        EngineeringCollaborationRequest request,
        EngineeringGraphNode node,
        string correlation) =>
        new()
        {
            TaskId = Guid.NewGuid(),
            WorkflowId = request.WorkflowId,
            ProjectId = request.ProjectId,
            AgentId = node.AgentId,
            TaskType = node.TaskType,
            ConfirmedDomainId = request.ConfirmedDomainId,
            ConfirmedDomainVersion = request.ConfirmedDomainVersion,
            TechnologyId = request.TechnologyId,
            TechnologyVersion = request.TechnologyVersion,
            RequirementIds = request.Requirements.Select(r => r.RequirementKey).ToList(),
            PermittedKnowledgeClasses = AgentKnowledgeClasses(node.AgentId),
            ExpectedOutputSchema = "{\"type\":\"object\"}",
            TokenBudget = 4000,
            MaxRetries = 1,
            TimeoutSeconds = 120,
            ExecutionStatus = EngineeringTaskStatus.Running,
            CorrelationId = correlation
        };

    private static List<string> AgentKnowledgeClasses(string agentId) => agentId switch
    {
        "business-analyst" => ["Document", "Domain"],
        "domain-intelligence" => ["Domain"],
        "solution-architect" => ["Document", "Domain", "Technology"],
        "database-architect" => ["Document", "Technology"],
        "api-integration" => ["Technology"],
        "backend-developer" => ["Technology"],
        _ => []
    };

    private static AgentTaskResult Fail(
        EngineeringCollaborationRequest request,
        EngineeringGraphNode node,
        string correlation,
        string error,
        EngineeringTaskStatus status) =>
        new()
        {
            TaskId = Guid.NewGuid(),
            AgentId = node.AgentId,
            ResultStatus = status,
            ValidationState = status == EngineeringTaskStatus.Rejected ? "rejected" : "failed",
            Error = error,
            EvidenceReferences = [$"correlation:{correlation}"],
            RequirementReferences = request.Requirements.Select(r => r.RequirementKey).Take(5).ToList()
        };

    private static List<EngineeringGraphNode> TakeCompatible(IReadOnlyList<EngineeringGraphNode> ready, int maxParallel)
    {
        var batch = new List<EngineeringGraphNode>();
        foreach (var node in ready)
        {
            if (batch.Count >= Math.Max(1, maxParallel))
            {
                break;
            }

            if (batch.Any(other => Overlaps(other.OwnershipPrefix, node.OwnershipPrefix)))
            {
                continue;
            }

            batch.Add(node);
        }

        return batch.Count == 0 && ready.Count > 0 ? [ready[0]] : batch;
    }

    private static bool Overlaps(string? left, string? right)
    {
        if (string.IsNullOrWhiteSpace(left) || string.IsNullOrWhiteSpace(right))
        {
            return false;
        }

        return left.StartsWith(right, StringComparison.OrdinalIgnoreCase) ||
               right.StartsWith(left, StringComparison.OrdinalIgnoreCase);
    }
}
