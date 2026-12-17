using System.Collections.Concurrent;
using System.Text.Json;
using EodbFactory.Domain;
using EodbFactory.DomainDiscovery;
using Microsoft.Extensions.DependencyInjection;

namespace EodbFactory.Orchestration;

public static class TaskBatches
{
    public static List<OrchestrationTask> TakeCompatible(IReadOnlyList<OrchestrationTask> ready)
    {
        var batch = new List<OrchestrationTask>();
        foreach (var task in ready)
        {
            if (batch.Count >= 2)
            {
                break;
            }

            if (batch.Any(other => Overlaps(other.OwnershipPrefix, task.OwnershipPrefix)))
            {
                continue;
            }

            batch.Add(task);
        }

        return batch.Count == 0 && ready.Count > 0 ? [ready[0]] : batch;
    }

    public static bool Overlaps(string? left, string? right)
    {
        if (string.IsNullOrWhiteSpace(left) || string.IsNullOrWhiteSpace(right))
        {
            return false;
        }

        return left.StartsWith(right, StringComparison.OrdinalIgnoreCase) ||
               right.StartsWith(left, StringComparison.OrdinalIgnoreCase);
    }
}

public sealed class WorkflowStep
{
    public required string AgentId { get; init; }
    public string[] DependsOn { get; init; } = [];
    public bool ApprovalAfter { get; init; }
    public string? OwnershipPrefix { get; init; }
    public bool SystemStep { get; init; }
}

public static class WorkflowCatalog
{
    public const string RequirementToProject = "requirement-to-project";
    public const string UniversalDocumentToProject = "universal-document-to-project";

    public static IReadOnlyList<WorkflowStep> Get(string name)
    {
        if (name.Equals(RequirementToProject, StringComparison.OrdinalIgnoreCase))
        {
            return RequirementToProjectSteps();
        }

        if (name.Equals(UniversalDocumentToProject, StringComparison.OrdinalIgnoreCase))
        {
            return UniversalDocumentToProjectSteps();
        }

        throw new InvalidOperationException($"Workflow '{name}' is not registered.");
    }

    private static IReadOnlyList<WorkflowStep> RequirementToProjectSteps() =>
    [
        new() { AgentId = "requirement-extraction" },
        new() { AgentId = "business-analyst", DependsOn = ["requirement-extraction"] },
        new() { AgentId = "domain-intelligence", DependsOn = ["requirement-extraction"] },
        new() { AgentId = "source-discovery", DependsOn = ["business-analyst"] },
        new() { AgentId = "reusable-module", DependsOn = ["domain-intelligence", "source-discovery"] },
        new() { AgentId = "solution-architect", DependsOn = ["reusable-module"], ApprovalAfter = true, OwnershipPrefix = "blueprint" },
        new() { AgentId = "database-architect", DependsOn = ["solution-architect"], OwnershipPrefix = "spec/database" },
        new() { AgentId = "backend-developer", DependsOn = ["solution-architect"], OwnershipPrefix = "spec/backend" },
        new() { AgentId = "frontend-developer", DependsOn = ["solution-architect"], OwnershipPrefix = "spec/frontend" },
        new() { AgentId = "api-integration", DependsOn = ["solution-architect"], OwnershipPrefix = "spec/api" },
        new() { AgentId = "workflow-developer", DependsOn = ["solution-architect"], OwnershipPrefix = "spec/workflow" },
        new() { AgentId = "documentation", DependsOn = ["solution-architect"], OwnershipPrefix = "spec/docs" },
        new()
        {
            AgentId = "platform.project-generator",
            DependsOn = ["database-architect", "backend-developer", "frontend-developer", "api-integration", "workflow-developer", "documentation"],
            OwnershipPrefix = "generated-projects",
            SystemStep = true
        },
        new() { AgentId = "qa-testing", DependsOn = ["platform.project-generator"], OwnershipPrefix = "generated-projects/tests" },
        new() { AgentId = "security-review", DependsOn = ["platform.project-generator"], OwnershipPrefix = "generated-projects/security" },
        new() { AgentId = "devops", DependsOn = ["qa-testing", "security-review"], OwnershipPrefix = "generated-projects/deploy" }
    ];

