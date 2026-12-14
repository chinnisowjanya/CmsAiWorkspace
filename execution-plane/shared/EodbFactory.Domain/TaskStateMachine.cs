namespace EodbFactory.Domain;

public enum TaskState
{
    Created = 0,
    Queued = 1,
    Assigned = 2,
    Running = 3,
    WaitingForApproval = 4,
    Completed = 5,
    Failed = 6,
    Cancelled = 7
}

public static class TaskStateMachine
{
    private static readonly IReadOnlyDictionary<TaskState, TaskState[]> Allowed =
        new Dictionary<TaskState, TaskState[]>
        {
            [TaskState.Created] = [TaskState.Queued, TaskState.Cancelled],
            [TaskState.Queued] = [TaskState.Assigned, TaskState.Cancelled],
            [TaskState.Assigned] = [TaskState.Running, TaskState.Cancelled],
            [TaskState.Running] = [TaskState.WaitingForApproval, TaskState.Completed, TaskState.Failed, TaskState.Queued],
            [TaskState.WaitingForApproval] = [TaskState.Completed, TaskState.Cancelled, TaskState.Failed],
            [TaskState.Failed] = [TaskState.Queued],
            [TaskState.Completed] = [],
            [TaskState.Cancelled] = []
        };

    public static bool CanTransition(TaskState from, TaskState to) =>
        Allowed.TryGetValue(from, out var next) && next.Contains(to);

    public static void Ensure(TaskState from, TaskState to)
    {
        if (!CanTransition(from, to))
        {
            throw new InvalidOperationException($"Cannot move a task from {from} to {to}.");
        }
    }
}
