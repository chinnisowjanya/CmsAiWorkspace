using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using EodbFactory.Domain;
using EodbFactory.DomainPacks;
using EodbFactory.Knowledge;
using EodbFactory.Orchestration;
using EodbFactory.TechnologyPacks;
using EodbFactory.Validation;
using Xunit;

namespace EodbFactory.Tests;

public class UniversalGenerationUnitTests
{
    [Fact]
    public void Planner_omits_investor_sql_for_non_eodb_domains()
    {
        var planner = new ArchitecturePlanner(
            TechnologyPackLoader.LoadDirectory(Path.Combine(FactoryRoot(), "technology-packs"), FactoryRoot()),
            DomainPackLoader.LoadDirectory(Path.Combine(FactoryRoot(), "domains"), FactoryRoot(),
                ModuleCatalog.Load(Path.Combine(FactoryRoot(), "knowledge-base", "eodb-module-catalog.json"))),
            new TechnologyCompatibilityService(
                DomainPackLoader.LoadDirectory(Path.Combine(FactoryRoot(), "domains"), FactoryRoot(),
                    ModuleCatalog.Load(Path.Combine(FactoryRoot(), "knowledge-base", "eodb-module-catalog.json"))),
                TechnologyPackLoader.LoadDirectory(Path.Combine(FactoryRoot(), "technology-packs"), FactoryRoot())));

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
                new RequirementRecord
                {
                    RequirementKey = "REQ-1",
                    Text = "The clinic shall register patients before appointments.",
                    StatementStatus = StatementStatus.Explicit,
                    UniversalKind = UniversalKind.Functional
                }
            ]
        });

        Assert.Equal("healthcare", blueprint.DomainId);
        Assert.True(string.IsNullOrWhiteSpace(blueprint.Sql));
        Assert.DoesNotContain("investor_application", blueprint.Sql, StringComparison.OrdinalIgnoreCase);
        Assert.Contains(blueprint.NotGenerated, item => item.Equals("modular-monolith-scaffold", StringComparison.OrdinalIgnoreCase) ||
                                                        item.Equals("investor-application", StringComparison.OrdinalIgnoreCase));
        Assert.True(blueprint.Ready);
        Assert.DoesNotContain(blueprint.Decisions, item => item.Title.Contains("Investor-application", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Validation_reporter_emits_eleven_honest_statuses()
    {
        var reporter = new ValidationReporter();
        var report = await reporter.EvaluateAsync(new ValidationEvaluationRequest
        {
            ProjectId = Guid.NewGuid(),
            RunId = Guid.NewGuid(),
            Architecture = new ArchitectureBlueprint
            {
                DomainId = "healthcare",
                Ready = true,
                Approved = true,
                Assumptions = ["Scaffold is not implemented."],
                SliceId = "modular-monolith-scaffold",
                NotGenerated = ["modular-monolith-scaffold"]
            },
            Requirements =
            [
                new RequirementRecord
                {
                    RequirementKey = "REQ-1",
                    Text = "Patients register.",
                    StatementStatus = StatementStatus.Explicit,
                    UniversalKind = UniversalKind.Functional
                }
            ],
            SolutionWasGenerated = false,
            RunUnitTests = false
        }, CancellationToken.None);

        Assert.Equal(11, report.Stages.Count);
        Assert.Equal(ValidationStages.Names, report.Stages.Select(stage => stage.StageName).ToArray());
        Assert.All(report.Stages, stage =>
            Assert.Contains(stage.Status, new[]
            {
                ValidationStageStatus.Passed,
                ValidationStageStatus.Failed,
                ValidationStageStatus.Skipped,
                ValidationStageStatus.Unimplemented
            }));
        Assert.Contains(report.Stages, stage => stage.StageName == "code-quality" &&
            (stage.Status == ValidationStageStatus.Skipped || stage.Status == ValidationStageStatus.Unimplemented));
        Assert.Contains(report.Stages, stage => stage.StageName == "generated-artifact-validation" && stage.Status == ValidationStageStatus.Unimplemented);
        Assert.DoesNotContain(report.Stages, stage => stage.Detail.Contains("production-ready", StringComparison.OrdinalIgnoreCase));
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
public class UniversalGenerationApiTests
{
    private readonly FactoryWebApp _app;

    public UniversalGenerationApiTests(FactoryWebApp app) => _app = app;

    [Fact]
    public async Task Universal_workflow_architecture_approval_does_not_write_files_write_approval_does()
    {
        var client = _app.CreateClient();
        var project = await client.PostAsJsonAsync("/api/projects", new { name = "Universal Pilot", stateCode = "UNI", stateName = "Universal State" });
        project.EnsureSuccessStatusCode();
        var projectId = (await project.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        using var form = new MultipartFormDataContent();
        form.Add(new StreamContent(new MemoryStream(Encoding.UTF8.GetBytes("""
            FR-1. The investor shall register with name, email and mobile before applying.
            FR-2. Department-wise approval routing is required.
            """))), "file", "srs.md");
        (await client.PostAsync($"/api/projects/{projectId}/documents", form)).EnsureSuccessStatusCode();

        var started = await client.PostAsync($"/api/orchestration/projects/{projectId}/runs?workflow=universal-document-to-project", null);
        var startedText = await started.Content.ReadAsStringAsync();
        Assert.True(started.IsSuccessStatusCode, startedText);
        using var startedJson = JsonDocument.Parse(startedText);
        Assert.Equal("WaitingForApproval", startedJson.RootElement.GetProperty("run").GetProperty("state").GetString());

        var discovery = startedJson.RootElement.GetProperty("tasks").EnumerateArray()
            .Single(task => task.GetProperty("agentId").GetString() == "domain-discovery");
        Assert.Equal("WaitingForApproval", discovery.GetProperty("state").GetString());
        var afterDomain = await ApproveAsync(client, discovery.GetProperty("id").GetGuid(), "Reviewer", "confirm eodb");
        Assert.Equal("WaitingForApproval", afterDomain.GetProperty("run").GetProperty("state").GetString());
        Assert.False(Directory.Exists(Path.Combine(_app.GeneratedPath, "UNI-EODB")));

        var analyst = afterDomain.GetProperty("tasks").EnumerateArray()
            .Single(task => task.GetProperty("agentId").GetString() == "business-analyst");
        Assert.Equal("WaitingForApproval", analyst.GetProperty("state").GetString());
        var afterRequirements = await ApproveAsync(client, analyst.GetProperty("id").GetGuid(), "Reviewer", "requirements ok");
        Assert.False(Directory.Exists(Path.Combine(_app.GeneratedPath, "UNI-EODB")));

        var architect = afterRequirements.GetProperty("tasks").EnumerateArray()
            .Single(task => task.GetProperty("agentId").GetString() == "solution-architect");
        Assert.Equal("WaitingForApproval", architect.GetProperty("state").GetString());
        using (var architectOutput = JsonDocument.Parse(architect.GetProperty("outputJson").GetString() ?? "{}"))
        {
            Assert.False(architectOutput.RootElement.GetProperty("filesWritten").GetBoolean());
            Assert.Equal("ArchitectureBlueprint", architectOutput.RootElement.GetProperty("blueprint").GetProperty("kind").GetString());
        }

        var afterArchitecture = await ApproveAsync(client, architect.GetProperty("id").GetGuid(), "Reviewer", "architecture ok");
        Assert.False(Directory.Exists(Path.Combine(_app.GeneratedPath, "UNI-EODB")));
        Assert.Equal("WaitingForApproval", afterArchitecture.GetProperty("run").GetProperty("state").GetString());

        var writeGate = afterArchitecture.GetProperty("tasks").EnumerateArray()
            .Single(task => task.GetProperty("agentId").GetString() == "platform.generation-approval");
        Assert.Equal("WaitingForApproval", writeGate.GetProperty("state").GetString());
        var afterWrite = await ApproveAsync(client, writeGate.GetProperty("id").GetGuid(), "Reviewer", "write ok");
        Assert.True(Directory.Exists(Path.Combine(_app.GeneratedPath, "UNI-EODB")));

        var acceptance = afterWrite.GetProperty("tasks").EnumerateArray()
            .Single(task => task.GetProperty("agentId").GetString() == "platform.acceptance");
        Assert.Equal("WaitingForApproval", acceptance.GetProperty("state").GetString());
        var validation = await client.GetFromJsonAsync<JsonElement>($"/api/projects/{projectId}/validation");
        Assert.Equal(11, validation.GetProperty("stageCount").GetInt32());
        Assert.False(validation.GetProperty("productionReady").GetBoolean());
        Assert.All(validation.GetProperty("stages").EnumerateArray(), stage =>
            Assert.Contains(stage.GetProperty("status").GetString(), new[] { "Passed", "Failed", "Skipped", "Unimplemented" }));

        var completed = await ApproveAsync(client, acceptance.GetProperty("id").GetGuid(), "Reviewer", "acknowledge skipped and unimplemented stages");
        Assert.Equal("Completed", completed.GetProperty("run").GetProperty("state").GetString());
        Assert.True(File.Exists(Path.Combine(_app.GeneratedPath, "UNI-EODB", "README.md")));
        var readme = await File.ReadAllTextAsync(Path.Combine(_app.GeneratedPath, "UNI-EODB", "README.md"));
        Assert.DoesNotContain("production-ready", readme, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("does not reference TG-iPASS", readme);
    }

    [Fact]
    public async Task Universal_workflow_stops_before_write_when_write_gate_is_not_approved()
    {
        var client = _app.CreateClient();
        var project = await client.PostAsJsonAsync("/api/projects", new { name = "No Write", stateCode = "NOW", stateName = "No Write State" });
        project.EnsureSuccessStatusCode();
        var projectId = (await project.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        using var form = new MultipartFormDataContent();
        form.Add(new StreamContent(new MemoryStream(Encoding.UTF8.GetBytes(
            "FR-1. The investor shall register with name, email and mobile before applying."))), "file", "srs.md");
        (await client.PostAsync($"/api/projects/{projectId}/documents", form)).EnsureSuccessStatusCode();

        var started = await client.PostAsync($"/api/orchestration/projects/{projectId}/runs?workflow=universal-document-to-project", null);
        started.EnsureSuccessStatusCode();
        using var startedJson = JsonDocument.Parse(await started.Content.ReadAsStringAsync());
        var discovery = startedJson.RootElement.GetProperty("tasks").EnumerateArray()
            .Single(task => task.GetProperty("agentId").GetString() == "domain-discovery");
        var afterDomain = await ApproveAsync(client, discovery.GetProperty("id").GetGuid(), "Reviewer", null);
        var analyst = afterDomain.GetProperty("tasks").EnumerateArray()
            .Single(task => task.GetProperty("agentId").GetString() == "business-analyst");
        var afterRequirements = await ApproveAsync(client, analyst.GetProperty("id").GetGuid(), "Reviewer", null);
        var architect = afterRequirements.GetProperty("tasks").EnumerateArray()
            .Single(task => task.GetProperty("agentId").GetString() == "solution-architect");
        var afterArchitecture = await ApproveAsync(client, architect.GetProperty("id").GetGuid(), "Reviewer", null);
        var writeGate = afterArchitecture.GetProperty("tasks").EnumerateArray()
            .Single(task => task.GetProperty("agentId").GetString() == "platform.generation-approval");
        Assert.Equal("WaitingForApproval", writeGate.GetProperty("state").GetString());
        Assert.False(Directory.Exists(Path.Combine(_app.GeneratedPath, "NOW-EODB")));
        Assert.Null(afterArchitecture.GetProperty("run").GetProperty("outputPath").ValueKind == JsonValueKind.Null
            ? null
            : afterArchitecture.GetProperty("run").GetProperty("outputPath").GetString());
    }

    private static async Task<JsonElement> ApproveAsync(HttpClient client, Guid taskId, string approver, string? comment)
    {
        var response = await client.PostAsJsonAsync($"/api/orchestration/tasks/{taskId}/approve", new { approver, comment });
        var text = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, text);
        return JsonDocument.Parse(text).RootElement.Clone();
    }
}
