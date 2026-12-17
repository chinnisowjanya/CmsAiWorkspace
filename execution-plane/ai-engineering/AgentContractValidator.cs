using EodbFactory.Domain;

namespace EodbFactory.AiEngineering;

public sealed class AgentContractValidator : IAgentContractValidator
{
    public void EnsureValid(AgentTaskContract contract)
    {
        if (contract.TaskId == Guid.Empty)
        {
            throw new InvalidOperationException("Agent task contract requires a task id.");
        }

        if (contract.WorkflowId == Guid.Empty)
        {
            throw new InvalidOperationException("Agent task contract requires a workflow id.");
        }

        if (contract.ProjectId == Guid.Empty)
        {
            throw new InvalidOperationException("Agent task contract requires a project id.");
        }

        if (string.IsNullOrWhiteSpace(contract.AgentId))
        {
            throw new InvalidOperationException("Agent task contract requires an agent id.");
        }

        if (string.IsNullOrWhiteSpace(contract.TaskType))
        {
            throw new InvalidOperationException("Agent task contract requires a task type.");
        }

        if (string.IsNullOrWhiteSpace(contract.ExpectedOutputSchema))
        {
            throw new InvalidOperationException("Agent task contract requires an expected output schema.");
        }

        if (contract.TokenBudget < 1)
        {
            throw new InvalidOperationException("Agent task contract token budget must be positive.");
        }

        if (contract.TimeoutSeconds < 1)
        {
            throw new InvalidOperationException("Agent task contract timeout must be positive.");
        }

        if (contract.MaxRetries < 0)
        {
            throw new InvalidOperationException("Agent task contract max retries cannot be negative.");
        }
    }

    public void EnsureValidResult(AgentTaskContract contract, AgentTaskResult result)
    {
        if (result.TaskId != contract.TaskId)
        {
            throw new InvalidOperationException("Agent result task id does not match the contract.");
        }

        if (!string.Equals(result.AgentId, contract.AgentId, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Agent result agent id does not match the contract.");
        }

        if (result.ResultStatus is EngineeringTaskStatus.Succeeded or EngineeringTaskStatus.Failed)
        {
            if (result.ResultStatus == EngineeringTaskStatus.Succeeded &&
                string.Equals(result.ValidationState, "rejected", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("Succeeded agent results cannot be marked rejected.");
            }
        }
        else if (result.ResultStatus is not (EngineeringTaskStatus.Blocked or EngineeringTaskStatus.Cancelled or EngineeringTaskStatus.Rejected))
        {
            throw new InvalidOperationException($"Agent result status '{result.ResultStatus}' is not a terminal contract status.");
        }

        if (string.IsNullOrWhiteSpace(result.ValidationState))
        {
            throw new InvalidOperationException("Agent result requires a validation state.");
        }
    }
}
