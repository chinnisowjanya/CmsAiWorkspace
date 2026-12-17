using System.Net.Http.Json;
using System.Text.Json;
using EodbFactory.Context;
using EodbFactory.Domain;
using EodbFactory.DomainPacks;
using EodbFactory.Knowledge;
using EodbFactory.TechnologyPacks;
using Xunit;

namespace EodbFactory.Tests;

[Collection("factory")]
public class TechnologyPackTests
{
    private readonly FactoryWebApp _app;

    public TechnologyPackTests(FactoryWebApp app) => _app = app;

    [Fact]
    public void Dotnet_pack_is_registered_as_pilot_1_0_0()
    {
        var registry = LoadProduction();
        var pack = registry.Require(DotNetTechnologyPack.TechnologyId, DotNetTechnologyPack.Version);
        Assert.Equal("dotnet", pack.Manifest.TechnologyId);
        Assert.Equal("1.0.0", pack.Manifest.Version);
        Assert.Equal(TechnologyPackMaturity.Pilot, pack.Manifest.Maturity);
        Assert.Equal(".NET", pack.Manifest.Name);
        Assert.Contains(".NET 10", pack.Manifest.Runtimes);
        Assert.Contains("ASP.NET Core", pack.Manifest.Frameworks);
        Assert.Contains("sqlite", pack.Manifest.Databases);
        Assert.Contains("modular-monolith", pack.Manifest.ArchitecturePatterns);
        Assert.Equal("valid", pack.Manifest.ValidationStatus);
        Assert.Equal("technology-packs/dotnet/pack.json", pack.Manifest.ManifestLocation);
        Assert.Single(registry.List());
    }

    [Fact]
    public void Investor_capability_is_implemented_and_planned_capabilities_are_not()
    {
        var registry = LoadProduction();
        Assert.True(registry.IsCapabilityImplemented("dotnet", "1.0.0", "investor-application"));
        var investor = Assert.Single(registry.ListCapabilities("dotnet", "1.0.0"), capability => capability.Id == "investor-application");
        Assert.Equal(TechnologyCapabilityStatus.Implemented, investor.Status);
        Assert.Equal("ProjectGenerator", investor.ImplementationComponent);

        Assert.False(registry.IsCapabilityImplemented("dotnet", "1.0.0", "project-scaffolding"));
        Assert.False(registry.IsCapabilityImplemented("dotnet", "1.0.0", "authentication-authorization"));
        Assert.True(registry.IsCapabilityImplemented("dotnet", "1.0.0", "modular-monolith-scaffold"));
        var scaffold = Assert.Single(registry.ListCapabilities("dotnet", "1.0.0"), capability => capability.Id == "modular-monolith-scaffold");
        Assert.Equal(TechnologyCapabilityStatus.Implemented, scaffold.Status);
        Assert.Equal("GenericScaffoldGenerator", scaffold.ImplementationComponent);
        var planned = Assert.Single(registry.ListCapabilities("dotnet", "1.0.0"), capability => capability.Id == "api-generation");
        Assert.Equal(TechnologyCapabilityStatus.Planned, planned.Status);
        Assert.Null(planned.ImplementationComponent);
    }

    [Fact]
    public void Unknown_technology_does_not_fall_back_to_dotnet()
    {
        var registry = LoadProduction();
        Assert.Null(registry.Find("java", null));
        Assert.Null(registry.Find("python", "1.0.0"));
        var missing = Assert.Throws<InvalidOperationException>(() => registry.Require("java", null));
        Assert.Contains("not a substitute", missing.Message);
        Assert.DoesNotContain("ProjectGenerator", missing.Message);
        var wrongVersion = Assert.Throws<InvalidOperationException>(() => registry.Require("dotnet", "9.0.0"));
        Assert.Contains("9.0.0", wrongVersion.Message);
        Assert.DoesNotContain("not a substitute", wrongVersion.Message);
    }

