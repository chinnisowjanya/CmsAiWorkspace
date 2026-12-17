using EodbFactory.Domain;

namespace EodbFactory.IntegrationEngineering;

public sealed class IntegrationPlanner : IIntegrationPlanner
{
    private readonly IIntegrationCapabilityRegistry _capabilities;

    public IntegrationPlanner(IIntegrationCapabilityRegistry capabilities) => _capabilities = capabilities;

    public IReadOnlyList<IntegrationBoundary> Plan(
        IReadOnlyList<IntegrationRequirement> requirements,
        string? technologyPackId = "dotnet")
    {
        var boundaries = new List<IntegrationBoundary>();
        foreach (var requirement in requirements)
        {
            var capabilityId = MapCapability(requirement);
            var capability = _capabilities.Find(capabilityId);
            var state = capability?.State ?? IntegrationCapabilityState.Unimplemented;
            var mayGenerate = requirement.GenerationEligible && state == IntegrationCapabilityState.Implemented;

            boundaries.Add(new IntegrationBoundary
            {
                BoundaryId = "int-" + requirement.RequirementId,
                RequirementId = requirement.RequirementId,
                ExternalSystemName = requirement.ExternalSystemName,
                IntegrationType = requirement.IntegrationType,
                Direction = requirement.Direction,
                CapabilityId = capabilityId,
                CapabilityState = state,
                InternalInterface = "I" + Sanitize(requirement.ExternalSystemName) + "Client",
                AdapterKind = capability?.ImplementationComponent ?? "none",
                UnresolvedQuestions = requirement.UnresolvedQuestions.ToList(),
                SecurityControls =
                [
                    "no-inline-secrets",
                    "no-auto-url-execution",
                    "timeout-bound",
                    "secret-reference-only"
                ],
                MayGenerate = mayGenerate
            });
        }

        return boundaries;
    }

    private static string MapCapability(IntegrationRequirement requirement) => requirement.IntegrationType switch
    {
        IntegrationType.RestApi => "rest-http-client",
        IntegrationType.ExternalDepartment => "external-department-rest",
        IntegrationType.Webhook => "webhook-receiver",
        IntegrationType.Authentication => "oauth2-client-credentials",
        IntegrationType.Soap => "soap-wsdl-client",
        IntegrationType.Database => "external-database-adapter",
        IntegrationType.Messaging => "messaging-adapter",
        IntegrationType.FileExchange => "file-exchange",
        _ => "rest-http-client"
    };

    private static string Sanitize(string name)
    {
        var chars = name.Where(ch => char.IsLetterOrDigit(ch)).ToArray();
        if (chars.Length == 0)
        {
            return "ExternalSystem";
        }

        var text = new string(chars);
        return char.ToUpperInvariant(text[0]) + text[1..];
    }
}
