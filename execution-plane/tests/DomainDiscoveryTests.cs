using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using EodbFactory.Agents;
using EodbFactory.Domain;
using EodbFactory.DomainDiscovery;
using EodbFactory.DomainPacks;
using EodbFactory.Infrastructure;
using EodbFactory.Knowledge;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EodbFactory.Tests;

public class DomainDiscoveryTests
{
    [Fact]
    public void Detector_scores_the_example_domains_without_using_one_generic_word()
    {
        var detector = new DomainDetector(Registry(), Options());
        var eodb = detector.Assess([Text("Government single-window investment approval portal")]);
        Assert.Equal("eodb", eodb.DetectedDomainId);
        Assert.Equal(DiscoveryStatus.LowConfidence, eodb.DiscoveryStatus);
        Assert.Equal(PackAvailability.Available, eodb.PackAvailability);
        Assert.Equal("eodb", eodb.CandidatePackId);
        Assert.Equal("1.0.0", eodb.CandidatePackVersion);
        Assert.Equal("Established", eodb.PackMaturity);
        Assert.Contains(eodb.Slices, slice => slice.Id == "investor-application" && slice.Status == "Implemented");

        var banking = detector.Assess([Text("Banking account and loan management system")]);
        Assert.Equal("banking", banking.DetectedDomainId);
        Assert.Equal(PackAvailability.Available, banking.PackAvailability);
        Assert.Equal("banking", banking.CandidatePackId);
        Assert.DoesNotContain(banking.Alternatives, candidate => candidate.DomainId == "eodb" && candidate.Identified);

        var healthcare = detector.Assess([Text("Hospital management and patient records")]);
        Assert.Equal("healthcare", healthcare.DetectedDomainId);
        Assert.Equal(DiscoveryStatus.HighConfidence, healthcare.DiscoveryStatus);
        Assert.Equal(PackAvailability.Available, healthcare.PackAvailability);
        Assert.Equal("healthcare", healthcare.CandidatePackId);
        Assert.Equal(ConfirmationStatus.Pending, ConfirmationStatus.Pending);

        var erp = detector.Assess([Text("The enterprise resource planning system shall post the general ledger.")]);
        Assert.Equal("erp", erp.DetectedDomainId);
        Assert.Equal(PackAvailability.Available, erp.PackAvailability);

        var education = detector.Assess([Text("The university admission office shall publish the examination system.")]);
        Assert.Equal("education", education.DetectedDomainId);
        Assert.Equal(PackAvailability.Unavailable, education.PackAvailability);

        var logistics = detector.Assess([Text("Logistics and shipment tracking system")]);
        Assert.Equal("logistics", logistics.DetectedDomainId);
        Assert.Equal(DiscoveryStatus.LowConfidence, logistics.DiscoveryStatus);
        Assert.Equal(PackAvailability.Unavailable, logistics.PackAvailability);

        Assert.Null(detector.Assess([Text("The applicant shall submit an application.")]).DetectedDomainId);
        Assert.Null(detector.Assess([Text("The customer shall open an account.")]).DetectedDomainId);
        Assert.Null(detector.Assess([Text("The clinic shall register the patient.")]).DetectedDomainId);
        Assert.Null(detector.Assess([Text("The portal shall accept a payment for the order.")]).DetectedDomainId);
        Assert.Null(detector.Assess([Text("The application shall integrate with an external department.")]).DetectedDomainId);
        Assert.Equal(DiscoveryStatus.Inconclusive, detector.Assess([]).DiscoveryStatus);
        Assert.Equal(DiscoveryStatus.Inconclusive, detector.Assess([Text("   ")]).DiscoveryStatus);
    }