    private static IReadOnlyList<WorkflowStep> UniversalDocumentToProjectSteps() =>
    [
        new() { AgentId = "requirement-extraction" },
        new() { AgentId = "domain-discovery", DependsOn = ["requirement-extraction"] },
        new() { AgentId = "business-analyst", DependsOn = ["requirement-extraction", "domain-discovery"], ApprovalAfter = true },
        new() { AgentId = "domain-intelligence", DependsOn = ["domain-discovery", "business-analyst"] },
        new() { AgentId = "source-discovery", DependsOn = ["business-analyst"] },
        new() { AgentId = "reusable-module", DependsOn = ["domain-intelligence", "source-discovery"] },
        new() { AgentId = "solution-architect", DependsOn = ["reusable-module"], ApprovalAfter = true, OwnershipPrefix = "blueprint" },
        new() { AgentId = "database-architect", DependsOn = ["solution-architect"], OwnershipPrefix = "spec/database" },
        new() { AgentId = "backend-developer", DependsOn = ["solution-architect"], OwnershipPrefix = "spec/backend" },
        new() { AgentId = "frontend-developer", DependsOn = ["solution-architect"], OwnershipPrefix = "spec/frontend" },
        new() { AgentId = "api-integration", DependsOn = ["solution-architect"], OwnershipPrefix = "spec/api" },
        new() { AgentId = "workflow-developer", DependsOn = ["solution-architect"], OwnershipPrefix = "spec/workflow" },
        new() { AgentId = "documentation", DependsOn = ["solution-architect"], OwnershipPrefix = "spec/docs" },
        new()
        {
            AgentId = "platform.generation-approval",
            DependsOn = ["database-architect", "backend-developer", "frontend-developer", "api-integration", "workflow-developer", "documentation"],
            ApprovalAfter = true,
            OwnershipPrefix = "generated-projects/write",
            SystemStep = true
        },
        new()
        {
            AgentId = "platform.project-generator",
            DependsOn = ["platform.generation-approval"],
            OwnershipPrefix = "generated-projects",
            SystemStep = true
        },
        new()
        {
            AgentId = "platform.code-review",
            DependsOn = ["platform.project-generator"],
            OwnershipPrefix = "generated-projects/review",
            SystemStep = true
        },
        new() { AgentId = "qa-testing", DependsOn = ["platform.project-generator"], OwnershipPrefix = "generated-projects/tests" },
        new() { AgentId = "security-review", DependsOn = ["platform.project-generator"], OwnershipPrefix = "generated-projects/security" },
        new()
        {
            AgentId = "platform.build-validate",
            DependsOn = ["platform.code-review", "qa-testing", "security-review"],
            OwnershipPrefix = "generated-projects/build",
            SystemStep = true
        },
        new()
        {
            AgentId = "platform.self-correction",
            DependsOn = ["platform.build-validate"],
            OwnershipPrefix = "generated-projects/correction",
            SystemStep = true
        },
        new() { AgentId = "devops", DependsOn = ["platform.self-correction"], OwnershipPrefix = "generated-projects/deploy" },
        new()
        {
            AgentId = "platform.acceptance",
            DependsOn = ["devops"],
            ApprovalAfter = true,
            OwnershipPrefix = "validation",
            SystemStep = true
        }
    ];
}

public sealed class Orchestrator : IOrchestrator
{
    private readonly IServiceScopeFactory _scopes;
    private readonly ConcurrentDictionary<Guid, SemaphoreSlim> _locks = new();

    public Orchestrator(IServiceScopeFactory scopes) => _scopes = scopes;

    public async Task<OrchestrationRun> StartAsync(Guid projectId, string workflowName, CancellationToken cancellationToken)
    {
        var steps = WorkflowCatalog.Get(workflowName);
        var run = new OrchestrationRun
        {
            Id = Guid.NewGuid(),
            ProjectId = projectId,
            WorkflowName = workflowName,
            State = TaskState.Queued,
            CreatedAt = DateTimeOffset.UtcNow
        };
        var tasks = steps.Select(step => new OrchestrationTask
        {
            Id = Guid.NewGuid(),
            RunId = run.Id,
            AgentId = step.AgentId,
            State = step.DependsOn.Length == 0 ? TaskState.Queued : TaskState.Created,
            InputJson = FactoryJson.Serialize(new { projectId, runId = run.Id }),
            RequiresApproval = step.ApprovalAfter,
            OwnershipPrefix = step.OwnershipPrefix,
            DependsOnJson = FactoryJson.Serialize(step.DependsOn),
            SystemStep = step.SystemStep,
            UpdatedAt = DateTimeOffset.UtcNow
        }).ToList();

        await using var scope = _scopes.CreateAsyncScope();
        var store = scope.ServiceProvider.GetRequiredService<IFactoryStore>();
        var project = await store.GetProjectAsync(projectId, cancellationToken)
            ?? throw new InvalidOperationException("Project was not found.");
        await store.SaveRunAsync(run, tasks, cancellationToken);
        await store.AddAuditAsync(new AuditEntry
        {
            Id = Guid.NewGuid(),
            Actor = "orchestrator",
            Action = "start",
            Detail = $"{workflowName} for {project.StateCode}",
            At = DateTimeOffset.UtcNow
        }, cancellationToken);
        await ExecuteReadyAsync(run.Id, cancellationToken);
        return await GetRequiredAsync(run.Id, cancellationToken);
    }

