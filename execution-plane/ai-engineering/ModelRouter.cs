using EodbFactory.Domain;

namespace EodbFactory.AiEngineering;

public sealed class ModelRouter : IModelRouter
{
    private readonly string _provider;
    private readonly string _openAiModel;
    private readonly string _anthropicModel;

    public ModelRouter(string provider, string openAiModel = "", string anthropicModel = "")
    {
        _provider = string.IsNullOrWhiteSpace(provider) ? "Mock" : provider;
        _openAiModel = openAiModel;
        _anthropicModel = anthropicModel;
    }

    public ModelRoutingDecision Route(string taskType, string agentId, int contextCharacters, bool requiresStructuredOutput)
    {
        var limitations = new List<string>
        {
            "Per-provider cost metering is approximate or unavailable for Mock.",
            "True multi-model routing across specialized reasoning models is not claimed as production-complete."
        };

        var preference = taskType.ToLowerInvariant() switch
        {
            "code-review" or "security-review" => "prefer deterministic analyzers; model narrative only",
            "architecture" or "solution-architect" => "prefer structured planning prompts",
            "correction" or "self-correction" => "prefer failure-evidence grounded prompts; never auto-approve",
            _ => "default provider"
        };

        var implemented = !_provider.Equals("Mock", StringComparison.OrdinalIgnoreCase);
        if (!implemented)
        {
            limitations.Add("Configured provider is Mock; routing returns advisory metadata without switching providers.");
        }

        if (contextCharacters > 100_000)
        {
            limitations.Add("Large context requests remain subject to ContextBudgetOptions and agent maxInputCharacters.");
        }

        if (requiresStructuredOutput)
        {
            limitations.Add("Structured outputs are validated by platform schemas; model text alone is never executable.");
        }

        return new ModelRoutingDecision
        {
            TaskType = taskType,
            AgentId = agentId,
            SelectedProvider = _provider,
            SelectedModel = _provider.Equals("openai", StringComparison.OrdinalIgnoreCase)
                ? (string.IsNullOrWhiteSpace(_openAiModel) ? "configured-openai" : _openAiModel)
                : _provider.Equals("anthropic", StringComparison.OrdinalIgnoreCase)
                    ? (string.IsNullOrWhiteSpace(_anthropicModel) ? "configured-anthropic" : _anthropicModel)
                    : "mock-advisory",
            Reason = preference,
            RoutingImplemented = implemented,
            Limitations = limitations
        };
    }
}
