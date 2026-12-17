using System.Text.RegularExpressions;
using EodbFactory.Domain;

namespace EodbFactory.IntegrationEngineering;

public sealed class IntegrationRequirementDiscoverer : IIntegrationRequirementDiscoverer
{
    private static readonly Regex SecretLike = new(
        @"Password\s*=|ApiKey\s*=|Bearer\s+[A-Za-z0-9\-._~+/]+=*|AccountKey",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex UrlLike = new(
        @"https?://[^\s""']+",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public IReadOnlyList<IntegrationRequirement> Discover(
        Guid projectId,
        IReadOnlyList<RequirementRecord> requirements,
        IReadOnlyDictionary<string, string>? contractArtifacts = null)
    {
        var results = new List<IntegrationRequirement>();
        foreach (var record in requirements)
        {
            var text = record.Text ?? "";
            if (!LooksLikeIntegration(text))
            {
                continue;
            }

            var type = ClassifyType(text);
            var direction = ClassifyDirection(text);
            var auth = DetectAuth(text);
            var unresolved = new List<string>();
            var evidence = new List<string> { record.RequirementKey, record.SourceDocument, record.SourceLocator };

            // Never invent endpoints or execute discovered URLs.
            var urls = UrlLike.Matches(text).Select(match => match.Value).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            if (urls.Count > 0)
            {
                unresolved.Add("Document mentions URL(s) that must not be auto-executed; endpoint allowlisting and human approval are required.");
                evidence.Add("url-reference-redacted");
            }

            if (SecretLike.IsMatch(text) || KnowledgeText.ContainsSecret(text))
            {
                unresolved.Add("Credential-like content was redacted and must be replaced with a secret reference.");
            }

            var contractPath = FindContract(type, contractArtifacts);
            var contractAvailable = !string.IsNullOrWhiteSpace(contractPath);
            if (!contractAvailable && type is IntegrationType.RestApi or IntegrationType.Soap or IntegrationType.ExternalDepartment)
            {
                unresolved.Add("External API/service contract is missing (OpenAPI/WSDL/schema). Executable client generation is blocked.");
            }

            if (type == IntegrationType.Soap && contractAvailable &&
                !(contractPath!.EndsWith(".wsdl", StringComparison.OrdinalIgnoreCase) ||
                  contractPath.Contains("wsdl", StringComparison.OrdinalIgnoreCase)))
            {
                unresolved.Add("SOAP generation requires a WSDL or equivalent contract artifact.");
                contractAvailable = false;
            }

            if (string.IsNullOrWhiteSpace(auth) && text.Contains("oauth", StringComparison.OrdinalIgnoreCase))
            {
                auth = "OAuth2ClientCredentials";
            }

            var eligible = StatementAssessor.IsGenerationInput(record) &&
                           contractAvailable &&
                           unresolved.Count == 0 &&
                           type is IntegrationType.RestApi or IntegrationType.Webhook or IntegrationType.Authentication
                               or IntegrationType.ExternalDepartment;

            if (type == IntegrationType.Webhook && StatementAssessor.IsGenerationInput(record))
            {
                // Webhook inbound can generate receiver without OpenAPI when purpose is clear.
                eligible = unresolved.All(item => !item.Contains("contract is missing", StringComparison.OrdinalIgnoreCase));
                if (!contractAvailable)
                {
                    // still allow webhook skeleton when status is accepted/explicit and no secrets
                    eligible = StatementAssessor.IsGenerationInput(record) &&
                               !SecretLike.IsMatch(text) &&
                               !KnowledgeText.ContainsSecret(text);
                }
            }

            if (type == IntegrationType.Authentication && StatementAssessor.IsGenerationInput(record) &&
                string.Equals(auth, "OAuth2ClientCredentials", StringComparison.OrdinalIgnoreCase))
            {
                eligible = !SecretLike.IsMatch(text) && !KnowledgeText.ContainsSecret(text);
            }

            if (record.StatementStatus is StatementStatus.Suggested or StatementStatus.Unresolved or StatementStatus.Inferred &&
                record.StatementReview != StatementReviewState.Accepted)
            {
                eligible = false;
                unresolved.Add($"Statement status '{record.StatementStatus}' is not accepted for generation.");
            }

            results.Add(new IntegrationRequirement
            {
                Id = Guid.NewGuid(),
                ProjectId = projectId,
                RequirementId = record.RequirementKey,
                ExternalSystemName = InferSystemName(text),
                BusinessPurpose = text.Length > 240 ? text[..240] : text,
                IntegrationType = type,
                Direction = direction,
                Protocol = type switch
                {
                    IntegrationType.RestApi or IntegrationType.ExternalDepartment => "HTTPS/REST",
                    IntegrationType.Soap => "SOAP",
                    IntegrationType.Webhook => "HTTPS/Webhook",
                    IntegrationType.Messaging => "AMQP/Queue",
                    IntegrationType.Database => "SQL",
                    IntegrationType.FileExchange => "File",
                    IntegrationType.Authentication => "OAuth/OIDC",
                    _ => null
                },
                AuthenticationMethod = auth,
                RequestContract = contractAvailable ? "supplied-contract" : null,
                ResponseContract = contractAvailable ? "supplied-contract" : null,
                SecurityClassification = SecretLike.IsMatch(text) ? "sensitive" : "internal",
                EvidenceReferences = evidence,
                StatementStatus = record.StatementStatus,
                UnresolvedQuestions = unresolved,
                ContractAvailable = contractAvailable,
                ContractPath = contractPath,
                ContractFormat = contractPath is null
                    ? null
                    : contractPath.EndsWith(".wsdl", StringComparison.OrdinalIgnoreCase) ? "wsdl" : "openapi",
                GenerationEligible = eligible,
                Detail = eligible
                    ? "Integration requirement is eligible for supported generation."
                    : "Integration identified; generation blocked until contracts/approvals/unresolved items are resolved.",
                CreatedAt = DateTimeOffset.UtcNow
            });
        }

        return results;
    }

    private static bool LooksLikeIntegration(string text)
    {
        string[] markers =
        [
            "external", "api", "webhook", "soap", "wsdl", "oauth", "openid", "message queue",
            "service bus", "rabbitmq", "sqs", "file transfer", "sftp", "kyc provider",
            "payment provider", "insurance", "department", "integrate", "integration",
            "fetch applicant", "status update", "identity provider", "publish event"
        ];
        return markers.Any(marker => text.Contains(marker, StringComparison.OrdinalIgnoreCase));
    }

    private static IntegrationType ClassifyType(string text)
    {
        if (text.Contains("webhook", StringComparison.OrdinalIgnoreCase))
        {
            return IntegrationType.Webhook;
        }

        if (text.Contains("soap", StringComparison.OrdinalIgnoreCase) || text.Contains("wsdl", StringComparison.OrdinalIgnoreCase))
        {
            return IntegrationType.Soap;
        }

        if (text.Contains("oauth", StringComparison.OrdinalIgnoreCase) ||
            text.Contains("openid", StringComparison.OrdinalIgnoreCase) ||
            text.Contains("identity provider", StringComparison.OrdinalIgnoreCase))
        {
            return IntegrationType.Authentication;
        }

        if (text.Contains("queue", StringComparison.OrdinalIgnoreCase) ||
            text.Contains("service bus", StringComparison.OrdinalIgnoreCase) ||
            text.Contains("rabbitmq", StringComparison.OrdinalIgnoreCase) ||
            text.Contains("sqs", StringComparison.OrdinalIgnoreCase) ||
            text.Contains("publish event", StringComparison.OrdinalIgnoreCase))
        {
            return IntegrationType.Messaging;
        }

        if (text.Contains("database", StringComparison.OrdinalIgnoreCase) &&
            text.Contains("external", StringComparison.OrdinalIgnoreCase))
        {
            return IntegrationType.Database;
        }

        if (text.Contains("file transfer", StringComparison.OrdinalIgnoreCase) ||
            text.Contains("sftp", StringComparison.OrdinalIgnoreCase) ||
            text.Contains("csv", StringComparison.OrdinalIgnoreCase))
        {
            return IntegrationType.FileExchange;
        }

        if (text.Contains("department", StringComparison.OrdinalIgnoreCase) ||
            text.Contains("government", StringComparison.OrdinalIgnoreCase))
        {
            return IntegrationType.ExternalDepartment;
        }

        if (text.Contains("api", StringComparison.OrdinalIgnoreCase) ||
            text.Contains("rest", StringComparison.OrdinalIgnoreCase) ||
            text.Contains("http", StringComparison.OrdinalIgnoreCase) ||
            text.Contains("kyc", StringComparison.OrdinalIgnoreCase) ||
            text.Contains("payment", StringComparison.OrdinalIgnoreCase) ||
            text.Contains("insurance", StringComparison.OrdinalIgnoreCase) ||
            text.Contains("inventory", StringComparison.OrdinalIgnoreCase))
        {
            return IntegrationType.RestApi;
        }

        return IntegrationType.Unknown;
    }

    private static IntegrationDirection ClassifyDirection(string text)
    {
        if (text.Contains("webhook", StringComparison.OrdinalIgnoreCase) ||
            text.Contains("receive", StringComparison.OrdinalIgnoreCase))
        {
            return IntegrationDirection.Inbound;
        }

        if (text.Contains("send", StringComparison.OrdinalIgnoreCase) ||
            text.Contains("fetch", StringComparison.OrdinalIgnoreCase) ||
            text.Contains("publish", StringComparison.OrdinalIgnoreCase) ||
            text.Contains("call", StringComparison.OrdinalIgnoreCase))
        {
            return IntegrationDirection.Outbound;
        }

        return IntegrationDirection.Unknown;
    }

    private static string? DetectAuth(string text)
    {
        if (text.Contains("oauth", StringComparison.OrdinalIgnoreCase))
        {
            return "OAuth2ClientCredentials";
        }

        if (text.Contains("api key", StringComparison.OrdinalIgnoreCase))
        {
            return "ApiKey";
        }

        if (text.Contains("bearer", StringComparison.OrdinalIgnoreCase))
        {
            return "BearerToken";
        }

        if (text.Contains("mtls", StringComparison.OrdinalIgnoreCase) ||
            text.Contains("mutual tls", StringComparison.OrdinalIgnoreCase))
        {
            return "MutualTls";
        }

        return null;
    }

    private static string InferSystemName(string text)
    {
        if (text.Contains("kyc", StringComparison.OrdinalIgnoreCase))
        {
            return "kyc-provider";
        }

        if (text.Contains("payment", StringComparison.OrdinalIgnoreCase))
        {
            return "payment-provider";
        }

        if (text.Contains("insurance", StringComparison.OrdinalIgnoreCase))
        {
            return "insurance-system";
        }

        if (text.Contains("inventory", StringComparison.OrdinalIgnoreCase) ||
            text.Contains("accounting", StringComparison.OrdinalIgnoreCase))
        {
            return "erp-external-system";
        }

        if (text.Contains("department", StringComparison.OrdinalIgnoreCase))
        {
            return "external-department-system";
        }

        return "external-reference-system";
    }

    private static string? FindContract(IntegrationType type, IReadOnlyDictionary<string, string>? artifacts)
    {
        if (artifacts is null || artifacts.Count == 0)
        {
            return null;
        }

        foreach (var (name, _) in artifacts)
        {
            if (type == IntegrationType.Soap &&
                (name.EndsWith(".wsdl", StringComparison.OrdinalIgnoreCase) ||
                 name.Contains("wsdl", StringComparison.OrdinalIgnoreCase)))
            {
                return name;
            }

            if (type is IntegrationType.RestApi or IntegrationType.ExternalDepartment &&
                (name.EndsWith(".json", StringComparison.OrdinalIgnoreCase) ||
                 name.Contains("openapi", StringComparison.OrdinalIgnoreCase) ||
                 name.Contains("swagger", StringComparison.OrdinalIgnoreCase)))
            {
                return name;
            }
        }

        return null;
    }
}
