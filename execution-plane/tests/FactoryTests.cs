using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using EodbFactory.DocumentIntelligence;
using EodbFactory.Domain;
using EodbFactory.Knowledge;
using EodbFactory.Orchestration;
using EodbFactory.SourceIntelligence;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace EodbFactory.Tests;

[CollectionDefinition("factory", DisableParallelization = true)]
public sealed class FactoryCollection : ICollectionFixture<FactoryWebApp>;

public sealed class FactoryWebApp : WebApplicationFactory<Program>
{
    public string DatabasePath { get; } = Path.Combine(Path.GetTempPath(), "eodb-" + Guid.NewGuid().ToString("N") + ".db");
    public string GeneratedPath { get; } = Path.Combine(Path.GetTempPath(), "eodb-gen-" + Guid.NewGuid().ToString("N"));

    public FactoryWebApp()
    {
        Environment.SetEnvironmentVariable("Factory__DatabasePath", DatabasePath);
        Environment.SetEnvironmentVariable("Factory__GeneratedProjectsPath", GeneratedPath);
        Environment.SetEnvironmentVariable("AI__Provider", "Mock");
    }

    protected override void ConfigureWebHost(Microsoft.AspNetCore.Hosting.IWebHostBuilder builder)
    {
        builder.UseSetting("environment", "Testing");
        builder.ConfigureAppConfiguration((_, config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Factory:DatabasePath"] = DatabasePath,
                ["Factory:GeneratedProjectsPath"] = GeneratedPath,
                ["AI:Provider"] = "Mock",
                ["ConnectionStrings:Factory"] = ""
            });
        });
    }
}

public class UnitTests
{
    [Fact]
    public void State_machine_rejects_a_skip_from_created_to_running()
    {
        Assert.False(TaskStateMachine.CanTransition(TaskState.Created, TaskState.Running));
        Assert.True(TaskStateMachine.CanTransition(TaskState.Running, TaskState.WaitingForApproval));
        Assert.True(TaskStateMachine.CanTransition(TaskState.WaitingForApproval, TaskState.Completed));
    }

    [Fact]
    public void Parser_reads_a_method_and_redacts_a_secret_line()
    {
        var parser = new CSharpSyntaxIndexer();
        var symbols = parser.Parse("""
            namespace Sample;
            public class Cfe
            {
                public void InsertCFEDepartmentApprovals()
                {
                    var password = "do-not-store";
                }
            }
            """, false);
        var method = Assert.Single(symbols, symbol => symbol.Name == "InsertCFEDepartmentApprovals");
        Assert.Equal("Method", method.Kind);
        Assert.Contains("[REDACTED]", method.Text);
        Assert.DoesNotContain("do-not-store", method.Text);
    }

    [Fact]
    public void Sql_scanner_reads_a_procedure_name()
    {
        var symbols = SqlObjectScanner.Parse("CREATE PROCEDURE USP_INSCFEDEPARTMENTAPPROVALS AS BEGIN SELECT 1; END");
        Assert.Equal("USP_INSCFEDEPARTMENTAPPROVALS", Assert.Single(symbols).Name);
    }

    [Fact]
    public void Extractor_keeps_normative_lines_and_marks_vague_text()
    {
        var extractor = new RequirementTextExtractor();
        var drafts = extractor.Extract(new ExtractedDocument
        {
            FileName = "sample.md",
            Segments = [new ExtractedSegment { Locator = "line 1", Text = """
                FR-1. The investor shall register with name, email and mobile before applying.
                FR-2. Fees should be reasonable etc.
                Intro
                """ }]
        });
        Assert.Contains(drafts, draft => draft.Text.Contains("investor shall register") && !draft.Ambiguous);
        Assert.Contains(drafts, draft => draft.Ambiguous && draft.Text.Contains("reasonable"));
    }

    [Fact]
    public void Catalogue_matches_department_approval_without_inventing_a_body()
    {
        var catalog = ModuleCatalog.Load(FindFactoryFile("knowledge-base/eodb-module-catalog.json"));
        var matches = catalog.Match("department-wise approval routing", 3);
        var match = Assert.Single(matches);
        Assert.Equal("approval-routing", match.Module.Key);
        Assert.Contains(match.Module.Sources, source => source.Symbol == "SaveDeptWiseWizardAsync");
        Assert.Contains(match.Module.Sources, source => source.Symbol == "InsertCFEDepartmentApprovals");
    }