    [Fact]
    public void Invalid_and_duplicate_manifests_are_rejected()
    {
        var malformed = NewDirectory();
        var badVersion = NewDirectory();
        var badMaturity = NewDirectory();
        var badStatus = NewDirectory();
        var missing = NewDirectory();
        var escaping = NewDirectory();
        var unsupported = NewDirectory();
        var duplicate = NewDirectory();
        try
        {
            File.WriteAllText(Path.Combine(malformed, "pack.json"), "{");
            var malformedError = Assert.Throws<InvalidOperationException>(() => TechnologyPackLoader.LoadDirectory(malformed, FactoryRoot()));
            Assert.Contains("malformed", malformedError.Message);

            File.WriteAllText(Path.Combine(badVersion, "pack.json"), """{ "technologyId": "dotnet", "version": "latest" }""");
            var versionError = Assert.Throws<InvalidOperationException>(() => TechnologyPackLoader.LoadDirectory(badVersion, FactoryRoot()));
            Assert.Contains("invalid version", versionError.Message);

            WriteValid(Path.Combine(badMaturity, "pack.json"), "1.0.0", maturity: "gold");
            var maturityError = Assert.Throws<InvalidOperationException>(() => TechnologyPackLoader.LoadDirectory(badMaturity, FactoryRoot()));
            Assert.Contains("invalid maturity", maturityError.Message);

            WriteValid(Path.Combine(badStatus, "pack.json"), "1.0.0", capabilityStatus: "ready");
            var statusError = Assert.Throws<InvalidOperationException>(() => TechnologyPackLoader.LoadDirectory(badStatus, FactoryRoot()));
            Assert.Contains("invalid capability", statusError.Message);

            WriteValid(Path.Combine(missing, "pack.json"), "1.0.0", guidance: "control-plane/standards/missing-dotnet.md");
            var missingError = Assert.Throws<InvalidOperationException>(() => TechnologyPackLoader.LoadDirectory(missing, FactoryRoot()));
            Assert.Contains("missing guidance", missingError.Message);

            WriteValid(Path.Combine(escaping, "pack.json"), "1.0.0", guidance: "../outside.md");
            var escapeError = Assert.Throws<InvalidOperationException>(() => TechnologyPackLoader.LoadDirectory(escaping, FactoryRoot()));
            Assert.Contains("escapes the factory root", escapeError.Message);

            File.WriteAllText(Path.Combine(unsupported, "pack.json"), """{ "technologyId": "java", "version": "1.0.0" }""");
            var unsupportedError = Assert.Throws<InvalidOperationException>(() => TechnologyPackLoader.LoadDirectory(unsupported, FactoryRoot()));
            Assert.Contains("not implemented", unsupportedError.Message);
            Assert.Contains("does not substitute dotnet", unsupportedError.Message);

            WriteValid(Path.Combine(duplicate, "a", "pack.json"), "1.0.0");
            WriteValid(Path.Combine(duplicate, "b", "pack.json"), "1.0.0");
            var duplicateError = Assert.Throws<InvalidOperationException>(() => TechnologyPackLoader.LoadDirectory(duplicate, FactoryRoot()));
            Assert.Contains("registered more than once", duplicateError.Message);
        }
        finally
        {
            Directory.Delete(malformed, true);
            Directory.Delete(badVersion, true);
            Directory.Delete(badMaturity, true);
            Directory.Delete(badStatus, true);
            Directory.Delete(missing, true);
            Directory.Delete(escaping, true);
            Directory.Delete(unsupported, true);
            Directory.Delete(duplicate, true);
        }
    }

