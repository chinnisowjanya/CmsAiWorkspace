using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using EodbFactory.AiEngineering;
using EodbFactory.Context;
using EodbFactory.Domain;
using Xunit;

namespace EodbFactory.Tests;

public class Phase10AiEngineeringUnitTests
{
    [Fact]
    public void ScenarioA_agent_contracts_accept_valid_and_reject_malformed()
    {
        var validator = new AgentContractValidator();
        var contract = ValidContract();
        validator.EnsureValid(contract);
        var ok = new AgentTaskResult
        {
            TaskId = contract.TaskId,
            AgentId = contract.AgentId,
            ResultStatus = EngineeringTaskStatus.Succeeded,
            ValidationState = "schema-validated"
        };
        validator.EnsureValidResult(contract, ok);

        Assert.Throws<InvalidOperationException>(() => validator.EnsureValid(new AgentTaskContract()));
        Assert.Throws<InvalidOperationException>(() => validator.EnsureValidResult(contract, new AgentTaskResult
        {
            TaskId = Guid.NewGuid(),
            AgentId = contract.AgentId,
            ResultStatus = EngineeringTaskStatus.Succeeded,
            ValidationState = "schema-validated"
        }));
        Assert.Throws<InvalidOperationException>(() => validator.EnsureValidResult(contract, new AgentTaskResult
        {
            TaskId = contract.TaskId,
            AgentId = "wrong-agent",
            ResultStatus = EngineeringTaskStatus.Succeeded,
            ValidationState = "schema-validated"
        }));
    }

    [Fact]
    public async Task Scenario1_and_2_and_3_collaboration_dependencies_and_invalid_output()
    {
        var service = new EngineeringCollaborationService(
            new AgentContractValidator(),
            new GenerationPlanBuilder(),
            new AiEngineeringOptions());

        var requirements = new List<RequirementRecord>
        {
            new()
            {
                RequirementKey = "REQ-1",
                Text = "Entity Account shall have Balance",
                StatementStatus = StatementStatus.Explicit,
                UniversalKind = UniversalKind.Data
            }
        };
        var architecture = ApprovedArchitecture();

        var success = await service.ExecuteAsync(new EngineeringCollaborationRequest
        {
            ProjectId = Guid.NewGuid(),
            WorkflowId = Guid.NewGuid(),
            ConfirmedDomainId = "banking",
            ConfirmedDomainVersion = "1.0.0",
            TechnologyId = "dotnet",
            TechnologyVersion = "1.0.0",
            Architecture = architecture,
            Requirements = requirements,
            ArchitectureApproved = true
        }, CancellationToken.None);
        Assert.Equal(EngineeringTaskStatus.Succeeded, success.Status);
        Assert.NotNull(success.Plan);
        Assert.Contains(success.TaskResults, item => item.AgentId == "business-analyst");
        Assert.Contains(success.Warnings, item => item.Contains("human", StringComparison.OrdinalIgnoreCase));

        var invalid = await service.ExecuteAsync(new EngineeringCollaborationRequest
        {
            ProjectId = Guid.NewGuid(),
            WorkflowId = Guid.NewGuid(),
            Architecture = architecture,
            Requirements = requirements,
            ArchitectureApproved = true,
            InjectInvalidOutput = true,
            InvalidAgentId = "solution-architect"
        }, CancellationToken.None);
        Assert.Equal(EngineeringTaskStatus.Failed, invalid.Status);
        Assert.Contains(invalid.TaskResults, item => item.ResultStatus == EngineeringTaskStatus.Rejected);
        Assert.Contains(invalid.BlockedTasks, item => item is "data-design" or "api-design" or "generation-plan");

        var failedArch = await service.ExecuteAsync(new EngineeringCollaborationRequest
        {
            ProjectId = Guid.NewGuid(),
            WorkflowId = Guid.NewGuid(),
            Architecture = architecture,
            Requirements = requirements,
            ArchitectureApproved = true,
            FailArchitecture = true
        }, CancellationToken.None);
        Assert.Equal(EngineeringTaskStatus.Failed, failedArch.Status);
        Assert.Contains(failedArch.BlockedTasks, item => item == "data-design");
        Assert.DoesNotContain(failedArch.TaskResults, item =>
            item.AgentId == "backend-developer" && item.ResultStatus == EngineeringTaskStatus.Succeeded);
    }

