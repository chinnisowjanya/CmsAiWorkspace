using System.Diagnostics;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using EodbFactory.Domain;
using EodbFactory.DomainPacks;
using EodbFactory.Generation;
using EodbFactory.Knowledge;
using EodbFactory.Orchestration;
using EodbFactory.TechnologyPacks;
using EodbFactory.Validation;
using Xunit;

namespace EodbFactory.Tests;

public class ScaffoldGenerationUnitTests
{
    [Fact]
    public async Task ScenarioA_generic_scaffold_builds_and_tests_pass()
    {
        var root = NewDirectory();
        try
        {
            var (admission, generator, domains, technologies) = CreateScaffoldStack();
            var request = ValidScaffoldRequest(root, "SCENARIO-A");
            var result = await generator.GenerateAsync(request, CancellationToken.None);

            Assert.Equal(ScaffoldGenerationStatus.Succeeded, result.Status);
            Assert.True(result.FilesWritten);
            Assert.True(Directory.Exists(result.OutputPath));
            Assert.Contains(result.Traceability, item => item.ComponentKind == "entity" && item.ComponentName == "Patient");
            Assert.True(File.Exists(Path.Combine(result.OutputPath!, "generation-manifest.json")));

            var solution = Directory.GetFiles(result.OutputPath!, "*.sln").Single();
            Assert.Equal(0, await DotNetTestAsync(solution, result.OutputPath!));

            var report = await new ValidationReporter().EvaluateAsync(new ValidationEvaluationRequest
            {
                ProjectId = request.FactoryProjectId,
                RunId = Guid.NewGuid(),
                OutputPath = result.OutputPath,
                GeneratedRoot = root,
                Architecture = request.Blueprint,
                Requirements = request.Requirements,
                SolutionWasGenerated = true,
                RunUnitTests = true
            }, CancellationToken.None);
            Assert.Equal(11, report.Stages.Count);
            var unit = Assert.Single(report.Stages, stage => stage.StageName == "unit-tests");
            Assert.True(unit.Status == ValidationStageStatus.Passed, unit.Detail);
            var artifact = Assert.Single(report.Stages, stage => stage.StageName == "generated-artifact-validation");
            Assert.True(artifact.Status == ValidationStageStatus.Passed, artifact.Detail);
            _ = admission;
            _ = domains;
            _ = technologies;
        }
        finally
        {
            TryDelete(root);
        }
    }