    public async Task<OrchestrationRun> ApproveAsync(Guid taskId, string approver, string? comment, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(approver))
        {
            throw new ArgumentException("Approver name is required.");
        }

        await using var scope = _scopes.CreateAsyncScope();
        var store = scope.ServiceProvider.GetRequiredService<IFactoryStore>();
        var task = await store.GetTaskAsync(taskId, cancellationToken)
            ?? throw new InvalidOperationException("Task was not found.");
        if (task.State != TaskState.WaitingForApproval)
        {
            throw new InvalidOperationException("Task is not waiting for approval.");
        }

        var runGate = _locks.GetOrAdd(task.RunId, _ => new SemaphoreSlim(1, 1));
        await runGate.WaitAsync(cancellationToken);
        try
        {
            task = await store.GetTaskAsync(taskId, cancellationToken) ?? task;
            if (task.State != TaskState.WaitingForApproval)
            {
                throw new InvalidOperationException("Task is not waiting for approval.");
            }

            var run = await store.GetRunAsync(task.RunId, cancellationToken)
                ?? throw new InvalidOperationException("Run was not found.");
            var approvalGate = GateFor(task.AgentId);
            var artifactVersion = await ArtifactVersionForAsync(store, run, task.AgentId, cancellationToken);

            if (task.AgentId == "domain-discovery")
            {
                await ConfirmDomainFromTaskAsync(scope.ServiceProvider, run.ProjectId, task, approver.Trim(), comment, cancellationToken);
            }
            else if (task.AgentId == "platform.generation-approval")
            {
                var blueprint = await store.GetBlueprintAsync(run.ProjectId, cancellationToken)
                    ?? throw new InvalidOperationException("Blueprint is missing.");
                if (!blueprint.Approved)
                {
                    throw new InvalidOperationException("Write approval requires an approved architecture blueprint.");
                }
            }
            else if (task.AgentId == "platform.acceptance")
            {
                await EnsureAcceptanceAllowedAsync(store, run, comment, cancellationToken);
            }

            TaskStateMachine.Ensure(task.State, TaskState.Completed);
            task.State = TaskState.Completed;
            task.UpdatedAt = DateTimeOffset.UtcNow;
            await store.UpdateTaskAsync(task, cancellationToken);

            await store.AddApprovalAsync(new ApprovalRecord
            {
                Id = Guid.NewGuid(),
                TaskId = task.Id,
                ProjectId = run.ProjectId,
                Approver = approver.Trim(),
                Comment = comment,
                ApprovedAt = DateTimeOffset.UtcNow,
                Gate = approvalGate,
                ArtifactVersion = artifactVersion,
                Decision = ApprovalDecision.Approved
            }, cancellationToken);

            if (task.AgentId == "domain-discovery")
            {
                await store.InvalidateApprovalsAsync(run.ProjectId,
                    [ApprovalGates.Requirements, ApprovalGates.Architecture, ApprovalGates.Write, ApprovalGates.Acceptance],
                    cancellationToken);
            }
            else if (task.AgentId == "business-analyst")
            {
                run.RequirementSetVersion = (run.RequirementSetVersion ?? 0) + 1;
                await store.UpdateRunAsync(run, cancellationToken);
                await store.InvalidateApprovalsAsync(run.ProjectId,
                    [ApprovalGates.Architecture, ApprovalGates.Write, ApprovalGates.Acceptance],
                    cancellationToken);
            }
            else if (task.AgentId == "solution-architect")
            {
                await ApproveBlueprintAsync(store, run.ProjectId, approver.Trim(), cancellationToken);
                if (run.WorkflowName.Equals(WorkflowCatalog.UniversalDocumentToProject, StringComparison.OrdinalIgnoreCase))
                {
                    await store.InvalidateApprovalsAsync(run.ProjectId,
                        [ApprovalGates.Write, ApprovalGates.Acceptance],
                        cancellationToken);
                }
            }
            else if (task.AgentId == "platform.generation-approval")
            {
                run.WriteApproved = true;
                await store.UpdateRunAsync(run, cancellationToken);
                await MarkArchitectureWriteApprovedAsync(store, run.ProjectId, cancellationToken);
            }
            else if (task.AgentId == "platform.acceptance")
            {
                run.ValidationAccepted = true;
                await store.UpdateRunAsync(run, cancellationToken);
            }

            await store.AddAuditAsync(new AuditEntry
            {
                Id = Guid.NewGuid(),
                Actor = approver.Trim(),
                Action = "approve",
                Detail = task.AgentId + (approvalGate is null ? "" : ":" + approvalGate),
                At = DateTimeOffset.UtcNow
            }, cancellationToken);
        }
        finally
        {
            runGate.Release();
        }