    [Fact]
    public void Overlapping_ownership_is_not_batched_together()
    {
        var tasks = new[]
        {
            new OrchestrationTask { AgentId = "a", OwnershipPrefix = "generated-projects" },
            new OrchestrationTask { AgentId = "b", OwnershipPrefix = "generated-projects/tests" },
            new OrchestrationTask { AgentId = "c", OwnershipPrefix = "spec/api" }
        };
        var batch = TaskBatches.TakeCompatible(tasks);
        Assert.Equal(2, batch.Count);
        Assert.Contains(batch, task => task.AgentId == "a");
        Assert.Contains(batch, task => task.AgentId == "c");
    }

    [Fact]
    public void Path_guard_rejects_escape()
    {
        var root = Path.GetTempPath();
        Assert.Throws<InvalidOperationException>(() => PathGuard.EnsureInside(root, Path.Combine(root, "..", "outside.txt")));
    }

    private static string FindFactoryFile(string relative)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, relative);
            if (File.Exists(candidate))
            {
                return candidate;
            }

            dir = dir.Parent;
        }

        throw new FileNotFoundException(relative);
    }
}

[Collection("factory")]
public class ApiTests
{
    private readonly FactoryWebApp _app;

    public ApiTests(FactoryWebApp app) => _app = app;

    [Fact]
    public async Task Health_lists_the_agent_catalog_and_search_returns_catalogue_provenance()
    {
        var client = _app.CreateClient();
        var health = await client.GetAsync("/health");
        health.EnsureSuccessStatusCode();
        var agents = await client.GetFromJsonAsync<List<JsonElement>>("/api/agents");
        Assert.Equal(15, agents!.Count);
        var hits = await client.GetFromJsonAsync<List<JsonElement>>("/api/knowledge/search?q=department-wise%20approval%20routing");
        Assert.Contains(hits!, hit => hit.GetProperty("origin").GetString() == "catalog" && hit.GetProperty("symbol").GetString() == "insertDepartmentProcess");
        Assert.Contains(hits!, hit => hit.GetProperty("projectKey").GetString() == "NIVESH_MITRA");
        var mcp = await client.PostAsJsonAsync("/mcp", new { jsonrpc = "2.0", id = 1, method = "tools/list" });
        var body = await mcp.Content.ReadAsStringAsync();
        Assert.Contains("search_source_code", body);
    }

    [Fact]
    public async Task Requirement_run_waits_for_approval_then_generates_a_project()
    {
        var client = _app.CreateClient();
        var created = await client.PostAsJsonAsync("/api/projects", new { name = "Pilot SWS", stateCode = "PILOT", stateName = "Pilot State" });
        created.EnsureSuccessStatusCode();
        var project = await created.Content.ReadFromJsonAsync<JsonElement>();
        var projectId = project.GetProperty("id").GetGuid();
        using var form = new MultipartFormDataContent();
        form.Add(new ByteArrayContent(Encoding.UTF8.GetBytes("""
            FR-1. The investor shall register with name, email and mobile before applying.
            FR-2. The system must provide a common application form for consent to establish.
            FR-3. Department-wise approval routing shall send the application to each selected department.
            FR-4. The investor shall pay the computed fee through the payment gateway.
            NFR-1. The portal shall respond within 3 seconds for dashboard queries.
            FR-5. Road cutting permission must follow the local PWD flow.
            FR-6. Fees should be reasonable etc.
            """)), "file", "srs.md");
        var upload = await client.PostAsync($"/api/projects/{projectId}/documents", form);
        upload.EnsureSuccessStatusCode();

        var started = await client.PostAsync($"/api/orchestration/projects/{projectId}/runs", null);
        var startedText = await started.Content.ReadAsStringAsync();
        Assert.True(started.IsSuccessStatusCode, startedText);
        var startedJson = JsonDocument.Parse(startedText).RootElement;
        Assert.Equal("WaitingForApproval", startedJson.GetProperty("run").GetProperty("state").GetString());
        var architect = startedJson.GetProperty("tasks").EnumerateArray().Single(task => task.GetProperty("agentId").GetString() == "solution-architect");
        Assert.Equal("WaitingForApproval", architect.GetProperty("state").GetString());
        Assert.False(Directory.Exists(Path.Combine(_app.GeneratedPath, "PILOT-EODB")));

        var approved = await client.PostAsJsonAsync($"/api/orchestration/tasks/{architect.GetProperty("id").GetGuid()}/approve", new { approver = "Reviewer", comment = "Pilot slice only" });
        var approvedText = await approved.Content.ReadAsStringAsync();
        Assert.True(approved.IsSuccessStatusCode, approvedText);
        var approvedJson = JsonDocument.Parse(approvedText).RootElement;
        Assert.Equal("Completed", approvedJson.GetProperty("run").GetProperty("state").GetString());
        var output = approvedJson.GetProperty("run").GetProperty("outputPath").GetString();
        Assert.True(File.Exists(Path.Combine(output!, "src", "Pilot.Api", "Program.cs")));
        var readme = await File.ReadAllTextAsync(Path.Combine(output!, "README.md"));
        Assert.Contains("does not reference TG-iPASS", readme);

        var requirements = await client.GetFromJsonAsync<List<JsonElement>>($"/api/projects/{projectId}/requirements");
        Assert.Contains(requirements!, item => item.GetProperty("classification").GetString() == "state-specific");
        Assert.Contains(requirements!, item => item.GetProperty("ambiguous").GetBoolean());
        Assert.Contains(requirements!, item => item.GetProperty("classification").GetString() == "integration");

        var build = await Dotnet("test", Path.Combine(output!, "Pilot.Eodb.sln"));
        Assert.True(build.ExitCode == 0, build.Stdout + build.Stderr);
    }