    [Fact]
    public void Compatibility_admits_eodb_dotnet_investor_and_rejects_unsupported_combinations()
    {
        var service = new TechnologyCompatibilityService(DomainRegistry(), LoadProduction());
        var compatible = service.Evaluate(new TechnologyCompatibilityRequest
        {
            DomainPackId = "eodb",
            DomainPackVersion = "1.0.0",
            DomainConfirmed = true,
            TechnologyPackId = "dotnet",
            TechnologyPackVersion = "1.0.0",
            CapabilityId = "investor-application"
        });
        Assert.Equal(TechnologyCompatibilityStatus.Compatible, compatible.Status);
        Assert.True(compatible.GenerationMayProceed);
        Assert.True(compatible.HumanApprovalRequired);

        var planned = service.Evaluate(new TechnologyCompatibilityRequest
        {
            DomainPackId = "eodb",
            DomainPackVersion = "1.0.0",
            DomainConfirmed = true,
            TechnologyPackId = "dotnet",
            TechnologyPackVersion = "1.0.0",
            CapabilityId = "project-scaffolding"
        });
        Assert.Equal(TechnologyCompatibilityStatus.Unsupported, planned.Status);
        Assert.False(planned.GenerationMayProceed);
        Assert.Contains(planned.UnsupportedCapabilities, item => item == "project-scaffolding");

        var unknownTechnology = service.Evaluate(new TechnologyCompatibilityRequest
        {
            DomainPackId = "eodb",
            DomainPackVersion = "1.0.0",
            DomainConfirmed = true,
            TechnologyPackId = "java",
            TechnologyPackVersion = "1.0.0",
            CapabilityId = "investor-application"
        });
        Assert.Equal(TechnologyCompatibilityStatus.Unsupported, unknownTechnology.Status);
        Assert.Contains("not a substitute", string.Join(" ", unknownTechnology.Reasons));

        var unknownDomain = service.Evaluate(new TechnologyCompatibilityRequest
        {
            DomainPackId = "healthcare",
            DomainPackVersion = "1.0.0",
            DomainConfirmed = true,
            TechnologyPackId = "dotnet",
            TechnologyPackVersion = "1.0.0",
            CapabilityId = "investor-application"
        });
        Assert.Equal(TechnologyCompatibilityStatus.Incompatible, unknownDomain.Status);
        Assert.Contains("healthcare", string.Join(" ", unknownDomain.Reasons), StringComparison.OrdinalIgnoreCase);
        Assert.Contains("not allowed", string.Join(" ", unknownDomain.Reasons), StringComparison.OrdinalIgnoreCase);
        Assert.False(unknownDomain.GenerationMayProceed);

        var missingDomain = service.Evaluate(new TechnologyCompatibilityRequest
        {
            DomainPackId = "education",
            DomainPackVersion = "1.0.0",
            DomainConfirmed = true,
            TechnologyPackId = "dotnet",
            TechnologyPackVersion = "1.0.0",
            CapabilityId = "investor-application"
        });
        Assert.Equal(TechnologyCompatibilityStatus.Unsupported, missingDomain.Status);
        Assert.Contains("not a substitute", string.Join(" ", missingDomain.Reasons));

        var unconfirmed = service.Evaluate(new TechnologyCompatibilityRequest
        {
            DomainPackId = "eodb",
            DomainPackVersion = "1.0.0",
            DomainConfirmed = false,
            TechnologyPackId = "dotnet",
            TechnologyPackVersion = "1.0.0",
            CapabilityId = "investor-application"
        });
        Assert.Equal(TechnologyCompatibilityStatus.RequiresConfirmation, unconfirmed.Status);
        Assert.False(unconfirmed.GenerationMayProceed);

        var selection = service.InspectSelection(new TechnologyCompatibilityRequest
        {
            DomainPackId = "eodb",
            DomainPackVersion = "1.0.0",
            DomainConfirmed = true,
            TechnologyPackId = "dotnet",
            TechnologyPackVersion = "1.0.0",
            CapabilityId = "investor-application"
        });
        Assert.Equal("dotnet", selection.SelectedTechnologyId);
        Assert.Equal("1.0.0", selection.SelectedVersion);
        Assert.False(selection.SelectionGeneratesProject);
        Assert.Contains(selection.UnsupportedCapabilities, item => item == "authentication-authorization");
    }

    [Fact]
    public void Registry_metadata_cannot_be_overridden_by_narrated_capability_claims()
    {
        var registry = LoadProduction();
        Assert.False(registry.IsCapabilityImplemented("dotnet", "1.0.0", "authentication-authorization"));
        var service = new TechnologyCompatibilityService(DomainRegistry(), registry);
        var claimed = service.Evaluate(new TechnologyCompatibilityRequest
        {
            DomainPackId = "eodb",
            DomainPackVersion = "1.0.0",
            DomainConfirmed = true,
            TechnologyPackId = "dotnet",
            TechnologyPackVersion = "1.0.0",
            CapabilityId = "authentication-authorization"
        });
        Assert.Equal(TechnologyCompatibilityStatus.Unsupported, claimed.Status);
        Assert.False(claimed.GenerationMayProceed);
    }

    [Fact]
    public void Context_filters_technology_by_selected_pack_and_keeps_domain_discovery_document_only()
    {
        var classes = AgentKnowledgeAccess.ClassesFor("domain-discovery");
        Assert.Equal([KnowledgeClass.Document], classes);
        Assert.DoesNotContain(KnowledgeClass.Technology, classes);

        var architect = AgentKnowledgeAccess.ClassesFor("solution-architect");
        Assert.Contains(KnowledgeClass.Technology, architect);
        Assert.Contains(KnowledgeClass.Domain, architect);

        var generator = AgentKnowledgeAccess.ClassesFor("platform.project-generator");
        Assert.Contains(KnowledgeClass.Technology, generator);
        Assert.DoesNotContain(KnowledgeClass.Domain, generator);
        Assert.DoesNotContain(KnowledgeClass.Implementation, generator);
    }