    [Fact]
    public void Confidence_and_margin_come_from_options_and_evidence_is_not_invented()
    {
        var registry = Registry();
        var source = "The investor shall register through the single-window portal.";
        var high = new DomainDetector(registry, Options(0.80, 0.10)).Assess([Text(source)]);
        Assert.Equal(DiscoveryStatus.HighConfidence, high.DiscoveryStatus);
        Assert.Equal(0.80, high.Confidence);
        Assert.Equal("eodb", high.DetectedDomainId);
        Assert.Equal(ConfirmationStatus.Pending, ConfirmationStatus.Pending);
        Assert.All(high.Evidence, match => Assert.Contains(match.Term, source, StringComparison.OrdinalIgnoreCase));

        var low = new DomainDetector(registry, Options(0.81, 0.10)).Assess([Text(source)]);
        Assert.Equal(DiscoveryStatus.LowConfidence, low.DiscoveryStatus);
        Assert.Equal("eodb", low.DetectedDomainId);

        var single = new DomainDetector(registry, Options(0.30, 0.10)).Assess([Text("Government single-window investment approval portal")]);
        Assert.Equal(DiscoveryStatus.LowConfidence, single.DiscoveryStatus);

        var competing = new[]
        {
            Text("The investor shall register through the single-window portal."),
            Text("The hospital management system shall store patient records.")
        };
        var wide = new DomainDetector(registry, Options(0.75, 0.10)).Assess(competing);
        Assert.Equal(DiscoveryStatus.Ambiguous, wide.DiscoveryStatus);
        Assert.Null(wide.DetectedDomainId);
        Assert.Equal(PackAvailability.NotApplicable, wide.PackAvailability);
        var narrow = new DomainDetector(registry, Options(0.75, 0.50)).Assess(
        [
            Text("The investor shall register through the single-window portal."),
            Text("The lender shall run loan management.")
        ]);
        Assert.Equal(DiscoveryStatus.Ambiguous, narrow.DiscoveryStatus);
        var separated = new DomainDetector(registry, Options(0.75, 0.10)).Assess(
        [
            Text("The investor shall register through the single-window portal."),
            Text("The lender shall run loan management.")
        ]);
        Assert.Equal(DiscoveryStatus.HighConfidence, separated.DiscoveryStatus);
        Assert.Equal("eodb", separated.DetectedDomainId);

        var repeated = new DomainDetector(registry, Options()).Assess(
        [
            Text("Government single-window investment approval portal"),
            Text("Another single-window desk opens tomorrow.")
        ]);
        Assert.Equal(0.40, repeated.Confidence);
        Assert.Throws<InvalidOperationException>(() => new DomainDetector(registry, Options(1.5, 0.10)).Assess([Text(source)]));
        Assert.Throws<InvalidOperationException>(() => new DomainDiscoveryOptions { AlternativeMargin = -0.1 }.EnsureValid());
    }

    [Fact]
    public void A_missing_pack_does_not_fall_back_to_eodb()
    {
        var detector = new DomainDetector(Registry(), Options());
        var healthcare = detector.Assess([Text("The hospital management system shall store patient records.")]);
        Assert.Equal("healthcare", healthcare.DetectedDomainId);
        Assert.Equal("healthcare", healthcare.CandidatePackId);
        Assert.NotEqual("eodb", healthcare.CandidatePackId);
        Assert.DoesNotContain(healthcare.Evidence, match => match.DomainId == "eodb");
        var education = detector.Assess([Text("The university admission office shall publish the examination system.")]);
        Assert.Equal("education", education.DetectedDomainId);
        Assert.Null(education.CandidatePackId);
        Assert.Equal(PackAvailability.Unavailable, education.PackAvailability);
        Assert.Null(new DomainDetector(new EmptyRegistry(), Options()).Assess([Text("The investor shall register through the single-window portal.")]).CandidatePackId);
    }

    [Fact]
    public void Agent_catalog_adds_domain_discovery_and_keeps_the_original_specialists()
    {
        var agents = AgentCatalogLoader.Load(Path.Combine(FactoryRoot(), "execution-plane", "agents", "definitions", "agents.json"));
        Assert.Equal(16, agents.Count);
        Assert.Equal(16, agents.Select(agent => agent.AgentId).Distinct().Count());
        Assert.Contains(agents, agent => agent.AgentId == "domain-discovery" && agent.AllowedTools.Count == 0);
        Assert.Contains(agents, agent => agent.AgentId == "solution-architect");
        Assert.Contains(agents, agent => agent.AgentId == "domain-intelligence");
        Assert.Equal(15, agents.Count(agent => agent.AgentId != "domain-discovery"));
        var discovery = agents.Single(agent => agent.AgentId == "domain-discovery");
        Assert.Contains("discoveryStatus", discovery.OutputSchema.Required);
        Assert.Contains("confirmationStatus", discovery.OutputSchema.Required);
        Assert.DoesNotContain("generate_project_structure", discovery.AllowedTools);
    }

