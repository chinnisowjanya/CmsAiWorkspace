using EodbFactory.Domain;

namespace EodbFactory.IntegrationEngineering;

public sealed class IntegrationCapabilityRegistry : IIntegrationCapabilityRegistry
{
    private readonly IReadOnlyList<IntegrationCapability> _capabilities =
    [
        new()
        {
            Id = "rest-http-client",
            Name = "REST HTTP client",
            IntegrationType = IntegrationType.RestApi,
            State = IntegrationCapabilityState.Implemented,
            ImplementationComponent = "IntegrationGenerator",
            Description = "Typed HttpClient via IHttpClientFactory with configurable base address and secret references.",
            SupportedAuthMethods = ["None", "BearerToken", "ApiKey", "OAuth2ClientCredentials"]
        },
        new()
        {
            Id = "oauth2-client-credentials",
            Name = "OAuth 2.0 client credentials configuration",
            IntegrationType = IntegrationType.Authentication,
            State = IntegrationCapabilityState.Implemented,
            ImplementationComponent = "IntegrationGenerator",
            Description = "Configuration abstraction and secret-reference placeholders only. No real credentials are generated.",
            SupportedAuthMethods = ["OAuth2ClientCredentials"]
        },
        new()
        {
            Id = "webhook-receiver",
            Name = "Webhook receiver",
            IntegrationType = IntegrationType.Webhook,
            State = IntegrationCapabilityState.Implemented,
            ImplementationComponent = "IntegrationGenerator",
            Description = "Minimal webhook endpoint with signature-verification abstraction when a scheme is specified.",
            SupportedAuthMethods = ["WebhookSignature"]
        },
        new()
        {
            Id = "soap-wsdl-client",
            Name = "SOAP / WSDL client",
            IntegrationType = IntegrationType.Soap,
            State = IntegrationCapabilityState.Unimplemented,
            Description = "WSDL-driven generation is not implemented. Operations are never invented.",
            SupportedAuthMethods = ["None", "Basic", "WsSecurity"]
        },
        new()
        {
            Id = "external-database-adapter",
            Name = "External database adapter",
            IntegrationType = IntegrationType.Database,
            State = IntegrationCapabilityState.Planned,
            Description = "External DB adapters remain planned; no unrestricted SQL generation.",
            SupportedAuthMethods = ["ConnectionStringReference"]
        },
        new()
        {
            Id = "messaging-adapter",
            Name = "Asynchronous messaging adapter",
            IntegrationType = IntegrationType.Messaging,
            State = IntegrationCapabilityState.Unimplemented,
            Description = "SQS/RabbitMQ/Service Bus adapters are not registered as implemented providers.",
            SupportedAuthMethods = ["ConnectionStringReference"]
        },
        new()
        {
            Id = "file-exchange",
            Name = "File-based exchange",
            IntegrationType = IntegrationType.FileExchange,
            State = IntegrationCapabilityState.Planned,
            Description = "CSV/JSON/XML file exchange generation is planned, not implemented.",
            SupportedAuthMethods = ["None"]
        },
        new()
        {
            Id = "external-department-rest",
            Name = "External department REST pattern",
            IntegrationType = IntegrationType.ExternalDepartment,
            State = IntegrationCapabilityState.Implemented,
            ImplementationComponent = "IntegrationGenerator",
            Description = "Uses the same REST client capability; domain packs supply semantics, not Core if/else.",
            SupportedAuthMethods = ["BearerToken", "OAuth2ClientCredentials", "ApiKey"]
        }
    ];

    public IReadOnlyList<IntegrationCapability> List(string? technologyPackId = null)
    {
        if (string.IsNullOrWhiteSpace(technologyPackId) ||
            technologyPackId.Equals("dotnet", StringComparison.OrdinalIgnoreCase))
        {
            return _capabilities;
        }

        return [];
    }

    public IntegrationCapability? Find(string capabilityId) =>
        _capabilities.FirstOrDefault(item => item.Id.Equals(capabilityId, StringComparison.OrdinalIgnoreCase));

    public bool IsImplemented(string capabilityId) =>
        Find(capabilityId)?.State == IntegrationCapabilityState.Implemented;
}
