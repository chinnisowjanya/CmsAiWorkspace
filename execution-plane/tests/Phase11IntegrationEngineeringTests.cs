using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using EodbFactory.Domain;
using EodbFactory.DomainPacks;
using EodbFactory.IntegrationEngineering;
using EodbFactory.Knowledge;
using EodbFactory.Orchestration;
using EodbFactory.TechnologyPacks;
using Xunit;

namespace EodbFactory.Tests;

public class Phase11IntegrationEngineeringUnitTests
{
    [Fact]
    public void Scenario1_rest_with_openapi_generates_client()
    {
        var discoverer = new IntegrationRequirementDiscoverer();
        var requirements = new List<RequirementRecord>
        {
            Explicit("REQ-INT-1", "The application must fetch applicant details from an external department REST API.")
        };
        var openApi = """
            {"openapi":"3.0.0","paths":{"/applicants/{id}":{"get":{"operationId":"GetApplicant"}}}}
            """;
        var discovered = discoverer.Discover(Guid.NewGuid(), requirements, new Dictionary<string, string>
        {
            ["openapi.json"] = openApi
        });
        var item = Assert.Single(discovered);
        Assert.True(item.ContractAvailable);
        Assert.True(item.GenerationEligible);
        Assert.Equal(IntegrationType.ExternalDepartment, item.IntegrationType);

        var ops = OpenApiContractReader.ReadOperations(openApi);
        Assert.Contains(ops, op => op.Path.Contains("applicants", StringComparison.OrdinalIgnoreCase));

        var root = CreateTempProject("RestApp");
        try
        {
            var generator = new IntegrationGenerator(new IntegrationPlanner(new IntegrationCapabilityRegistry()), new IntegrationCapabilityRegistry());
            var architecture = ApprovedBlueprint("eodb");
            architecture.Integrations = new IntegrationPlanner(new IntegrationCapabilityRegistry()).Plan(discovered).ToList();
            var result = generator.Generate(new IntegrationGenerationRequest
            {
                ProjectId = Guid.NewGuid(),
                DestinationRoot = root,
                ProjectIdToken = "RestApp",
                Architecture = architecture,
                ArchitectureApproved = true,
                WriteApproved = true,
                Requirements = discovered
            });
            Assert.True(result.FilesWritten);
            Assert.Contains(result.GeneratedFiles, path => path.Contains("HttpClient", StringComparison.OrdinalIgnoreCase));
            Assert.DoesNotContain(Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories)
                .Select(File.ReadAllText), text => text.Contains("Password=", StringComparison.Ordinal));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public void Scenario2_missing_contract_blocks_generation()
    {
        var discoverer = new IntegrationRequirementDiscoverer();
        var discovered = discoverer.Discover(Guid.NewGuid(),
        [
            Explicit("REQ-INT-2", "The application must call an external payment API.")
        ]);
        var item = Assert.Single(discovered);
        Assert.False(item.ContractAvailable);
        Assert.False(item.GenerationEligible);
        Assert.Contains(item.UnresolvedQuestions, q => q.Contains("contract", StringComparison.OrdinalIgnoreCase));

        var generator = new IntegrationGenerator(new IntegrationPlanner(new IntegrationCapabilityRegistry()), new IntegrationCapabilityRegistry());
        var root = CreateTempProject("Missing");
        try
        {
            var result = generator.Generate(new IntegrationGenerationRequest
            {
                DestinationRoot = root,
                ProjectIdToken = "Missing",
                Architecture = ApprovedBlueprint("banking"),
                ArchitectureApproved = true,
                WriteApproved = true,
                Requirements = discovered
            });
            Assert.False(result.FilesWritten);
            Assert.Contains(result.BlockedReasons, reason => reason.Contains("blocked", StringComparison.OrdinalIgnoreCase));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public void Scenario3_soap_is_unimplemented()
    {
        var discoverer = new IntegrationRequirementDiscoverer();
        var discovered = discoverer.Discover(Guid.NewGuid(),
        [
            Explicit("REQ-SOAP", "The application must call a SOAP service defined by WSDL.")
        ], new Dictionary<string, string> { ["service.wsdl"] = "<definitions />" });
        var item = Assert.Single(discovered);
        Assert.Equal(IntegrationType.Soap, item.IntegrationType);
        var boundary = Assert.Single(new IntegrationPlanner(new IntegrationCapabilityRegistry()).Plan(discovered));
        Assert.Equal(IntegrationCapabilityState.Unimplemented, boundary.CapabilityState);
        Assert.False(boundary.MayGenerate);
    }

    [Fact]
    public void Scenario4_oauth_config_uses_secret_reference()
    {
        var discoverer = new IntegrationRequirementDiscoverer();
        var discovered = discoverer.Discover(Guid.NewGuid(),
        [
            Explicit("REQ-OAUTH", "The application must authenticate using OAuth 2.0 client credentials.")
        ]);
        var item = Assert.Single(discovered);
        Assert.Equal(IntegrationType.Authentication, item.IntegrationType);
        Assert.True(item.GenerationEligible);

        var root = CreateTempProject("AuthApp");
        try
        {
            var result = new IntegrationGenerator(new IntegrationPlanner(new IntegrationCapabilityRegistry()), new IntegrationCapabilityRegistry())
                .Generate(new IntegrationGenerationRequest
                {
                    DestinationRoot = root,
                    ProjectIdToken = "AuthApp",
                    Architecture = ApprovedBlueprint("banking"),
                    ArchitectureApproved = true,
                    WriteApproved = true,
                    Requirements = discovered
                });
            Assert.True(result.FilesWritten);
            var text = File.ReadAllText(Directory.EnumerateFiles(root, "OAuth2ClientCredentialsOptions.cs", SearchOption.AllDirectories).Single());
            Assert.Contains("ClientSecretReference", text, StringComparison.Ordinal);
            Assert.DoesNotContain("super-secret", text, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public void Scenario5_webhook_receiver_generated()
    {
        var discoverer = new IntegrationRequirementDiscoverer();
        var discovered = discoverer.Discover(Guid.NewGuid(),
        [
            Explicit("REQ-WH", "The application must receive status updates through webhooks with signature verification.")
        ]);
        Assert.True(Assert.Single(discovered).GenerationEligible);
        var root = CreateTempProject("HookApp");
        try
        {
            var result = new IntegrationGenerator(new IntegrationPlanner(new IntegrationCapabilityRegistry()), new IntegrationCapabilityRegistry())
                .Generate(new IntegrationGenerationRequest
                {
                    DestinationRoot = root,
                    ProjectIdToken = "HookApp",
                    Architecture = ApprovedBlueprint("healthcare"),
                    ArchitectureApproved = true,
                    WriteApproved = true,
                    Requirements = discovered
                });
            Assert.Contains(result.GeneratedFiles, path => path.Contains("Webhook", StringComparison.OrdinalIgnoreCase));
            var endpoint = File.ReadAllText(Directory.EnumerateFiles(root, "WebhookEndpoints.cs", SearchOption.AllDirectories).Single());
            Assert.Contains("Duplicate event", endpoint, StringComparison.Ordinal);
            Assert.Contains("IWebhookSignatureVerifier", endpoint, StringComparison.Ordinal);
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public void Scenario6_messaging_capability_unimplemented()
    {
        var discoverer = new IntegrationRequirementDiscoverer();
        var discovered = discoverer.Discover(Guid.NewGuid(),
        [
            Explicit("REQ-MSG", "The application must publish application events to a message queue.")
        ]);
        var boundary = Assert.Single(new IntegrationPlanner(new IntegrationCapabilityRegistry()).Plan(discovered));
        Assert.Equal("messaging-adapter", boundary.CapabilityId);
        Assert.Equal(IntegrationCapabilityState.Unimplemented, boundary.CapabilityState);
        Assert.False(boundary.MayGenerate);
    }

    [Fact]
    public void Scenario7_security_redacts_and_does_not_execute_urls()
    {
        var discoverer = new IntegrationRequirementDiscoverer();
        var discovered = discoverer.Discover(Guid.NewGuid(),
        [
            Explicit("REQ-SEC", "Call https://evil.example/api with Password=hunter2 for the external API.")
        ], new Dictionary<string, string> { ["openapi.json"] = "{\"openapi\":\"3.0.0\",\"paths\":{}}" });
        var item = Assert.Single(discovered);
        Assert.Contains(item.UnresolvedQuestions, q => q.Contains("URL", StringComparison.OrdinalIgnoreCase) || q.Contains("Credential", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(item.EvidenceReferences, e => e.Contains("url-reference-redacted", StringComparison.OrdinalIgnoreCase));
        Assert.False(item.GenerationEligible);
    }

    [Fact]
    public void Scenario8_suggested_status_blocks_generation()
    {
        var discoverer = new IntegrationRequirementDiscoverer();
        var discovered = discoverer.Discover(Guid.NewGuid(),
        [
            new RequirementRecord
            {
                RequirementKey = "REQ-SUG",
                Text = "The application should integrate with an external REST API.",
                StatementStatus = StatementStatus.Suggested,
                UniversalKind = UniversalKind.Integration
            }
        ], new Dictionary<string, string> { ["openapi.json"] = "{\"openapi\":\"3.0.0\",\"paths\":{\"/x\":{\"get\":{}}}}" });
        Assert.False(Assert.Single(discovered).GenerationEligible);
    }

    [Fact]
    public void Scenario9_domain_independence_same_framework()
    {
        var discoverer = new IntegrationRequirementDiscoverer();
        var planner = new IntegrationPlanner(new IntegrationCapabilityRegistry());
        foreach (var (domain, text) in new[]
                 {
                     ("eodb", "Fetch applicant details from an external department REST API."),
                     ("banking", "Call the KYC provider REST API for verification."),
                     ("healthcare", "Call the insurance system REST API for claim status."),
                     ("erp", "Call the inventory system REST API for stock levels.")
                 })
        {
            var discovered = discoverer.Discover(Guid.NewGuid(),
            [
                Explicit("REQ-" + domain, text)
            ], new Dictionary<string, string> { ["openapi.json"] = "{\"openapi\":\"3.0.0\",\"paths\":{\"/x\":{\"get\":{}}}}" });
            var boundary = Assert.Single(planner.Plan(discovered));
            Assert.True(boundary.MayGenerate, domain);
            Assert.Contains(boundary.CapabilityId, new[] { "rest-http-client", "external-department-rest" });
        }

        // No domain if/else in Universal Core registry.
        Assert.All(new IntegrationCapabilityRegistry().List(), capability =>
            Assert.False(capability.Id.Contains("eodb", StringComparison.OrdinalIgnoreCase) &&
                         capability.Id.Contains("banking", StringComparison.OrdinalIgnoreCase)));
    }

    [Fact]
    public void Architecture_planner_includes_integration_boundaries()
    {
        var domains = DomainPackLoader.LoadDirectory(
            Path.Combine(FactoryRoot(), "domains"),
            FactoryRoot(),
            ModuleCatalog.Load(Path.Combine(FactoryRoot(), "knowledge-base", "eodb-module-catalog.json")));
        var technologies = TechnologyPackLoader.LoadDirectory(Path.Combine(FactoryRoot(), "technology-packs"), FactoryRoot());
        var planner = new ArchitecturePlanner(technologies, domains, new TechnologyCompatibilityService(domains, technologies),
            new IntegrationPlanner(new IntegrationCapabilityRegistry()));
        var integrations = new IntegrationRequirementDiscoverer().Discover(Guid.NewGuid(),
        [
            Explicit("REQ-1", "Call an external department REST API.")
        ], new Dictionary<string, string> { ["openapi.json"] = "{\"openapi\":\"3.0.0\",\"paths\":{\"/a\":{\"get\":{}}}}" });
        var blueprint = planner.Plan(new ArchitecturePlanningRequest
        {
            ProjectId = Guid.NewGuid(),
            JurisdictionCode = "XX",
            DisplayName = "Test",
            DomainConfirmed = true,
            ConfirmedDomainId = "banking",
            ConfirmedPackVersion = "1.0.0",
            Requirements = [Explicit("REQ-1", "Entity Account shall have Balance")],
            IntegrationRequirements = integrations
        });
        Assert.NotEmpty(blueprint.Integrations);
        Assert.Contains(blueprint.Decisions, decision => decision.Title.Contains("Integration", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Capability_registry_distinguishes_implemented_and_unimplemented()
    {
        var registry = new IntegrationCapabilityRegistry();
        Assert.True(registry.IsImplemented("rest-http-client"));
        Assert.False(registry.IsImplemented("soap-wsdl-client"));
        Assert.Equal(IntegrationCapabilityState.Unimplemented, registry.Find("messaging-adapter")!.State);
    }

    private static RequirementRecord Explicit(string key, string text) => new()
    {
        RequirementKey = key,
        Text = text,
        StatementStatus = StatementStatus.Explicit,
        UniversalKind = UniversalKind.Integration,
        SourceDocument = "srs.md",
        SourceLocator = "line 1"
    };

    private static ArchitectureBlueprint ApprovedBlueprint(string domain) => new()
    {
        DomainId = domain,
        PackVersion = "1.0.0",
        TechnologyPackId = "dotnet",
        TechnologyPackVersion = "1.0.0",
        SliceId = "modular-monolith-scaffold",
        Approved = true,
        Ready = true,
        OutputSlug = "XX-SCAFFOLD"
    };

    private static string CreateTempProject(string id)
    {
        var root = Path.Combine(Path.GetTempPath(), "phase11-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(root, "src", id + ".Application"));
        Directory.CreateDirectory(Path.Combine(root, "src", id + ".Infrastructure"));
        Directory.CreateDirectory(Path.Combine(root, "src", id + ".Api"));
        return root;
    }

    private static string FactoryRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "AGENTS.md")) &&
                Directory.Exists(Path.Combine(dir.FullName, "execution-plane")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        throw new InvalidOperationException("Factory root was not found.");
    }
}

[Collection("factory")]
public class Phase11IntegrationEngineeringApiTests
{
    private readonly FactoryWebApp _app;

    public Phase11IntegrationEngineeringApiTests(FactoryWebApp app) => _app = app;

    [Fact]
    public async Task Scenario10_regression_and_api_discovery()
    {
        var client = _app.CreateClient();
        var capabilities = await client.GetFromJsonAsync<List<JsonElement>>("/api/integration-capabilities");
        Assert.Contains(capabilities!, item => item.GetProperty("id").GetString() == "rest-http-client");
        Assert.Contains(capabilities!, item =>
            item.GetProperty("id").GetString() == "soap-wsdl-client" &&
            item.GetProperty("state").GetString() == "Unimplemented");

        var created = await client.PostAsJsonAsync("/api/projects", new { name = "Phase11 Pilot", stateCode = "I1", stateName = "Eleven" });
        created.EnsureSuccessStatusCode();
        var projectId = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        using var form = new MultipartFormDataContent();
        form.Add(new StreamContent(new MemoryStream(Encoding.UTF8.GetBytes(
            "FR-1. The investor shall register with name, email and mobile before applying.\nFR-2. The application must fetch applicant details from an external department REST API."))), "file", "srs.md");
        (await client.PostAsync($"/api/projects/{projectId}/documents", form)).EnsureSuccessStatusCode();

        var started = await client.PostAsync($"/api/orchestration/projects/{projectId}/runs", null);
        started.EnsureSuccessStatusCode();
        using var startedJson = JsonDocument.Parse(await started.Content.ReadAsStringAsync());
        var architect = startedJson.RootElement.GetProperty("tasks").EnumerateArray()
            .Single(task => task.GetProperty("agentId").GetString() == "solution-architect");
        var approved = await client.PostAsJsonAsync($"/api/orchestration/tasks/{architect.GetProperty("id").GetGuid()}/approve",
            new { approver = "Reviewer", comment = "pilot" });
        var text = await approved.Content.ReadAsStringAsync();
        Assert.True(approved.IsSuccessStatusCode, text);

        var discovered = await client.PostAsJsonAsync($"/api/projects/{projectId}/integrations/discover",
            new { contracts = new Dictionary<string, string> { ["openapi.json"] = "{\"openapi\":\"3.0.0\",\"paths\":{\"/applicants\":{\"get\":{}}}}" } });
        var discoverText = await discovered.Content.ReadAsStringAsync();
        Assert.True(discovered.IsSuccessStatusCode, discoverText);
        using var discoverJson = JsonDocument.Parse(discoverText);
        Assert.True(discoverJson.RootElement.GetProperty("count").GetInt32() >= 1);
    }
}
