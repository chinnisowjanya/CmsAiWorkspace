using EodbFactory.Domain;

namespace EodbFactory.IntegrationEngineering;

public sealed class IntegrationGenerator : IIntegrationGenerator
{
    private readonly IIntegrationPlanner _planner;
    private readonly IIntegrationCapabilityRegistry _capabilities;

    public IntegrationGenerator(IIntegrationPlanner planner, IIntegrationCapabilityRegistry capabilities)
    {
        _planner = planner;
        _capabilities = capabilities;
    }

    public IntegrationGenerationResult Generate(IntegrationGenerationRequest request)
    {
        var result = new IntegrationGenerationResult();
        if (!request.ArchitectureApproved || request.Architecture is null || !request.Architecture.Approved)
        {
            result.Status = "Blocked";
            result.BlockedReasons.Add("Architecture approval is required before integration generation.");
            result.Detail = "Blocked: architecture not approved.";
            return result;
        }

        if (!request.WriteApproved)
        {
            result.Status = "Blocked";
            result.BlockedReasons.Add("Write approval is required before integration files are written.");
            result.Detail = "Blocked: write gate not approved.";
            return result;
        }

        if (string.IsNullOrWhiteSpace(request.DestinationRoot))
        {
            result.Status = "Blocked";
            result.BlockedReasons.Add("Destination root is required.");
            return result;
        }

        var root = Path.GetFullPath(request.DestinationRoot);
        if (!Directory.Exists(root))
        {
            result.Status = "Blocked";
            result.BlockedReasons.Add("Destination project root does not exist.");
            return result;
        }

        var boundaries = _planner.Plan(request.Requirements, request.TechnologyPackId);
        var written = new List<string>();
        foreach (var boundary in boundaries)
        {
            var requirement = request.Requirements.First(item => item.RequirementId == boundary.RequirementId);
            if (!boundary.MayGenerate)
            {
                if (boundary.CapabilityState != IntegrationCapabilityState.Implemented)
                {
                    result.UnimplementedCapabilities.Add(boundary.CapabilityId);
                }

                result.BlockedReasons.Add(
                    $"{boundary.RequirementId}: generation blocked ({boundary.CapabilityState}; unresolved={boundary.UnresolvedQuestions.Count}).");
                continue;
            }

            switch (boundary.IntegrationType)
            {
                case IntegrationType.RestApi:
                case IntegrationType.ExternalDepartment:
                    written.AddRange(WriteRestClient(root, request.ProjectIdToken, requirement, boundary));
                    break;
                case IntegrationType.Authentication:
                    written.AddRange(WriteOAuthConfig(root, request.ProjectIdToken, requirement));
                    break;
                case IntegrationType.Webhook:
                    written.AddRange(WriteWebhook(root, request.ProjectIdToken, requirement));
                    break;
                case IntegrationType.Soap:
                    result.UnimplementedCapabilities.Add("soap-wsdl-client");
                    result.BlockedReasons.Add($"{boundary.RequirementId}: SOAP client generation is Unimplemented.");
                    break;
                default:
                    result.UnimplementedCapabilities.Add(boundary.CapabilityId);
                    result.BlockedReasons.Add($"{boundary.RequirementId}: capability '{boundary.CapabilityId}' is not generated.");
                    break;
            }
        }

        // Sample config only when at least one supported component was generated.
        if (written.Count > 0)
        {
            written.AddRange(WriteExternalSystemConfigSample(root, request.Requirements));
        }

        result.GeneratedFiles = written.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        result.FilesWritten = result.GeneratedFiles.Count > 0;
        result.Status = result.FilesWritten
            ? (result.BlockedReasons.Count == 0 ? "Succeeded" : "Partial")
            : (result.BlockedReasons.Count > 0 ? "Blocked" : "Skipped");
        result.Detail = result.FilesWritten
            ? $"Wrote {result.GeneratedFiles.Count} integration file(s). Live connectivity is not claimed."
            : "No integration files were written.";
        result.Warnings.Add("Generated integrations use secret references only; real endpoints require authorized environment configuration.");
        return result;
    }