        await ExecuteReadyAsync(task.RunId, cancellationToken);
        return await GetRequiredAsync(task.RunId, cancellationToken);
    }

    public async Task<OrchestrationRun?> GetAsync(Guid runId, CancellationToken cancellationToken)
    {
        await using var scope = _scopes.CreateAsyncScope();
        var store = scope.ServiceProvider.GetRequiredService<IFactoryStore>();
        return await store.GetRunAsync(runId, cancellationToken);
    }

    private async Task ExecuteReadyAsync(Guid runId, CancellationToken cancellationToken)
    {
        var gate = _locks.GetOrAdd(runId, _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(cancellationToken);
        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                List<Guid> batchIds;
                await using (var scope = _scopes.CreateAsyncScope())
                {
                    var store = scope.ServiceProvider.GetRequiredService<IFactoryStore>();
                    var tasks = (await store.GetTasksAsync(runId, cancellationToken)).ToList();
                    if (tasks.Any(task => task.State == TaskState.WaitingForApproval))
                    {
                        await PersistRollup(store, runId, tasks, cancellationToken);
                        return;
                    }

                    var ready = tasks.Where(task => task.State == TaskState.Queued).ToList();
                    if (ready.Count == 0)
                    {
                        Unlock(tasks);
                        foreach (var task in tasks.Where(task => task.State is TaskState.Queued or TaskState.Cancelled))
                        {
                            await store.UpdateTaskAsync(task, cancellationToken);
                        }

                        ready = tasks.Where(task => task.State == TaskState.Queued).ToList();
                        if (ready.Count == 0)
                        {
                            await PersistRollup(store, runId, tasks, cancellationToken);
                            return;
                        }
                    }

                    var batch = TaskBatches.TakeCompatible(ready);
                    foreach (var task in batch)
                    {
                        TaskStateMachine.Ensure(task.State, TaskState.Assigned);
                        task.State = TaskState.Assigned;
                        task.UpdatedAt = DateTimeOffset.UtcNow;
                        await store.UpdateTaskAsync(task, cancellationToken);
                    }

                    batchIds = batch.Select(task => task.Id).ToList();
                }

                foreach (var taskId in batchIds)
                {
                    await ExecuteOneAsync(taskId, cancellationToken);
                }
            }
        }
        finally
        {
            gate.Release();
        }
    }

    private async Task ExecuteOneAsync(Guid taskId, CancellationToken cancellationToken)
    {
        await using var scope = _scopes.CreateAsyncScope();
        var store = scope.ServiceProvider.GetRequiredService<IFactoryStore>();
        var runtime = scope.ServiceProvider.GetRequiredService<IAgentRuntime>();
        var task = await store.GetTaskAsync(taskId, cancellationToken)
            ?? throw new InvalidOperationException("Task disappeared.");
        TaskStateMachine.Ensure(task.State, TaskState.Running);
        task.State = TaskState.Running;
        task.UpdatedAt = DateTimeOffset.UtcNow;
        await store.UpdateTaskAsync(task, cancellationToken);
        try
        {
            var run = await store.GetRunAsync(task.RunId, cancellationToken)
                ?? throw new InvalidOperationException("Run was not found.");
            var result = await runtime.ExecuteAsync(task, run.ProjectId, cancellationToken);
            task.OutputJson = result.OutputJson;
            task.Error = null;
            var next = task.RequiresApproval || result.RequiresApproval
                ? TaskState.WaitingForApproval
                : TaskState.Completed;
            TaskStateMachine.Ensure(task.State, next);
            task.State = next;
            task.UpdatedAt = DateTimeOffset.UtcNow;
            await store.UpdateTaskAsync(task, cancellationToken);
            if (task.AgentId == "platform.project-generator" && next == TaskState.Completed)
            {
                using var document = JsonDocument.Parse(result.OutputJson);
                if (document.RootElement.TryGetProperty("outputPath", out var path))
                {
                    run.OutputPath = path.GetString();
                    await store.UpdateRunAsync(run, cancellationToken);
                }
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            task.Error = ex.Message;
            task.Attempt += 1;
            var next = task.Attempt < 2 ? TaskState.Queued : TaskState.Failed;
            TaskStateMachine.Ensure(TaskState.Running, next);
            task.State = next;
            task.UpdatedAt = DateTimeOffset.UtcNow;
            await store.UpdateTaskAsync(task, cancellationToken);
        }
    }

    private static void Unlock(List<OrchestrationTask> tasks)
    {
        foreach (var task in tasks.Where(item => item.State == TaskState.Created))
        {
            var dependencies = FactoryJson.Deserialize<string[]>(task.DependsOnJson);
            var parents = tasks.Where(item => dependencies.Contains(item.AgentId)).ToList();
            if (parents.Any(item => item.State is TaskState.Failed or TaskState.Cancelled))
            {
                TaskStateMachine.Ensure(task.State, TaskState.Cancelled);
                task.State = TaskState.Cancelled;
                task.Error = "A dependency failed or was cancelled.";
                continue;
            }

            if (parents.Count == dependencies.Length && parents.All(item => item.State == TaskState.Completed))
            {
                TaskStateMachine.Ensure(task.State, TaskState.Queued);
                task.State = TaskState.Queued;
            }
        }
    }


    private static async Task PersistRollup(IFactoryStore store, Guid runId, IReadOnlyList<OrchestrationTask> tasks, CancellationToken cancellationToken)
    {
        var run = await store.GetRunAsync(runId, cancellationToken) ?? throw new InvalidOperationException("Run was not found.");
        run.State = Rollup(tasks);
        if (run.State is TaskState.Completed or TaskState.Failed or TaskState.Cancelled)
        {
            run.CompletedAt = DateTimeOffset.UtcNow;
        }

        await store.UpdateRunAsync(run, cancellationToken);
    }

    public static TaskState Rollup(IReadOnlyList<OrchestrationTask> tasks)
    {
        if (tasks.Any(task => task.State == TaskState.Failed))
        {
            return TaskState.Failed;
        }

        if (tasks.Any(task => task.State == TaskState.WaitingForApproval))
        {
            return TaskState.WaitingForApproval;
        }

        if (tasks.Any(task => task.State is TaskState.Queued or TaskState.Running or TaskState.Assigned or TaskState.Created))
        {
            return TaskState.Queued;
        }

        if (tasks.All(task => task.State == TaskState.Completed))
        {
            return TaskState.Completed;
        }

        return TaskState.Cancelled;
    }

    private async Task<OrchestrationRun> GetRequiredAsync(Guid runId, CancellationToken cancellationToken)
    {
        return await GetAsync(runId, cancellationToken) ?? throw new InvalidOperationException("Run was not found.");
    }

    private static string? GateFor(string agentId) => agentId switch
    {
        "domain-discovery" => ApprovalGates.Domain,
        "business-analyst" => ApprovalGates.Requirements,
        "solution-architect" => ApprovalGates.Architecture,
        "platform.generation-approval" => ApprovalGates.Write,
        "platform.acceptance" => ApprovalGates.Acceptance,
        _ => null
    };

    private static async Task<string?> ArtifactVersionForAsync(
        IFactoryStore store,
        OrchestrationRun run,
        string agentId,
        CancellationToken cancellationToken)
    {
        if (agentId is "solution-architect" or "platform.generation-approval")
        {
            var blueprint = await store.GetBlueprintAsync(run.ProjectId, cancellationToken);
            return blueprint?.Version.ToString() ?? "1";
        }

        if (agentId == "business-analyst")
        {
            return ((run.RequirementSetVersion ?? 0) + 1).ToString();
        }

        if (agentId == "platform.acceptance")
        {
            return (run.ValidationReportVersion ?? 1).ToString();
        }

        return null;
    }

    private static async Task ApproveBlueprintAsync(IFactoryStore store, Guid projectId, string approver, CancellationToken cancellationToken)
    {
        var blueprint = await store.GetBlueprintAsync(projectId, cancellationToken)
            ?? throw new InvalidOperationException("Blueprint is missing.");
        if (string.Equals(blueprint.DocumentKind, ArchitectureBlueprint.DocumentKind, StringComparison.Ordinal) ||
            blueprint.Json.Contains("\"kind\":\"ArchitectureBlueprint\"", StringComparison.Ordinal) ||
            blueprint.Json.Contains("\"Kind\":\"ArchitectureBlueprint\"", StringComparison.OrdinalIgnoreCase))
        {
            var architecture = FactoryJson.Deserialize<ArchitectureBlueprint>(blueprint.Json);
            architecture.Approved = true;
            blueprint.Json = FactoryJson.Serialize(architecture);
        }
        else
        {
            var model = FactoryJson.Deserialize<SolutionBlueprint>(blueprint.Json);
            model.Approved = true;
            blueprint.Json = FactoryJson.Serialize(model);
        }

        blueprint.Approved = true;
        blueprint.ApprovedBy = approver;
        blueprint.UpdatedAt = DateTimeOffset.UtcNow;
        await store.SaveBlueprintAsync(blueprint, cancellationToken);
    }

    private static async Task MarkArchitectureWriteApprovedAsync(IFactoryStore store, Guid projectId, CancellationToken cancellationToken)
    {
        var blueprint = await store.GetBlueprintAsync(projectId, cancellationToken);
        if (blueprint is null)
        {
            return;
        }

        if (string.Equals(blueprint.DocumentKind, ArchitectureBlueprint.DocumentKind, StringComparison.Ordinal) ||
            blueprint.Json.Contains("ArchitectureBlueprint", StringComparison.Ordinal))
        {
            var architecture = FactoryJson.Deserialize<ArchitectureBlueprint>(blueprint.Json);
            architecture.WriteApproved = true;
            blueprint.Json = FactoryJson.Serialize(architecture);
            blueprint.UpdatedAt = DateTimeOffset.UtcNow;
            await store.SaveBlueprintAsync(blueprint, cancellationToken);
        }
    }

    private static async Task EnsureAcceptanceAllowedAsync(
        IFactoryStore store,
        OrchestrationRun run,
        string? comment,
        CancellationToken cancellationToken)
    {
        var stages = await store.ListValidationResultsAsync(run.ProjectId, run.Id, cancellationToken);
        if (stages.Count == 0)
        {
            throw new InvalidOperationException("Validation report is missing. Acceptance requires a stored report.");
        }

        if (stages.Any(stage => stage.Status == ValidationStageStatus.Failed))
        {
            throw new InvalidOperationException("A validation report with Failed stages cannot be accepted.");
        }

        if (stages.Any(stage => stage.Status is ValidationStageStatus.Skipped or ValidationStageStatus.Unimplemented) &&
            (string.IsNullOrWhiteSpace(comment) ||
             !(comment.Contains("skip", StringComparison.OrdinalIgnoreCase) ||
               comment.Contains("unimplement", StringComparison.OrdinalIgnoreCase) ||
               comment.Contains("acknowledge", StringComparison.OrdinalIgnoreCase))))
        {
            throw new InvalidOperationException(
                "Acceptance with Skipped or Unimplemented stages requires a comment that acknowledges them.");
        }
    }

    private static async Task ConfirmDomainFromTaskAsync(
        IServiceProvider services,
        Guid projectId,
        OrchestrationTask task,
        string actor,
        string? note,
        CancellationToken cancellationToken)
    {
        var discovery = services.GetRequiredService<IDomainDiscoveryService>();
        using var document = JsonDocument.Parse(string.IsNullOrWhiteSpace(task.OutputJson) ? "{}" : task.OutputJson);
        var root = document.RootElement;
        var discoveryId = root.TryGetProperty("discoveryId", out var idElement) && idElement.ValueKind == JsonValueKind.String
            ? Guid.Parse(idElement.GetString()!)
            : root.TryGetProperty("id", out var legacy) && legacy.ValueKind == JsonValueKind.String
                ? Guid.Parse(legacy.GetString()!)
                : throw new InvalidOperationException("Domain discovery output is missing discoveryId.");
        var domainId = root.TryGetProperty("detectedDomainId", out var domainElement)
            ? domainElement.GetString()
            : root.TryGetProperty("confirmedDomainId", out var confirmed)
                ? confirmed.GetString()
                : null;
        if (string.IsNullOrWhiteSpace(domainId) && root.TryGetProperty("detection", out var detection) &&
            detection.TryGetProperty("detectedDomainId", out var nested))
        {
            domainId = nested.GetString();
        }

        await discovery.ConfirmAsync(projectId, discoveryId, domainId, actor, note, cancellationToken);
    }
}