    [Fact]
    public async Task ScenarioC_unsupported_healthcare_does_not_use_investor_or_scaffold()
    {
        var planner = CreatePlanner(productionDomainsOnly: true);
        var blueprint = planner.Plan(new ArchitecturePlanningRequest
        {
            ProjectId = Guid.NewGuid(),
            JurisdictionCode = "HC",
            DisplayName = "Health Clinic",
            DomainConfirmed = true,
            ConfirmedDomainId = "healthcare",
            ConfirmedPackVersion = "1.0.0",
            Requirements =
            [
                Explicit("REQ-1", "Entity Patient shall have Name, Age")
            ]
        });

        Assert.Equal("healthcare", blueprint.DomainId);
        Assert.True(string.IsNullOrWhiteSpace(blueprint.Sql));
        Assert.Contains(blueprint.NotGenerated, item => item.Equals("modular-monolith-scaffold", StringComparison.OrdinalIgnoreCase) ||
                                                        item.Equals("investor-application", StringComparison.OrdinalIgnoreCase));
        Assert.True(blueprint.Ready);

        blueprint.Approved = true;
        blueprint.WriteApproved = true;
        var (_, generator, _, _) = CreateScaffoldStack(includeFixture: false);
        var result = await generator.GenerateAsync(new ScaffoldGenerationRequest
        {
            FactoryProjectId = Guid.NewGuid(),
            DomainPackId = "healthcare",
            DomainPackVersion = "1.0.0",
            DomainConfirmed = true,
            TechnologyPackId = "dotnet",
            TechnologyPackVersion = "1.0.0",
            Blueprint = blueprint,
            Requirements = [Explicit("REQ-1", "Entity Patient shall have Name")],
            ArchitectureApproved = true,
            WriteApproved = true,
            DestinationRoot = Path.GetTempPath(),
            OutputSlug = "HC-SHOULD-NOT-EXIST"
        }, CancellationToken.None);

        Assert.Equal(ScaffoldGenerationStatus.Blocked, result.Status);
        Assert.False(result.FilesWritten);
        Assert.Null(result.OutputPath);
        Assert.Contains(result.AdmissionFailures, item => item.Contains("modular-monolith-scaffold", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task ScenarioD_unconfirmed_domain_blocks_generation()
    {
        var root = NewDirectory();
        try
        {
            var (_, generator, _, _) = CreateScaffoldStack();
            var request = ValidScaffoldRequest(root, "SCENARIO-D");
            request = Clone(request, domainConfirmed: false);
            var result = await generator.GenerateAsync(request, CancellationToken.None);
            Assert.Equal(ScaffoldGenerationStatus.Blocked, result.Status);
            Assert.False(result.FilesWritten);
            Assert.Contains(result.AdmissionFailures, item => item.Contains("confirmation", StringComparison.OrdinalIgnoreCase));
            Assert.False(Directory.Exists(Path.Combine(root, "SCENARIO-D")));
        }
        finally
        {
            TryDelete(root);
        }
    }

    [Fact]
    public async Task ScenarioE_architecture_without_write_approval_writes_nothing()
    {
        var root = NewDirectory();
        try
        {
            var (_, generator, _, _) = CreateScaffoldStack();
            var request = ValidScaffoldRequest(root, "SCENARIO-E");
            request = Clone(request, writeApproved: false);
            var result = await generator.GenerateAsync(request, CancellationToken.None);
            Assert.Equal(ScaffoldGenerationStatus.Blocked, result.Status);
            Assert.False(result.FilesWritten);
            Assert.Contains(result.AdmissionFailures, item => item.Contains("Write approval", StringComparison.OrdinalIgnoreCase));
            Assert.False(Directory.Exists(Path.Combine(root, "SCENARIO-E")));
        }
        finally
        {
            TryDelete(root);
        }
    }

    [Fact]
    public async Task ScenarioF_write_approval_with_unsupported_capability_is_rejected()
    {
        var root = NewDirectory();
        try
        {
            var (_, generator, _, _) = CreateScaffoldStack();
            var request = ValidScaffoldRequest(root, "SCENARIO-F");
            request = Clone(request, capabilityId: "authentication-authorization");
            var result = await generator.GenerateAsync(request, CancellationToken.None);
            Assert.Equal(ScaffoldGenerationStatus.Unsupported, result.Status);
            Assert.False(result.FilesWritten);
            Assert.Contains(result.AdmissionFailures, item => item.Contains("not implemented", StringComparison.OrdinalIgnoreCase));
        }
        finally
        {
            TryDelete(root);
        }
    }

    [Fact]
    public async Task ScenarioG_suggested_inferred_unresolved_are_excluded()
    {
        var root = NewDirectory();
        try
        {
            var (_, generator, _, _) = CreateScaffoldStack();
            var request = ValidScaffoldRequest(root, "SCENARIO-G");
            var requirements = new List<RequirementRecord>
            {
                Explicit("REQ-1", "Entity Patient shall have Name, Age"),
                new()
                {
                    RequirementKey = "REQ-S",
                    Text = "Entity Invoice shall have Amount",
                    StatementStatus = StatementStatus.Suggested,
                    UniversalKind = UniversalKind.Functional
                },
                new()
                {
                    RequirementKey = "REQ-I",
                    Text = "Entity Ward shall have Code",
                    StatementStatus = StatementStatus.Inferred,
                    UniversalKind = UniversalKind.Functional
                },
                new()
                {
                    RequirementKey = "REQ-U",
                    Text = "Entity Mystery shall have Value",
                    StatementStatus = StatementStatus.Unresolved,
                    UniversalKind = UniversalKind.Functional
                }
            };
            request = Clone(request, requirements: requirements);
            var result = await generator.GenerateAsync(request, CancellationToken.None);
            Assert.Equal(ScaffoldGenerationStatus.Succeeded, result.Status);
            Assert.DoesNotContain(result.GeneratedComponents, item => item.Contains("Invoice", StringComparison.OrdinalIgnoreCase));
            Assert.DoesNotContain(result.GeneratedComponents, item => item.Contains("Ward", StringComparison.OrdinalIgnoreCase));
            Assert.DoesNotContain(result.GeneratedComponents, item => item.Contains("Mystery", StringComparison.OrdinalIgnoreCase));
            Assert.Contains(result.Traceability, item => item.RequirementKey == "REQ-S" && item.GenerationStatus == "Excluded");
            Assert.Contains(result.Traceability, item => item.RequirementKey == "REQ-I" && item.GenerationStatus == "Excluded");
            Assert.Contains(result.Traceability, item => item.RequirementKey == "REQ-U" && item.ExclusionReason!.Contains("Unresolved", StringComparison.OrdinalIgnoreCase));
        }
        finally
        {
            TryDelete(root);
        }
    }

    [Fact]
    public async Task ScenarioH_conflicting_requirements_remain_visible()
    {
        var root = NewDirectory();
        try
        {
            var (_, generator, _, _) = CreateScaffoldStack();
            var request = ValidScaffoldRequest(root, "SCENARIO-H");
            request = Clone(request, requirements:
            [
                Explicit("REQ-1", "Entity Patient shall have Name"),
                Explicit("REQ-2", "The system shall allow anonymous patient records"),
                Explicit("REQ-3", "The system must not allow anonymous patient records")
            ]);
            var result = await generator.GenerateAsync(request, CancellationToken.None);
            Assert.True(result.Conflicts.Count > 0);
            Assert.Contains(result.Warnings, item => item.Contains("Conflicting", StringComparison.OrdinalIgnoreCase));
            Assert.Equal(ScaffoldGenerationStatus.Succeeded, result.Status);
        }
        finally
        {
            TryDelete(root);
        }
    }

    [Fact]
    public async Task ScenarioI_invalid_destinations_are_rejected()
    {
        var root = NewDirectory();
        try
        {
            var (_, generator, _, _) = CreateScaffoldStack();
            var traversal = Clone(ValidScaffoldRequest(root, "ok"), outputSlug: "..\\escape");
            var absolute = Clone(ValidScaffoldRequest(root, "ok"), outputSlug: Path.Combine(Path.GetTempPath(), "abs"));
            var existing = ValidScaffoldRequest(root, "EXISTING");
            Directory.CreateDirectory(Path.Combine(root, "EXISTING"));

            foreach (var request in new[] { traversal, absolute, existing })
            {
                var result = await generator.GenerateAsync(request, CancellationToken.None);
                Assert.Equal(ScaffoldGenerationStatus.Blocked, result.Status);
                Assert.False(result.FilesWritten);
            }
        }
        finally
        {
            TryDelete(root);
        }
    }

    [Fact]
    public async Task ScenarioJ_partial_failure_preserves_sibling_projects()
    {
        var root = NewDirectory();
        try
        {
            var sibling = Path.Combine(root, "SIBLING-KEEP");
            Directory.CreateDirectory(sibling);
            await File.WriteAllTextAsync(Path.Combine(sibling, "keep.txt"), "keep");

            var (_, generator, _, _) = CreateScaffoldStack();
            var request = ValidScaffoldRequest(root, "SCENARIO-J");
            request = Clone(request, requirements: [Explicit("REQ-1", "The system shall be delightful without a structured entity.")]);
            var result = await generator.GenerateAsync(request, CancellationToken.None);
            Assert.Equal(ScaffoldGenerationStatus.Failed, result.Status);
            Assert.False(result.FilesWritten);
            Assert.True(File.Exists(Path.Combine(sibling, "keep.txt")));
            Assert.False(Directory.Exists(Path.Combine(root, "SCENARIO-J")));
        }
        finally
        {
            TryDelete(root);
        }
    }

    [Fact]
    public void Eodb_pack_does_not_admit_generic_scaffold()
    {
        var root = NewDirectory();
        try
        {
            var (admission, _, _, _) = CreateScaffoldStack(includeFixture: true);
            var request = ValidScaffoldRequest(root, "EODB-SCAFFOLD");
            request = Clone(request, domainId: "eodb", domainVersion: "1.0.0");
            var domains = DomainPackLoader.LoadDirectory(
                Path.Combine(FactoryRoot(), "domains"),
                FactoryRoot(),
                ModuleCatalog.Load(Path.Combine(FactoryRoot(), "knowledge-base", "eodb-module-catalog.json")));
            var technologies = TechnologyPackLoader.LoadDirectory(Path.Combine(FactoryRoot(), "technology-packs"), FactoryRoot());
            var eodbAdmission = new ScaffoldGenerationAdmission(domains, technologies, new TechnologyCompatibilityService(domains, technologies));
            var result = eodbAdmission.Evaluate(request);
            Assert.Equal(ScaffoldGenerationStatus.Blocked, result.Status);
            Assert.Contains(result.AdmissionFailures, item => item.Contains("eodb", StringComparison.OrdinalIgnoreCase));
            _ = admission;
        }
        finally
        {
            TryDelete(root);
        }
    }

    private static ScaffoldGenerationRequest ValidScaffoldRequest(string root, string slug)
    {
        var blueprint = new ArchitectureBlueprint
        {
            Kind = ArchitectureBlueprint.DocumentKind,
            DomainId = "scaffold-fixture",
            PackVersion = "1.0.0",
            TechnologyPackId = "dotnet",
            TechnologyPackVersion = "1.0.0",
            SliceId = DotNetScaffoldCapability.Id,
            ArchitecturePattern = "modular-monolith",
            Database = "sqlite",
            TargetFramework = "net10.0",
            OutputSlug = slug,
            Ready = true,
            Approved = true,
            WriteApproved = true,
            Endpoints =
            [
                new PlannedEndpoint { Method = "GET", Path = "/health", Purpose = "Health" },
                new PlannedEndpoint { Method = "POST", Path = "/api/patients", Purpose = "Create patient" }
            ]
        };

        return new ScaffoldGenerationRequest
        {
            FactoryProjectId = Guid.NewGuid(),
            DomainPackId = "scaffold-fixture",
            DomainPackVersion = "1.0.0",
            DomainConfirmed = true,
            TechnologyPackId = "dotnet",
            TechnologyPackVersion = "1.0.0",
            Blueprint = blueprint,
            Requirements =
            [
                Explicit("REQ-1", "Entity Patient shall have Name, Age", "srs.md", "line 1")
            ],
            CapabilityId = DotNetScaffoldCapability.Id,
            ArchitectureApproved = true,
            WriteApproved = true,
            DestinationRoot = root,
            OutputSlug = slug,
            CorrelationId = Guid.NewGuid()
        };
    }

    private static ScaffoldGenerationRequest Clone(
        ScaffoldGenerationRequest source,
        bool? domainConfirmed = null,
        bool? writeApproved = null,
        string? capabilityId = null,
        string? outputSlug = null,
        string? domainId = null,
        string? domainVersion = null,
        IReadOnlyList<RequirementRecord>? requirements = null)
    {
        var blueprint = new ArchitectureBlueprint
        {
            Kind = source.Blueprint.Kind,
            DomainId = domainId ?? source.Blueprint.DomainId,
            PackVersion = domainVersion ?? source.Blueprint.PackVersion,
            TechnologyPackId = source.Blueprint.TechnologyPackId,
            TechnologyPackVersion = source.Blueprint.TechnologyPackVersion,
            SliceId = capabilityId ?? source.Blueprint.SliceId,
            ArchitecturePattern = source.Blueprint.ArchitecturePattern,
            Database = source.Blueprint.Database,
            TargetFramework = source.Blueprint.TargetFramework,
            OutputSlug = outputSlug ?? source.Blueprint.OutputSlug,
            Ready = source.Blueprint.Ready,
            Approved = source.Blueprint.Approved,
            WriteApproved = writeApproved ?? source.Blueprint.WriteApproved,
            Endpoints = source.Blueprint.Endpoints.ToList()
        };

        return new ScaffoldGenerationRequest
        {
            FactoryProjectId = source.FactoryProjectId,
            DomainPackId = domainId ?? source.DomainPackId,
            DomainPackVersion = domainVersion ?? source.DomainPackVersion,
            DomainConfirmed = domainConfirmed ?? source.DomainConfirmed,
            TechnologyPackId = source.TechnologyPackId,
            TechnologyPackVersion = source.TechnologyPackVersion,
            Blueprint = blueprint,
            Requirements = requirements ?? source.Requirements,
            CapabilityId = capabilityId ?? source.CapabilityId,
            ArchitectureApproved = source.ArchitectureApproved,
            WriteApproved = writeApproved ?? source.WriteApproved,
            DestinationRoot = source.DestinationRoot,
            OutputSlug = outputSlug ?? source.OutputSlug,
            CorrelationId = source.CorrelationId
        };
    }

    private static RequirementRecord Explicit(string key, string text, string? document = null, string? locator = null) =>
        new()
        {
            RequirementKey = key,
            Text = text,
            StatementStatus = StatementStatus.Explicit,
            UniversalKind = UniversalKind.Functional,
            SourceDocument = document ?? "",
            SourceLocator = locator ?? ""
        };

    private static (IScaffoldGenerationAdmission Admission, IGenericApplicationScaffoldGenerator Generator, IDomainPackRegistry Domains, ITechnologyPackRegistry Technologies)
        CreateScaffoldStack(bool includeFixture = true)
    {
        var technologies = TechnologyPackLoader.LoadDirectory(Path.Combine(FactoryRoot(), "technology-packs"), FactoryRoot());
        var packs = new List<IDomainPack>();
        if (includeFixture)
        {
            packs.Add(new SyntheticScaffoldDomainPack());
        }

        var production = DomainPackLoader.LoadDirectory(
            Path.Combine(FactoryRoot(), "domains"),
            FactoryRoot(),
            ModuleCatalog.Load(Path.Combine(FactoryRoot(), "knowledge-base", "eodb-module-catalog.json")));
        foreach (var manifest in production.List())
        {
            packs.Add(production.Require(manifest.DomainId, manifest.Version));
        }

        IDomainPackRegistry domains = new DomainPackRegistry(packs);
        var compatibility = new TechnologyCompatibilityService(domains, technologies);
        var admission = new ScaffoldGenerationAdmission(domains, technologies, compatibility);
        return (admission, new GenericDotNetScaffoldGenerator(admission), domains, technologies);
    }

    private static ArchitecturePlanner CreatePlanner(bool productionDomainsOnly)
    {
        var technologies = TechnologyPackLoader.LoadDirectory(Path.Combine(FactoryRoot(), "technology-packs"), FactoryRoot());
        var domains = DomainPackLoader.LoadDirectory(
            Path.Combine(FactoryRoot(), "domains"),
            FactoryRoot(),
            ModuleCatalog.Load(Path.Combine(FactoryRoot(), "knowledge-base", "eodb-module-catalog.json")));
        if (!productionDomainsOnly)
        {
            domains = new DomainPackRegistry([domains.Require("eodb", "1.0.0"), new SyntheticScaffoldDomainPack()]);
        }

        return new ArchitecturePlanner(technologies, domains, new TechnologyCompatibilityService(domains, technologies));
    }

    private static async Task<int> DotNetTestAsync(string solution, string workingDirectory)
    {
        var start = new ProcessStartInfo
        {
            FileName = "dotnet",
            Arguments = $"test \"{solution}\" --nologo",
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = workingDirectory
        };
        using var process = Process.Start(start) ?? throw new InvalidOperationException("Failed to start dotnet test.");
        _ = await process.StandardOutput.ReadToEndAsync();
        _ = await process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync();
        return process.ExitCode;
    }

    private static string NewDirectory()
    {
        var path = Path.Combine(Path.GetTempPath(), "eodb-scaffold-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        return path;
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (Directory.Exists(path))
            {
                Directory.Delete(path, true);
            }
        }
        catch
        {
            // best effort cleanup
        }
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

    /// <summary>
    /// Synthetic fixture pack used only in tests. Not loaded from domains/ and not a production domain pack.
    /// </summary>
    private sealed class SyntheticScaffoldDomainPack : IDomainPack
    {
        public DomainPackManifest Manifest { get; } = new()
        {
            DomainId = "scaffold-fixture",
            Version = "1.0.0",
            Maturity = DomainPackMaturity.Draft,
            DisplayName = "Synthetic scaffold fixture",
            Description = "Test-only domain pack for Phase 8 generic scaffold acceptance. Not a production domain.",
            ModuleCatalogPath = "knowledge-base/eodb-module-catalog.json",
            Classifications = ["common-eodb", "state-specific", "department-specific", "new-functionality"],
            Slices =
            [
                new DomainSlice { Id = DotNetScaffoldCapability.Id, Status = DomainSliceStatus.Implemented }
            ],
            ForbiddenGeneratedNames = ["TG-iPASS", "Nivesh Mitra", "Meghalaya", "TTAP", "TG Industries"],
            ValidationRules =
            [
                new DomainPackValidationRule { Id = "fixture-only", Description = "Synthetic fixture must not be treated as a production pack." }
            ]
        };

        public IReadOnlyList<DomainModule> Modules => [];
        public IReadOnlyList<DomainKnowledgeSource> KnowledgeSources => [];
        public IReadOnlyList<DomainPackValidationRule> ValidationRules => Manifest.ValidationRules;
        public DomainClassification? Classify(string text, DomainModule? best = null) => null;
    }
}

[Collection("factory")]
public class ScaffoldGenerationApiTests
{
    private readonly FactoryWebApp _app;

    public ScaffoldGenerationApiTests(FactoryWebApp app) => _app = app;

    [Fact]
    public async Task ScenarioB_investor_pilot_still_uses_project_generator()
    {
        var client = _app.CreateClient();
        var created = await client.PostAsJsonAsync("/api/projects", new { name = "Phase8 Pilot", stateCode = "PH8", stateName = "Phase Eight" });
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
        Assert.True(Directory.Exists(output));
        Assert.True(File.Exists(Path.Combine(output!, "src", "Ph8.Api", "Program.cs")));
        Assert.False(File.Exists(Path.Combine(output!, "generation-manifest.json")));
        Assert.Contains("PH8-EODB", output!, StringComparison.OrdinalIgnoreCase);

        var solution = Directory.GetFiles(output!, "*.sln").Single();
        var start = new ProcessStartInfo
        {
            FileName = "dotnet",
            Arguments = $"test \"{solution}\" --nologo",
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = output!
        };
        using var process = Process.Start(start)!;
        _ = await process.StandardOutput.ReadToEndAsync();
        _ = await process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync();
        Assert.Equal(0, process.ExitCode);
    }
}