    [Fact]
    public async Task Real_reference_files_are_indexed_when_the_workspace_is_present()
    {
        var files = new (string Key, string Relative, string Symbol)[]
        {
            ("MEGHALAYA", "MeghalayaUIP.BAL/CFEBAL/CFEBAL.cs", "InsertCFEDepartmentApprovals"),
            ("NIVESH_MITRA", "Microservices/UPSWSWebAPI/UPSWS.Infrastructure/Repositories/CAFRepository.cs", "SaveDeptWiseWizardAsync"),
            ("TGIPASS", "src/Modules/CfeApprovals/TGiPASS.Modules.CfeApprovals.Api/Controllers/CfeApprovalsController.cs", "insertDepartmentProcess")
        };
        if (files.Any(file => !File.Exists(Path.Combine(Root(file.Key), file.Relative.Replace('/', Path.DirectorySeparatorChar)))))
        {
            return;
        }

        var client = _app.CreateClient();
        foreach (var file in files)
        {
            var response = await client.PostAsJsonAsync("/api/source-projects/index", new { projectKey = file.Key, relativeFiles = new[] { file.Relative }, maxFiles = 5 });
            var text = await response.Content.ReadAsStringAsync();
            Assert.True(response.IsSuccessStatusCode, text);
        }

        var hits = await client.GetFromJsonAsync<List<JsonElement>>("/api/knowledge/search?q=InsertCFEDepartmentApprovals&limit=10");
        Assert.Contains(hits!, hit => hit.GetProperty("origin").GetString() == "index" && hit.GetProperty("symbol").GetString() == "InsertCFEDepartmentApprovals");
        var wizard = await client.GetFromJsonAsync<List<JsonElement>>("/api/knowledge/search?q=SaveDeptWiseWizardAsync&projectKey=NIVESH_MITRA");
        Assert.Contains(wizard!, hit => hit.GetProperty("origin").GetString() == "index");
    }

    private static string Root(string key) => key switch
    {
        "MEGHALAYA" => @"D:\MIPA",
        "NIVESH_MITRA" => @"D:\UPSWSAPI",
        "TGIPASS" => @"D:\TGIPASSV1",
        _ => ""
    };

    private static async Task<(int ExitCode, string Stdout, string Stderr)> Dotnet(string verb, string path)
    {
        var start = new System.Diagnostics.ProcessStartInfo
        {
            FileName = "dotnet",
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false
        };
        start.ArgumentList.Add(verb);
        start.ArgumentList.Add(path);
        using var process = System.Diagnostics.Process.Start(start)!;
        var stdoutTask = process.StandardOutput.ReadToEndAsync();
        var stderrTask = process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync();
        return (process.ExitCode, await stdoutTask, await stderrTask);
    }
}
