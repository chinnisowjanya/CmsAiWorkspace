using System.Collections.Concurrent;
using System.Text.Json;
using EodbFactory.Domain;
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

    public static IReadOnlyList<WorkflowStep> Get(string name)
    {
        if (!name.Equals(RequirementToProject, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException($"Workflow '{name}' is not registered.");
        }

        return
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
    }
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

        var gate = _locks.GetOrAdd(task.RunId, _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(cancellationToken);
        try
        {
            task = await store.GetTaskAsync(taskId, cancellationToken) ?? task;
            TaskStateMachine.Ensure(task.State, TaskState.Completed);
            task.State = TaskState.Completed;
            task.UpdatedAt = DateTimeOffset.UtcNow;
            await store.UpdateTaskAsync(task, cancellationToken);
            var run = await store.GetRunAsync(task.RunId, cancellationToken)
                ?? throw new InvalidOperationException("Run was not found.");
            await store.AddApprovalAsync(new ApprovalRecord
            {
                Id = Guid.NewGuid(),
                TaskId = task.Id,
                ProjectId = run.ProjectId,
                Approver = approver.Trim(),
                Comment = comment,
                ApprovedAt = DateTimeOffset.UtcNow
            }, cancellationToken);
            if (task.AgentId == "solution-architect")
            {
                var blueprint = await store.GetBlueprintAsync(run.ProjectId, cancellationToken)
                    ?? throw new InvalidOperationException("Blueprint is missing.");
                var model = FactoryJson.Deserialize<SolutionBlueprint>(blueprint.Json);
                model.Approved = true;
                blueprint.Json = FactoryJson.Serialize(model);
                blueprint.Approved = true;
                blueprint.ApprovedBy = approver.Trim();
                blueprint.UpdatedAt = DateTimeOffset.UtcNow;
                await store.SaveBlueprintAsync(blueprint, cancellationToken);
            }

            await store.AddAuditAsync(new AuditEntry
            {
                Id = Guid.NewGuid(),
                Actor = approver.Trim(),
                Action = "approve",
                Detail = task.AgentId,
                At = DateTimeOffset.UtcNow
            }, cancellationToken);
        }
        finally
        {
            gate.Release();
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
}