    private static IEnumerable<string> WriteRestClient(
        string root,
        string id,
        IntegrationRequirement requirement,
        IntegrationBoundary boundary)
    {
        var system = Sanitize(requirement.ExternalSystemName);
        var appDir = Path.Combine(root, "src", $"{id}.Application", "Integrations");
        var infraDir = Path.Combine(root, "src", $"{id}.Infrastructure", "Integrations", "Rest");
        Directory.CreateDirectory(appDir);
        Directory.CreateDirectory(infraDir);

        var contract = Path.Combine(appDir, $"I{system}Client.cs");
        File.WriteAllText(contract, $$"""
            namespace {{id}}.Application.Integrations;

            public interface I{{system}}Client
            {
                Task<string> SendAsync(string relativePath, string jsonBody, CancellationToken cancellationToken);
            }
            """);

        var client = Path.Combine(infraDir, $"{system}HttpClient.cs");
        File.WriteAllText(client, $$"""
            using System.Net.Http.Headers;
            using Microsoft.Extensions.Logging;
            using {{id}}.Application.Integrations;

            namespace {{id}}.Infrastructure.Integrations.Rest;

            public sealed class {{system}}HttpClient : I{{system}}Client
            {
                private readonly HttpClient _http;
                private readonly ILogger<{{system}}HttpClient> _logger;

                public {{system}}HttpClient(HttpClient http, ILogger<{{system}}HttpClient> logger)
                {
                    _http = http;
                    _logger = logger;
                }

                public async Task<string> SendAsync(string relativePath, string jsonBody, CancellationToken cancellationToken)
                {
                    if (string.IsNullOrWhiteSpace(relativePath) || relativePath.Contains("://", StringComparison.Ordinal))
                    {
                        throw new InvalidOperationException("Absolute URLs are rejected; use configured BaseAddress + relative path.");
                    }

                    using var content = new StringContent(jsonBody ?? "{}", System.Text.Encoding.UTF8, "application/json");
                    using var response = await _http.PostAsync(relativePath.TrimStart('/'), content, cancellationToken);
                    var body = await response.Content.ReadAsStringAsync(cancellationToken);
                    _logger.LogInformation("External call to {System} completed with {StatusCode}.", "{{system}}", (int)response.StatusCode);
                    if (!response.IsSuccessStatusCode)
                    {
                        throw new InvalidOperationException($"External system returned {(int)response.StatusCode}.");
                    }

                    return body;
                }
            }
            """);

        var options = Path.Combine(infraDir, $"{system}Options.cs");
        File.WriteAllText(options, $$"""
            namespace {{id}}.Infrastructure.Integrations.Rest;

            public sealed class {{system}}Options
            {
                public const string SectionName = "Integrations:{{system}}";
                public string BaseAddress { get; set; } = "";
                public string AuthSecretReference { get; set; } = "";
                public int TimeoutSeconds { get; set; } = 30;
            }
            """);

        return
        [
            Rel(root, contract),
            Rel(root, client),
            Rel(root, options)
        ];
    }