    [Fact]
    public async Task Phase3_database_gains_discovery_table_without_changing_requirements()
    {
        var path = Path.Combine(Path.GetTempPath(), "eodb-discovery-" + Guid.NewGuid().ToString("N") + ".db");
        try
        {
            var id = Guid.NewGuid();
            await using (var db = new FactoryDbContext(OptionsOf(path)))
            {
                await db.Database.EnsureCreatedAsync();
                db.Requirements.Add(new RequirementRecord
                {
                    Id = id,
                    ProjectId = Guid.NewGuid(),
                    RequirementKey = "REQ-OLD-0001",
                    Text = "The investor shall register with name, email and mobile before applying.",
                    Classification = "common-eodb",
                    ModuleKey = "investor-registration",
                    SourceDocument = "legacy.md",
                    SourceLocator = "line 4",
                    StatementStatus = StatementStatus.Explicit,
                    UniversalKind = UniversalKind.Functional,
                    DomainPackId = "eodb",
                    DomainPackVersion = "1.0.0",
                    DomainLabel = "common-eodb"
                });
                await db.SaveChangesAsync();
                await db.Database.ExecuteSqlRawAsync("DROP TABLE \"DomainDiscoveries\"");
                await DomainDiscoverySchema.ApplyAsync(db, CancellationToken.None);
            }

            await using var reading = new FactoryDbContext(OptionsOf(path));
            var stored = await reading.Requirements.SingleAsync();
            Assert.Equal(id, stored.Id);
            Assert.Equal(StatementStatus.Explicit, stored.StatementStatus);
            Assert.Equal(UniversalKind.Functional, stored.UniversalKind);
            Assert.Equal("common-eodb", stored.DomainLabel);
            Assert.Equal("line 4", stored.SourceLocator);
            reading.DomainDiscoveries.Add(new DomainDiscoveryRecord
            {
                Id = Guid.NewGuid(),
                ProjectId = stored.ProjectId,
                Sequence = 1,
                AlternativesJson = "[]",
                EvidenceJson = "[]",
                SlicesJson = "[]",
                ConfirmedSlicesJson = "[]",
                PackAvailability = PackAvailability.Unavailable,
                DiscoveryStatus = DiscoveryStatus.LowConfidence,
                ConfirmationStatus = ConfirmationStatus.Pending,
                Reason = "kept",
                RankingExplanation = "kept",
                AssessmentFingerprint = "abc",
                Current = true,
                CreatedAt = DateTimeOffset.UtcNow
            });
            await reading.SaveChangesAsync();
            Assert.Equal(DiscoveryStatus.LowConfidence, (await reading.DomainDiscoveries.SingleAsync()).DiscoveryStatus);
            Assert.DoesNotContain("DROP", DomainDiscoverySchema.PostgresCreateSql, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("CREATE TABLE IF NOT EXISTS", DomainDiscoverySchema.PostgresCreateSql, StringComparison.Ordinal);
        }
        finally
        {
            TryDelete(path);
        }
    }

    private static DomainEvidenceText Text(string text) => new()
    {
        DocumentName = "brief.md",
        Locator = "line 1",
        Text = text,
        Kind = "document"
    };

    private static DomainDiscoveryOptions Options(double threshold = 0.75, double margin = 0.10) =>
        new() { ConfirmationThreshold = threshold, AlternativeMargin = margin };

    private static IDomainPackRegistry Registry()
    {
        var root = FactoryRoot();
        var catalog = ModuleCatalog.Load(Path.Combine(root, "knowledge-base", "eodb-module-catalog.json"));
        return DomainPackLoader.LoadDirectory(Path.Combine(root, "domains"), root, catalog);
    }

    private static string FactoryRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "AGENTS.md")) && Directory.Exists(Path.Combine(dir.FullName, "execution-plane")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        throw new FileNotFoundException("AGENTS.md");
    }

    private static DbContextOptions<FactoryDbContext> OptionsOf(string path) =>
        new DbContextOptionsBuilder<FactoryDbContext>().UseSqlite($"Data Source={path}").Options;

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (IOException)
        {
        }
    }

    private sealed class EmptyRegistry : IDomainPackRegistry
    {
        public IReadOnlyList<DomainPackManifest> List() => [];
        public IDomainPack? Find(string domainId, string? version) => null;
        public IDomainPack Require(string domainId, string? version) => throw new InvalidOperationException($"Domain pack '{domainId}' is not registered.");
    }
}

