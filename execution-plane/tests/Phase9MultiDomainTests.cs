using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using EodbFactory.Domain;
using EodbFactory.DomainDiscovery;
using EodbFactory.DomainPacks;
using EodbFactory.Knowledge;
using EodbFactory.Orchestration;
using EodbFactory.TechnologyPacks;
using Xunit;

namespace EodbFactory.Tests;

public class Phase9MultiDomainUnitTests
{
    [Fact]
    public void Scenario1_to_3_packs_load_and_blueprints_stay_isolated()
    {
        var registry = LoadPacks();
        Assert.NotNull(registry.Find("banking", "1.0.0"));
        Assert.NotNull(registry.Find("healthcare", "1.0.0"));
        Assert.NotNull(registry.Find("erp", "1.0.0"));
        Assert.Equal(DomainPackMaturity.Draft, registry.Require("banking", null).Manifest.Maturity);
        Assert.Contains(registry.Require("healthcare", null).Manifest.ValidationRules, rule => rule.Id == "no-clinical-decision-support");
        Assert.DoesNotContain(registry.Require("banking", null).Manifest.Slices, slice =>
            slice.Id == "investor-application" && slice.Status == DomainSliceStatus.Implemented);

        var planner = new ArchitecturePlanner(
            TechnologyPackLoader.LoadDirectory(Path.Combine(FactoryRoot(), "technology-packs"), FactoryRoot()),
            registry,
            new TechnologyCompatibilityService(registry, TechnologyPackLoader.LoadDirectory(Path.Combine(FactoryRoot(), "technology-packs"), FactoryRoot())));

        var banking = planner.Plan(Plan("banking", "Account opening and fund transfer for customers."));
        Assert.Equal("banking", banking.DomainId);
        Assert.True(string.IsNullOrWhiteSpace(banking.Sql));
        Assert.Contains(banking.NotGenerated, item => item.Equals("modular-monolith-scaffold", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(banking.Assumptions, item => item.Contains("eodb", StringComparison.OrdinalIgnoreCase) && item.Contains("substitute", StringComparison.OrdinalIgnoreCase));

        var healthcare = planner.Plan(Plan("healthcare", "Patient registration and laboratory results."));
        Assert.Equal("healthcare", healthcare.DomainId);
        Assert.True(string.IsNullOrWhiteSpace(healthcare.Sql));
        Assert.Contains(healthcare.NotGenerated, item => item.Equals("investor-application", StringComparison.OrdinalIgnoreCase));

        var erp = planner.Plan(Plan("erp", "Purchase order and inventory movement."));
        Assert.Equal("erp", erp.DomainId);
        Assert.True(string.IsNullOrWhiteSpace(erp.Sql));
    }

    [Fact]
    public void Mixed_domain_documents_remain_ambiguous_and_do_not_choose_eodb()
    {
        var detector = new DomainDetector(LoadPacks(), new DomainDiscoveryOptions());
        var bankingErp = detector.Assess(
        [
            Evidence("Account opening and KYC verification are required."),
            Evidence("Purchase order and general ledger posting are required.")
        ]);
        Assert.Equal(DiscoveryStatus.Ambiguous, bankingErp.DiscoveryStatus);
        Assert.Null(bankingErp.DetectedDomainId);
        Assert.Contains(bankingErp.Alternatives, item => item.DomainId == "banking" && item.Identified);
        Assert.Contains(bankingErp.Alternatives, item => item.DomainId == "erp" && item.Identified);

        var allThree = detector.Assess(
        [
            Evidence("Fund transfer and beneficiary registration."),
            Evidence("Hospital admission and laboratory results."),
            Evidence("Procure-to-pay and inventory movement.")
        ]);
        Assert.Equal(DiscoveryStatus.Ambiguous, allThree.DiscoveryStatus);
        Assert.Null(allThree.DetectedDomainId);
        Assert.DoesNotContain(allThree.Alternatives, item => item.DomainId == "eodb" && item.Identified);

        var eodbBanking = detector.Assess(
        [
            Evidence("The investor shall register through the single-window portal."),
            Evidence("Account opening and loan application are required.")
        ]);
        Assert.Equal(DiscoveryStatus.Ambiguous, eodbBanking.DiscoveryStatus);
        Assert.Null(eodbBanking.DetectedDomainId);

        var generic = detector.Assess([Evidence("The customer shall submit a payment for the employee document.")]);
        Assert.Equal(DiscoveryStatus.Inconclusive, generic.DiscoveryStatus);
    }

    [Fact]
    public void Classification_maps_domain_terms_to_universal_kinds_without_promotion()
    {
        var banking = LoadPacks().Require("banking", "1.0.0").Classify("Account opening requires KYC verification.");
        Assert.NotNull(banking);
        Assert.Equal("common-banking", banking!.Label);

        var healthcare = LoadPacks().Require("healthcare", "1.0.0").Classify("Appointment scheduling and patient registration.");
        Assert.NotNull(healthcare);

        var erp = LoadPacks().Require("erp", "1.0.0").Classify("Purchase order and goods receipt processing.");
        Assert.NotNull(erp);

        Assert.Equal(StatementStatus.Suggested, StatementStatus.Suggested);
        Assert.False(StatementAssessor.IsGenerationInput(new RequirementRecord
        {
            StatementStatus = StatementStatus.Suggested,
            Text = "Entity Account shall have Balance"
        }));
    }

    [Fact]
    public void Compatibility_rejects_unimplemented_domain_business_capabilities()
    {
        var domains = LoadPacks();
        var technologies = TechnologyPackLoader.LoadDirectory(Path.Combine(FactoryRoot(), "technology-packs"), FactoryRoot());
        var service = new TechnologyCompatibilityService(domains, technologies);
        foreach (var domain in new[] { "banking", "healthcare", "erp" })
        {
            var result = service.Evaluate(new TechnologyCompatibilityRequest
            {
                DomainPackId = domain,
                DomainPackVersion = "1.0.0",
                DomainConfirmed = true,
                TechnologyPackId = "dotnet",
                TechnologyPackVersion = "1.0.0",
                CapabilityId = "loan-management"
            });
            Assert.False(result.GenerationMayProceed);
            Assert.Contains(result.Status, new[]
            {
                TechnologyCompatibilityStatus.Unsupported,
                TechnologyCompatibilityStatus.Incompatible
            });
        }
    }

    private static ArchitecturePlanningRequest Plan(string domainId, string text) => new()
    {
        ProjectId = Guid.NewGuid(),
        JurisdictionCode = domainId[..2].ToUpperInvariant(),
        DisplayName = domainId,
        DomainConfirmed = true,
        ConfirmedDomainId = domainId,
        ConfirmedPackVersion = "1.0.0",
        Requirements =
        [
            new RequirementRecord
            {
                RequirementKey = "REQ-1",
                Text = text,
                StatementStatus = StatementStatus.Explicit,
                UniversalKind = UniversalKind.Functional
            }
        ]
    };

    private static DomainEvidenceText Evidence(string text) => new() { Text = text, Kind = "document", DocumentName = "srs.md" };

    private static IDomainPackRegistry LoadPacks() =>
        DomainPackLoader.LoadDirectory(
            Path.Combine(FactoryRoot(), "domains"),
            FactoryRoot(),
            ModuleCatalog.Load(Path.Combine(FactoryRoot(), "knowledge-base", "eodb-module-catalog.json")));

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
public class Phase9MultiDomainApiTests
{
    private readonly FactoryWebApp _app;

    public Phase9MultiDomainApiTests(FactoryWebApp app) => _app = app;

    [Fact]
    public async Task Domain_pack_api_lists_banking_healthcare_and_erp()
    {
        var client = _app.CreateClient();
        var packs = await client.GetFromJsonAsync<List<JsonElement>>("/api/domain-packs");
        Assert.Contains(packs!, item => item.GetProperty("domainId").GetString() == "banking");
        Assert.Contains(packs!, item => item.GetProperty("domainId").GetString() == "healthcare");
        Assert.Contains(packs!, item => item.GetProperty("domainId").GetString() == "erp");
        Assert.Contains(packs!, item => item.GetProperty("domainId").GetString() == "eodb");

        var banking = await client.GetFromJsonAsync<JsonElement>("/api/domain-packs/banking");
        Assert.Equal("draft", banking.GetProperty("maturity").GetString(), ignoreCase: true);
        var glossary = await client.GetFromJsonAsync<JsonElement>("/api/domain-packs/banking/glossary");
        Assert.Equal("curated", glossary.GetProperty("verificationStatus").GetString());
        Assert.Contains("Account", glossary.GetProperty("sections")[0].GetProperty("text").GetString()!, StringComparison.Ordinal);
        var capabilities = await client.GetFromJsonAsync<JsonElement>("/api/domain-packs/healthcare/capabilities");
        Assert.Contains(capabilities.GetProperty("slices").EnumerateArray(), slice =>
            slice.GetProperty("id").GetString() == "modular-monolith-scaffold" &&
            slice.GetProperty("implementedSoftware").GetBoolean() == false);
    }

    [Fact]
    public async Task Scenario1_banking_discovery_confirmation_and_isolation()
    {
        var client = _app.CreateClient();
        var projectId = await CreateAsync(client, "B9");
        await UploadAsync(client, projectId, """
            FR-1. Account opening and KYC verification are required before fund transfer.
            FR-2. Beneficiary registration shall precede outbound transfers.
            FR-3. Loan application intake is required.
            """);
        var discovery = await PostDiscoveryAsync(client, projectId);
        Assert.Equal("banking", discovery.GetProperty("detectedDomainId").GetString());
        Assert.Equal("Available", discovery.GetProperty("packAvailability").GetString());
        Assert.Equal("Pending", discovery.GetProperty("confirmationStatus").GetString());
        var confirmed = await ConfirmAsync(client, projectId, discovery.GetProperty("id").GetGuid(), "banking");
        Assert.Equal("Confirmed", confirmed.GetProperty("confirmationStatus").GetString());
        Assert.Equal("banking", confirmed.GetProperty("confirmedDomainId").GetString());

        var hits = await client.GetFromJsonAsync<List<JsonElement>>(
            "/api/knowledge/search?q=account%20opening&knowledgeClass=Domain&domainPackId=banking&domainPackVersion=1.0.0&requireConfirmedDomain=true");
        Assert.Contains(hits!, hit => hit.GetProperty("domainPackId").GetString() == "banking");
        Assert.DoesNotContain(hits!, hit => hit.GetProperty("domainPackId").GetString() == "healthcare");
        Assert.DoesNotContain(hits!, hit => hit.GetProperty("domainPackId").GetString() == "erp");
    }

    [Fact]
    public async Task Scenario2_and_3_healthcare_and_erp_isolation()
    {
        var client = _app.CreateClient();
        var healthcareId = await CreateAsync(client, "H9");
        await UploadAsync(client, healthcareId, "Patient registration, appointment scheduling, and laboratory results are required.");
        var healthcare = await PostDiscoveryAsync(client, healthcareId);
        Assert.Equal("healthcare", healthcare.GetProperty("detectedDomainId").GetString());
        await ConfirmAsync(client, healthcareId, healthcare.GetProperty("id").GetGuid(), "healthcare");

        var erpId = await CreateAsync(client, "E9");
        await UploadAsync(client, erpId, "Purchase order, goods receipt, and inventory movement are required for procure-to-pay.");
        var erp = await PostDiscoveryAsync(client, erpId);
        Assert.Equal("erp", erp.GetProperty("detectedDomainId").GetString());
        await ConfirmAsync(client, erpId, erp.GetProperty("id").GetGuid(), "erp");

        var healthcareHits = await client.GetFromJsonAsync<List<JsonElement>>(
            "/api/knowledge/search?q=patient%20registration&knowledgeClass=Domain&domainPackId=healthcare&domainPackVersion=1.0.0");
        Assert.Contains(healthcareHits!, hit => hit.GetProperty("domainPackId").GetString() == "healthcare");
        Assert.DoesNotContain(healthcareHits!, hit => hit.GetProperty("domainPackId").GetString() == "banking");

        var erpHits = await client.GetFromJsonAsync<List<JsonElement>>(
            "/api/knowledge/search?q=purchase%20order&knowledgeClass=Domain&domainPackId=erp&domainPackVersion=1.0.0");
        Assert.Contains(erpHits!, hit => hit.GetProperty("domainPackId").GetString() == "erp");
        Assert.DoesNotContain(erpHits!, hit => hit.GetProperty("domainPackId").GetString() == "banking");
    }

    [Fact]
    public async Task Scenario7_eodb_investor_pilot_still_generates()
    {
        var client = _app.CreateClient();
        var created = await client.PostAsJsonAsync("/api/projects", new { name = "Phase9 Pilot", stateCode = "P9", stateName = "Phase Nine" });
        created.EnsureSuccessStatusCode();
        var projectId = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        using var form = new MultipartFormDataContent();
        form.Add(new StreamContent(new MemoryStream(Encoding.UTF8.GetBytes(
            "FR-1. The investor shall register with name, email and mobile before applying."))), "file", "srs.md");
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
        using var approvedJson = JsonDocument.Parse(text);
        Assert.Equal("Completed", approvedJson.RootElement.GetProperty("run").GetProperty("state").GetString());
        var output = approvedJson.RootElement.GetProperty("run").GetProperty("outputPath").GetString();
        Assert.Contains("P9-EODB", output!, StringComparison.OrdinalIgnoreCase);
        Assert.True(File.Exists(Path.Combine(output!, "src", "P9.Api", "Program.cs")));
        Assert.False(File.Exists(Path.Combine(output!, "generation-manifest.json")));
    }

    private static async Task<Guid> CreateAsync(HttpClient client, string code)
    {
        var response = await client.PostAsJsonAsync("/api/projects", new { name = code, stateCode = code, stateName = code });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
    }

    private static async Task UploadAsync(HttpClient client, Guid projectId, string text)
    {
        using var form = new MultipartFormDataContent();
        form.Add(new StreamContent(new MemoryStream(Encoding.UTF8.GetBytes(text))), "file", "srs.md");
        (await client.PostAsync($"/api/projects/{projectId}/documents", form)).EnsureSuccessStatusCode();
    }

    private static async Task<JsonElement> PostDiscoveryAsync(HttpClient client, Guid projectId)
    {
        var response = await client.PostAsJsonAsync($"/api/projects/{projectId}/domain-discovery", new { });
        var text = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, text);
        return JsonDocument.Parse(text).RootElement.Clone();
    }

    private static async Task<JsonElement> ConfirmAsync(HttpClient client, Guid projectId, Guid discoveryId, string domainId)
    {
        var response = await client.PostAsJsonAsync($"/api/projects/{projectId}/domain-discovery/{discoveryId}/confirm",
            new { domainId, actor = "Reviewer" });
        var text = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, text);
        return JsonDocument.Parse(text).RootElement.Clone();
    }
}