    [Fact]
    public async Task Api_lists_dotnet_pack_and_evaluates_compatibility()
    {
        var client = _app.CreateClient();
        var packs = await client.GetFromJsonAsync<List<JsonElement>>("/api/technology-packs");
        var pack = Assert.Single(packs!);
        Assert.Equal("dotnet", pack.GetProperty("technologyId").GetString());
        Assert.Equal("1.0.0", pack.GetProperty("version").GetString());
        Assert.Equal("Pilot", pack.GetProperty("maturity").GetString());

        var capabilities = await client.GetFromJsonAsync<List<JsonElement>>("/api/technology-packs/dotnet/capabilities?version=1.0.0");
        Assert.Contains(capabilities!, item => item.GetProperty("id").GetString() == "investor-application" && item.GetProperty("status").GetString() == "Implemented");
        Assert.Contains(capabilities!, item => item.GetProperty("id").GetString() == "project-scaffolding" && item.GetProperty("status").GetString() == "Planned");

        var compatible = await client.PostAsJsonAsync("/api/technology-packs/compatibility", new
        {
            domainPackId = "eodb",
            domainPackVersion = "1.0.0",
            domainConfirmed = true,
            technologyPackId = "dotnet",
            technologyPackVersion = "1.0.0",
            capabilityId = "investor-application"
        });
        compatible.EnsureSuccessStatusCode();
        using var compatibleDocument = JsonDocument.Parse(await compatible.Content.ReadAsStringAsync());
        Assert.Equal("Compatible", compatibleDocument.RootElement.GetProperty("status").GetString());
        Assert.True(compatibleDocument.RootElement.GetProperty("generationMayProceed").GetBoolean());
        Assert.True(compatibleDocument.RootElement.GetProperty("humanApprovalRequired").GetBoolean());

        var unsupported = await client.PostAsJsonAsync("/api/technology-packs/compatibility", new
        {
            domainPackId = "eodb",
            domainPackVersion = "1.0.0",
            domainConfirmed = true,
            technologyPackId = "java",
            technologyPackVersion = "1.0.0",
            capabilityId = "investor-application"
        });
        unsupported.EnsureSuccessStatusCode();
        using var unsupportedDocument = JsonDocument.Parse(await unsupported.Content.ReadAsStringAsync());
        Assert.Equal("Unsupported", unsupportedDocument.RootElement.GetProperty("status").GetString());
        Assert.False(unsupportedDocument.RootElement.GetProperty("generationMayProceed").GetBoolean());

        var missing = await client.GetAsync("/api/technology-packs/java");
        Assert.Equal(System.Net.HttpStatusCode.NotFound, missing.StatusCode);
    }

    private static TechnologyPackRegistry LoadProduction() =>
        TechnologyPackLoader.LoadDirectory(Path.Combine(FactoryRoot(), "technology-packs"), FactoryRoot());

    private static IDomainPackRegistry DomainRegistry() =>
        DomainPackLoader.LoadDirectory(Path.Combine(FactoryRoot(), "domains"), FactoryRoot(),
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

    private static string NewDirectory()
    {
        var path = Path.Combine(Path.GetTempPath(), "eodb-tech-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        return path;
    }

    private static void WriteValid(
        string path,
        string version,
        string maturity = "pilot",
        string capabilityStatus = "implemented",
        string guidance = "control-plane/standards/dotnet.md")
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var implementation = capabilityStatus.Equals("implemented", StringComparison.OrdinalIgnoreCase)
            ? """, "implementationComponent": "ProjectGenerator" """
            : "";
        File.WriteAllText(path, $$"""
            {
              "technologyId": "dotnet",
              "name": ".NET",
              "version": "{{version}}",
              "description": "Test technology pack.",
              "maturity": "{{maturity}}",
              "runtimes": [ ".NET 10" ],
              "frameworks": [ "ASP.NET Core" ],
              "databases": [ "sqlite" ],
              "architecturePatterns": [ "modular-monolith" ],
              "allowedDomainIds": [ "eodb" ],
              "guidancePaths": [ "{{guidance}}" ],
              "capabilities": [
                {
                  "id": "investor-application",
                  "name": "Investor application generation",
                  "description": "Existing generator.",
                  "status": "{{capabilityStatus}}"{{implementation}}
                }
              ],
              "validationRules": [ { "id": "dotnet-test", "description": "Run dotnet test." } ]
            }
            """);
    }
}