    private static IEnumerable<string> WriteOAuthConfig(string root, string id, IntegrationRequirement requirement)
    {
        var dir = Path.Combine(root, "src", $"{id}.Infrastructure", "Integrations", "Authentication");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, "OAuth2ClientCredentialsOptions.cs");
        File.WriteAllText(path, $$"""
            namespace {{id}}.Infrastructure.Integrations.Authentication;

            public sealed class OAuth2ClientCredentialsOptions
            {
                public const string SectionName = "Integrations:OAuth2ClientCredentials";
                public string TokenEndpoint { get; set; } = "";
                public string ClientId { get; set; } = "";
                public string ClientSecretReference { get; set; } = "";
                public string Scope { get; set; } = "";
            }
            """);
        return [Rel(root, path)];
    }

    private static IEnumerable<string> WriteWebhook(string root, string id, IntegrationRequirement requirement)
    {
        var appDir = Path.Combine(root, "src", $"{id}.Application", "Integrations");
        var apiDir = Path.Combine(root, "src", $"{id}.Api");
        var infraDir = Path.Combine(root, "src", $"{id}.Infrastructure", "Integrations", "Webhooks");
        Directory.CreateDirectory(appDir);
        Directory.CreateDirectory(infraDir);
        Directory.CreateDirectory(apiDir);

        var model = Path.Combine(appDir, "WebhookEventDto.cs");
        File.WriteAllText(model, $$"""
            namespace {{id}}.Application.Integrations;

            public sealed class WebhookEventDto
            {
                public string EventId { get; set; } = "";
                public string EventType { get; set; } = "";
                public string PayloadJson { get; set; } = "{}";
            }
            """);

        var verifier = Path.Combine(infraDir, "IWebhookSignatureVerifier.cs");
        File.WriteAllText(verifier, $$"""
            namespace {{id}}.Infrastructure.Integrations.Webhooks;

            public interface IWebhookSignatureVerifier
            {
                bool IsValid(string rawBody, string? signatureHeader, string secretReference);
            }
            """);

        var endpoint = Path.Combine(apiDir, "WebhookEndpoints.cs");
        File.WriteAllText(endpoint, $$"""
            using {{id}}.Application.Integrations;
            using {{id}}.Infrastructure.Integrations.Webhooks;

            namespace {{id}}.Api;

            public static class WebhookEndpoints
            {
                private static readonly HashSet<string> Seen = new(StringComparer.Ordinal);

                public static IEndpointRouteBuilder MapIntegrationWebhooks(this IEndpointRouteBuilder app)
                {
                    app.MapPost("/webhooks/events", async (HttpRequest request, IWebhookSignatureVerifier verifier) =>
                    {
                        using var reader = new StreamReader(request.Body);
                        var raw = await reader.ReadToEndAsync();
                        var signature = request.Headers["X-Signature"].FirstOrDefault();
                        if (!verifier.IsValid(raw, signature, "Integrations:Webhook:SignatureSecretReference"))
                        {
                            return Results.Unauthorized();
                        }

                        var dto = System.Text.Json.JsonSerializer.Deserialize<WebhookEventDto>(raw) ?? new WebhookEventDto();
                        if (string.IsNullOrWhiteSpace(dto.EventId))
                        {
                            return Results.BadRequest("EventId is required.");
                        }

                        if (!Seen.Add(dto.EventId))
                        {
                            return Results.Conflict("Duplicate event.");
                        }

                        return Results.Accepted();
                    });
                    return app;
                }
            }
            """);

        return [Rel(root, model), Rel(root, verifier), Rel(root, endpoint)];
    }

    private static IEnumerable<string> WriteExternalSystemConfigSample(
        string root,
        IReadOnlyList<IntegrationRequirement> requirements)
    {
        var configDir = Path.Combine(root, "src");
        // Prefer Api appsettings if present
        var apiSettings = Directory.Exists(Path.Combine(root, "src"))
            ? Directory.EnumerateDirectories(Path.Combine(root, "src"), "*.Api").FirstOrDefault()
            : null;
        if (apiSettings is null)
        {
            return [];
        }

        var path = Path.Combine(apiSettings, "integrations.sample.json");
        var systems = requirements.Select(item => new ExternalSystemReference
        {
            SystemId = item.ExternalSystemName,
            DisplayName = item.ExternalSystemName,
            IntegrationType = item.IntegrationType,
            BaseUrl = "",
            AuthenticationType = item.AuthenticationMethod ?? "None",
            SecretReference = "Integrations:" + Sanitize(item.ExternalSystemName) + ":AuthSecretReference",
            TimeoutSeconds = 30,
            RetryCount = 0,
            Enabled = false,
            Provenance = "generated-sample-not-connected"
        }).ToList();
        File.WriteAllText(path, FactoryJson.Serialize(new { systems }));
        return [Rel(root, path)];
    }

    private static string Sanitize(string name)
    {
        var chars = name.Where(ch => char.IsLetterOrDigit(ch)).ToArray();
        var text = chars.Length == 0 ? "ExternalSystem" : new string(chars);
        return char.ToUpperInvariant(text[0]) + text[1..];
    }

    private static string Rel(string root, string full) =>
        Path.GetRelativePath(root, full).Replace('\\', '/');
}