[Collection("factory")]
public class DomainDiscoveryApiTests
{
    private readonly FactoryWebApp _app;

    public DomainDiscoveryApiTests(FactoryWebApp app) => _app = app;

    [Fact]
    public async Task Confirmation_is_required_and_does_not_generate_or_replace_a_decision()
    {
        var client = _app.CreateClient();
        var projectId = await CreateProjectAsync(client, "DISC");
        await UploadAsync(client, projectId, "The investor shall register through the single-window portal.");
        var first = await PostDiscoveryAsync(client, projectId);
        Assert.Equal("HighConfidence", first.GetProperty("discoveryStatus").GetString());
        Assert.Equal("Pending", first.GetProperty("confirmationStatus").GetString());
        Assert.Equal("eodb", first.GetProperty("detectedDomainId").GetString());
        Assert.Equal("eodb", first.GetProperty("candidatePackId").GetString());
        Assert.Equal("1.0.0", first.GetProperty("candidatePackVersion").GetString());
        Assert.False(first.GetProperty("identityVerified").GetBoolean());
        Assert.Equal("Discovery does not authorize code generation.", first.GetProperty("generation").GetString());
        Assert.Equal("Draft", (await client.GetFromJsonAsync<JsonElement>($"/api/projects/{projectId}")).GetProperty("status").GetString());
        Assert.False(Directory.Exists(Path.Combine(_app.GeneratedPath, "DISC-EODB")));
        var body = first.GetRawText();
        Assert.DoesNotContain("StoredPath", body, StringComparison.Ordinal);
        Assert.DoesNotContain(@"D:\", body, StringComparison.Ordinal);

        var id = first.GetProperty("id").GetGuid();
        var rejectedPack = await client.PostAsJsonAsync($"/api/projects/{projectId}/domain-discovery/{id}/confirm", new { domainId = "healthcare", actor = "Reviewer" });
        Assert.Equal(System.Net.HttpStatusCode.BadRequest, rejectedPack.StatusCode);
        var missingActor = await client.PostAsJsonAsync($"/api/projects/{projectId}/domain-discovery/{id}/confirm", new { domainId = "eodb", actor = " " });
        Assert.Equal(System.Net.HttpStatusCode.BadRequest, missingActor.StatusCode);

        var confirmed = await PostJsonAsync(client, $"/api/projects/{projectId}/domain-discovery/{id}/confirm", new { domainId = "eodb", actor = "Reviewer", note = "Bind the registered pack" });
        Assert.Equal("Confirmed", confirmed.GetProperty("confirmationStatus").GetString());
        Assert.Equal("eodb", confirmed.GetProperty("confirmedPackId").GetString());
        Assert.Equal("1.0.0", confirmed.GetProperty("confirmedPackVersion").GetString());
        Assert.False(confirmed.GetProperty("identityVerified").GetBoolean());
        var again = await PostJsonAsync(client, $"/api/projects/{projectId}/domain-discovery/{id}/confirm", new { domainId = "eodb", actor = "Reviewer" });
        Assert.Equal(confirmed.GetProperty("confirmedAt").GetString(), again.GetProperty("confirmedAt").GetString());

        var preserved = await PostDiscoveryAsync(client, projectId);
        Assert.Equal(id, preserved.GetProperty("id").GetGuid());
        Assert.True(preserved.GetProperty("humanDecisionPreserved").GetBoolean());
        Assert.Equal("Confirmed", preserved.GetProperty("confirmationStatus").GetString());

        var reassessed = await PostJsonAsync(client, $"/api/projects/{projectId}/domain-discovery/{id}/reassess", new { actor = "Reviewer", note = "Look again" });
        Assert.NotEqual(id, reassessed.GetProperty("id").GetGuid());
        Assert.Equal("Pending", reassessed.GetProperty("confirmationStatus").GetString());
        Assert.Equal("Confirmed", reassessed.GetProperty("previousConfirmationStatus").GetString());
        Assert.Equal("Reviewer", reassessed.GetProperty("previousActor").GetString());
        var stale = await client.PostAsJsonAsync($"/api/projects/{projectId}/domain-discovery/{id}/confirm", new { domainId = "eodb", actor = "Reviewer" });
        Assert.Equal(System.Net.HttpStatusCode.BadRequest, stale.StatusCode);
        Assert.False(Directory.Exists(Path.Combine(_app.GeneratedPath, "DISC-EODB")));
    }

    [Fact]
    public async Task Ambiguous_result_can_select_only_a_registered_candidate()
    {
        var client = _app.CreateClient();
        var projectId = await CreateProjectAsync(client, "MIXD");
        await UploadAsync(client, projectId, """
            The investor shall register through the single-window portal.
            The hospital management system shall store patient records.
            """);
        var result = await PostDiscoveryAsync(client, projectId);
        Assert.Equal("Ambiguous", result.GetProperty("discoveryStatus").GetString());
        Assert.False(result.TryGetProperty("detectedDomainId", out var detected) && detected.ValueKind == JsonValueKind.String);
        var id = result.GetProperty("id").GetGuid();
        var healthcareConfirm = await PostJsonAsync(client, $"/api/projects/{projectId}/domain-discovery/{id}/confirm", new { domainId = "healthcare", actor = "Reviewer" });
        Assert.Equal("Confirmed", healthcareConfirm.GetProperty("confirmationStatus").GetString());
        Assert.Equal("healthcare", healthcareConfirm.GetProperty("confirmedDomainId").GetString());
        Assert.NotEqual("eodb", healthcareConfirm.GetProperty("confirmedDomainId").GetString());
        var rejected = await CreateProjectAsync(client, "REJ1");
        await UploadAsync(client, rejected, "Logistics and shipment tracking system");
        var low = await PostDiscoveryAsync(client, rejected);
        Assert.Equal("logistics", low.GetProperty("detectedDomainId").GetString());
        Assert.Equal("Unavailable", low.GetProperty("packAvailability").GetString());
        var lowId = low.GetProperty("id").GetGuid();
        var cannot = await client.PostAsJsonAsync($"/api/projects/{rejected}/domain-discovery/{lowId}/confirm", new { domainId = "logistics", actor = "Reviewer" });
        Assert.Equal(System.Net.HttpStatusCode.BadRequest, cannot.StatusCode);
        var denial = await PostJsonAsync(client, $"/api/projects/{rejected}/domain-discovery/{lowId}/reject", new { actor = "Reviewer", note = "Not this domain" });
        Assert.Equal("Rejected", denial.GetProperty("confirmationStatus").GetString());
        var repeat = await PostJsonAsync(client, $"/api/projects/{rejected}/domain-discovery/{lowId}/reject", new { actor = "Reviewer" });
        Assert.Equal(denial.GetProperty("confirmedAt").GetString(), repeat.GetProperty("confirmedAt").GetString());
    }

    private static async Task<Guid> CreateProjectAsync(HttpClient client, string stateCode)
    {
        var created = await client.PostAsJsonAsync("/api/projects", new { name = "Discovery " + stateCode, stateCode, stateName = "Discovery State" });
        created.EnsureSuccessStatusCode();
        var project = await created.Content.ReadFromJsonAsync<JsonElement>();
        return project.GetProperty("id").GetGuid();
    }

    private static async Task UploadAsync(HttpClient client, Guid projectId, string text)
    {
        using var form = new MultipartFormDataContent();
        form.Add(new ByteArrayContent(Encoding.UTF8.GetBytes(text)), "file", "brief.md");
        var upload = await client.PostAsync($"/api/projects/{projectId}/documents", form);
        upload.EnsureSuccessStatusCode();
    }

    private static async Task<JsonElement> PostDiscoveryAsync(HttpClient client, Guid projectId) =>
        await PostJsonAsync(client, $"/api/projects/{projectId}/domain-discovery", new { });

    private static async Task<JsonElement> PostJsonAsync(HttpClient client, string url, object body)
    {
        var response = await client.PostAsJsonAsync(url, body);
        var text = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, text);
        return JsonDocument.Parse(text).RootElement.Clone();
    }
}