    [Fact]
    public void ScenarioD_generation_plan_requires_approval_and_rejects_unsupported_paths()
    {
        var builder = new GenerationPlanBuilder();
        var architecture = ApprovedArchitecture();
        architecture.Modules = ["Account"];
        var plan = builder.Build(new GenerationPlanRequest
        {
            ProjectId = Guid.NewGuid(),
            WorkflowId = Guid.NewGuid(),
            Architecture = architecture,
            ArchitectureApproved = true,
            Requirements =
            [
                new RequirementRecord
                {
                    RequirementKey = "REQ-1",
                    Text = "Entity Account shall have Balance",
                    StatementStatus = StatementStatus.Explicit,
                    UniversalKind = UniversalKind.Data
                }
            ]
        });
        Assert.False(plan.Approved);
        Assert.Contains(plan.Components, item => item.RequirementReferences.Contains("REQ-1"));
        Assert.Throws<InvalidOperationException>(() => builder.Build(new GenerationPlanRequest
        {
            ProjectId = Guid.NewGuid(),
            WorkflowId = Guid.NewGuid(),
            Architecture = architecture,
            ArchitectureApproved = false
        }));
    }

    [Fact]
    public void Scenario4_code_review_is_read_only_and_records_findings()
    {
        var root = Path.Combine(Path.GetTempPath(), "phase10-review-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            File.WriteAllText(Path.Combine(root, "Program.cs"), "Console.WriteLine(\"ok\");");
            File.WriteAllText(Path.Combine(root, "Bad.csproj"), "<PackageReference Include=\"MongoDB.Driver\" />");
            var report = new CodeReviewService().Review(new CodeReviewRequest
            {
                ProjectId = Guid.NewGuid(),
                RunId = Guid.NewGuid(),
                CorrelationId = "c1",
                OutputPath = root,
                Architecture = ApprovedArchitecture(),
                Requirements = []
            });
            Assert.False(report.FilesModified);
            Assert.False(report.SelfApprovedCorrection);
            Assert.Contains(report.Findings, item => item.Category == "unsupported-technology");
            Assert.Equal("Console.WriteLine(\"ok\");", File.ReadAllText(Path.Combine(root, "Program.cs")));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public void Scenario5_and_6_and_7_self_correction_boundaries()
    {
        var factoryRoot = Path.Combine(Path.GetTempPath(), "phase10-gen-" + Guid.NewGuid().ToString("N"));
        var projectRoot = Path.Combine(factoryRoot, "FIX");
        Directory.CreateDirectory(projectRoot);
        File.WriteAllText(Path.Combine(projectRoot, "readme.txt"), "before");
        try
        {
            var engine = new SelfCorrectionEngine();
            var applied = engine.Apply(new SelfCorrectionRequest
            {
                ProjectId = Guid.NewGuid(),
                RunId = Guid.NewGuid(),
                CorrelationId = "fix",
                GeneratedProjectRoot = projectRoot,
                FactoryGeneratedRoot = factoryRoot,
                PriorAttempts = 0,
                Proposal = new CorrectionProposal
                {
                    ProposalId = Guid.NewGuid(),
                    FailureEvidence = "CS1002: ; expected",
                    FailureSource = "build",
                    Authorized = true,
                    FilePatches = { ["readme.txt"] = "after" },
                    Description = "Insert missing semicolon analogue."
                },
                Rebuild = false
            });
            Assert.Equal(CorrectionOutcome.Applied, applied.Outcome);
            Assert.Equal("after", File.ReadAllText(Path.Combine(projectRoot, "readme.txt")));

            var limit = engine.Apply(new SelfCorrectionRequest
            {
                ProjectId = Guid.NewGuid(),
                RunId = Guid.NewGuid(),
                CorrelationId = "limit",
                GeneratedProjectRoot = projectRoot,
                FactoryGeneratedRoot = factoryRoot,
                PriorAttempts = 2,
                Limits = new CorrectionLimits { MaxAttemptsPerGeneration = 2 },
                Proposal = new CorrectionProposal
                {
                    ProposalId = Guid.NewGuid(),
                    FailureEvidence = "still failing",
                    Authorized = true,
                    FilePatches = { ["readme.txt"] = "again" }
                },
                Rebuild = false
            });
            Assert.Equal(CorrectionOutcome.LimitReached, limit.Outcome);

            var escape = engine.Apply(new SelfCorrectionRequest
            {
                ProjectId = Guid.NewGuid(),
                RunId = Guid.NewGuid(),
                CorrelationId = "escape",
                GeneratedProjectRoot = projectRoot,
                FactoryGeneratedRoot = factoryRoot,
                Proposal = new CorrectionProposal
                {
                    ProposalId = Guid.NewGuid(),
                    FailureEvidence = "error",
                    Authorized = true,
                    FilePatches = { ["../outside.txt"] = "nope" }
                },
                Rebuild = false
            });
            Assert.Equal(CorrectionOutcome.Rejected, escape.Outcome);

            var removeTests = engine.Apply(new SelfCorrectionRequest
            {
                ProjectId = Guid.NewGuid(),
                RunId = Guid.NewGuid(),
                CorrelationId = "tests",
                GeneratedProjectRoot = projectRoot,
                FactoryGeneratedRoot = factoryRoot,
                Proposal = new CorrectionProposal
                {
                    ProposalId = Guid.NewGuid(),
                    FailureEvidence = "test failed",
                    Authorized = true,
                    RemovesTests = true,
                    FilePatches = { ["readme.txt"] = "x" }
                },
                Rebuild = false
            });
            Assert.Equal(CorrectionOutcome.Rejected, removeTests.Outcome);
        }
        finally
        {
            Directory.Delete(factoryRoot, true);
        }
    }

    [Fact]
    public void Scenario10_model_router_reports_mock_limitation()
    {
        var router = new ModelRouter("Mock");
        var decision = router.Route("code-review", "security-review", 1000, true);
        Assert.False(decision.RoutingImplemented);
        Assert.Contains(decision.Limitations, item => item.Contains("Mock", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Context_isolation_matrix_for_specialists()
    {
        Assert.DoesNotContain(KnowledgeClass.Implementation, AgentKnowledgeAccess.ClassesFor("business-analyst"));
        Assert.Equal([KnowledgeClass.Domain], AgentKnowledgeAccess.ClassesFor("domain-intelligence"));
        Assert.Contains(KnowledgeClass.Technology, AgentKnowledgeAccess.ClassesFor("platform.code-review"));
        Assert.Empty(AgentKnowledgeAccess.ClassesFor("unknown-agent"));
    }

    private static AgentTaskContract ValidContract() => new()
    {
        TaskId = Guid.NewGuid(),
        WorkflowId = Guid.NewGuid(),
        ProjectId = Guid.NewGuid(),
        AgentId = "solution-architect",
        TaskType = "architecture",
        ExpectedOutputSchema = "{\"type\":\"object\"}",
        TokenBudget = 1000,
        TimeoutSeconds = 30,
        CorrelationId = "x"
    };

    private static ArchitectureBlueprint ApprovedArchitecture() => new()
    {
        DomainId = "banking",
        PackVersion = "1.0.0",
        TechnologyPackId = "dotnet",
        TechnologyPackVersion = "1.0.0",
        SliceId = "modular-monolith-scaffold",
        OutputSlug = "BN-SCAFFOLD",
        Ready = true,
        Approved = true,
        Modules = ["Account"],
        Endpoints = [new PlannedEndpoint { Method = "GET", Path = "/health", Purpose = "health" }],
        NotGenerated = ["modular-monolith-scaffold"]
    };
}

[Collection("factory")]
public class Phase10AiEngineeringApiTests
{
    private readonly FactoryWebApp _app;

    public Phase10AiEngineeringApiTests(FactoryWebApp app) => _app = app;

    [Fact]
    public async Task Scenario8_eodb_investor_pilot_unchanged()
    {
        var client = _app.CreateClient();
        var created = await client.PostAsJsonAsync("/api/projects", new { name = "Phase10 Pilot", stateCode = "T0", stateName = "Ten" });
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
        Assert.Contains("T0-EODB", output!, StringComparison.OrdinalIgnoreCase);
        Assert.False(File.Exists(Path.Combine(output!, "generation-manifest.json")));
    }

    [Fact]
    public async Task Scenario9_domain_isolation_and_routing_endpoint()
    {
        var client = _app.CreateClient();
        var routing = await client.GetFromJsonAsync<JsonElement>("/api/projects/" + Guid.NewGuid() + "/engineering/routing?taskType=architecture");
        Assert.False(routing.GetProperty("decision").GetProperty("routingImplemented").GetBoolean());

        var bankingId = await CreateAsync(client, "B10");
        await UploadAsync(client, bankingId, "Account opening and KYC verification are required before fund transfer.");
        var discovery = await PostDiscoveryAsync(client, bankingId);
        Assert.Equal("banking", discovery.GetProperty("detectedDomainId").GetString());
        await ConfirmAsync(client, bankingId, discovery.GetProperty("id").GetGuid(), "banking");

        var hits = await client.GetFromJsonAsync<List<JsonElement>>(
            "/api/knowledge/search?q=account%20opening&knowledgeClass=Domain&domainPackId=banking&domainPackVersion=1.0.0");
        Assert.Contains(hits!, hit => hit.GetProperty("domainPackId").GetString() == "banking");
        Assert.DoesNotContain(hits!, hit => hit.GetProperty("domainPackId").GetString() == "healthcare");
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

    private static async Task ConfirmAsync(HttpClient client, Guid projectId, Guid discoveryId, string domainId)
    {
        var response = await client.PostAsJsonAsync($"/api/projects/{projectId}/domain-discovery/{discoveryId}/confirm",
            new { domainId, actor = "Reviewer" });
        var text = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, text);
    }
}
