using System.Diagnostics;
using System.Text.Json;
using EodbFactory.Domain;
using EodbFactory.Validation;

namespace EodbFactory.Generation;

public sealed class ProjectGenerator : IProjectGenerator
{
    private readonly string _outputRoot;

    public ProjectGenerator(string outputRoot) => _outputRoot = outputRoot;

    public async Task<string> GenerateAsync(SolutionBlueprint blueprint, CancellationToken cancellationToken)
    {
        if (!blueprint.Approved)
        {
            throw new InvalidOperationException("Blueprint has not been approved.");
        }

        StateIdentifier.EnsureSafeName(blueprint.StateName);
        var identifier = StateIdentifier.From(blueprint.StateCode);
        var folderName = blueprint.StateCode.ToUpperInvariant() + "-EODB";
        Directory.CreateDirectory(_outputRoot);
        var root = Path.Combine(Path.GetFullPath(_outputRoot), folderName);
        if (Directory.Exists(root))
        {
            throw new InvalidOperationException($"Generated project already exists at {root}. The factory will not overwrite it.");
        }

        SqlSafety.EnsureCreateOnly(blueprint.Sql);
        Directory.CreateDirectory(root);
        await WriteAllAsync(root, identifier, blueprint, cancellationToken);
        TryGitInit(root);
        var secrets = SecretScan.ScanDirectory(root);
        if (secrets.Count > 0)
        {
            throw new InvalidOperationException("Generated output failed the secret scan: " + string.Join(", ", secrets));
        }

        return root;
    }

    private static async Task WriteAllAsync(string root, string id, SolutionBlueprint blueprint, CancellationToken cancellationToken)
    {
        var src = Path.Combine(root, "src");
        await Write(Path.Combine(root, "README.md"), Readme(id, blueprint), cancellationToken);
        await Write(Path.Combine(root, "AGENTS.md"), Agents(id), cancellationToken);
        await Write(Path.Combine(root, ".gitignore"), "bin/\nobj/\n.vs/\n*.db\n*.user\n", cancellationToken);
        await Write(Path.Combine(root, "docs", "blueprint.json"), FactoryJson.Serialize(blueprint), cancellationToken);
        await Write(Path.Combine(root, "docs", "provenance.json"), FactoryJson.Serialize(blueprint.Provenance), cancellationToken);
        await Write(Path.Combine(root, "docs", "requirements-note.md"), """
            Requirement text is stored beside this file only when the factory writes docs/requirements.json.
            Fee schedules, department lists, and approval matrices that were not in the approved requirements are not in this project.
            """, cancellationToken);
        await Write(Path.Combine(root, "database", "001_investor_application.sql"), blueprint.Sql, cancellationToken);
        await Write(Path.Combine(root, "infrastructure", "README.md"), """
            This pilot uses SQLite so it can build without a state database.
            Do not point ConnectionStrings:App at a government database.
            """, cancellationToken);

        await WriteDomain(src, id, cancellationToken);
        await WriteApplication(src, id, cancellationToken);
        await WriteInfrastructure(src, id, blueprint, cancellationToken);
        await WriteApi(src, id, cancellationToken);
        await WriteWeb(src, id, blueprint, cancellationToken);
        await WriteTests(root, id, cancellationToken);
        await Write(Path.Combine(root, $"{id}.Eodb.sln"), Solution(id), cancellationToken);
    }

    private static async Task WriteDomain(string src, string id, CancellationToken cancellationToken)
    {
        var dir = Path.Combine(src, $"{id}.Domain");
        await Write(Path.Combine(dir, $"{id}.Domain.csproj"), """
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup>
                <TargetFramework>net10.0</TargetFramework>
                <Nullable>enable</Nullable>
                <ImplicitUsings>enable</ImplicitUsings>
              </PropertyGroup>
            </Project>
            """, cancellationToken);
        await Write(Path.Combine(dir, "InvestorApplication.cs"), $$"""
            namespace {{id}}.Domain;

            public sealed class InvestorApplication
            {
                public Guid Id { get; set; }
                public string InvestorName { get; set; } = "";
                public string Email { get; set; } = "";
                public string Mobile { get; set; } = "";
                public string? UnitName { get; set; }
                public string Status { get; set; } = ApplicationStatuses.Draft;
                public string StateCode { get; set; } = "";
            }

            public static class ApplicationStatuses
            {
                public const string Draft = "Draft";
                public const string Submitted = "Submitted";
                public const string UnderReview = "UnderReview";
            }
            """, cancellationToken);
    }

    private static async Task WriteApplication(string src, string id, CancellationToken cancellationToken)
    {
        var dir = Path.Combine(src, $"{id}.Application");
        await Write(Path.Combine(dir, $"{id}.Application.csproj"), $$"""
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup>
                <TargetFramework>net10.0</TargetFramework>
                <Nullable>enable</Nullable>
                <ImplicitUsings>enable</ImplicitUsings>
              </PropertyGroup>
              <ItemGroup>
                <ProjectReference Include="..\{{id}}.Domain\{{id}}.Domain.csproj" />
              </ItemGroup>
            </Project>
            """, cancellationToken);
        await Write(Path.Combine(dir, "InvestorApplicationRules.cs"), $$"""
            using {{id}}.Domain;

            namespace {{id}}.Application;

            public static class InvestorApplicationRules
            {
                public static List<string> Validate(InvestorApplication application)
                {
                    var errors = new List<string>();
                    if (string.IsNullOrWhiteSpace(application.InvestorName))
                    {
                        errors.Add("Investor name is required.");
                    }

                    if (string.IsNullOrWhiteSpace(application.Email) || !application.Email.Contains('@'))
                    {
                        errors.Add("A valid email is required.");
                    }

                    if (string.IsNullOrWhiteSpace(application.Mobile) || application.Mobile.Count(char.IsDigit) < 10)
                    {
                        errors.Add("Mobile number is required.");
                    }

                    return errors;
                }
            }
            """, cancellationToken);
    }

    private static async Task WriteInfrastructure(string src, string id, SolutionBlueprint blueprint, CancellationToken cancellationToken)
    {
        var dir = Path.Combine(src, $"{id}.Infrastructure");
        await Write(Path.Combine(dir, $"{id}.Infrastructure.csproj"), $$"""
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup>
                <TargetFramework>net10.0</TargetFramework>
                <Nullable>enable</Nullable>
                <ImplicitUsings>enable</ImplicitUsings>
              </PropertyGroup>
              <ItemGroup>
                <ProjectReference Include="..\{{id}}.Domain\{{id}}.Domain.csproj" />
                <PackageReference Include="Microsoft.EntityFrameworkCore.Sqlite" Version="10.0.0" />
              </ItemGroup>
            </Project>
            """, cancellationToken);
        await Write(Path.Combine(dir, "FactoryDb.cs"), $$"""
            using {{id}}.Domain;
            using Microsoft.EntityFrameworkCore;

            namespace {{id}}.Infrastructure;

            public sealed class FactoryDb : DbContext
            {
                public FactoryDb(DbContextOptions<FactoryDb> options) : base(options) { }

                public DbSet<InvestorApplication> Applications => Set<InvestorApplication>();
            }
            """, cancellationToken);
        _ = blueprint;
    }

    private static async Task WriteApi(string src, string id, CancellationToken cancellationToken)
    {
        var dir = Path.Combine(src, $"{id}.Api");
        await Write(Path.Combine(dir, $"{id}.Api.csproj"), $$"""
            <Project Sdk="Microsoft.NET.Sdk.Web">
              <PropertyGroup>
                <TargetFramework>net10.0</TargetFramework>
                <Nullable>enable</Nullable>
                <ImplicitUsings>enable</ImplicitUsings>
              </PropertyGroup>
              <ItemGroup>
                <ProjectReference Include="..\{{id}}.Application\{{id}}.Application.csproj" />
                <ProjectReference Include="..\{{id}}.Infrastructure\{{id}}.Infrastructure.csproj" />
              </ItemGroup>
            </Project>
            """, cancellationToken);
        await Write(Path.Combine(dir, "appsettings.json"), $$"""
            {
              "StateProfile": {
                "Code": "{{id.ToUpperInvariant()}}",
                "Name": "{{id}}"
              },
              "ConnectionStrings": {
                "App": "Data Source={{id.ToLowerInvariant()}}.db"
              }
            }
            """, cancellationToken);
        await Write(Path.Combine(dir, "Program.cs"), $$"""
            using {{id}}.Application;
            using {{id}}.Domain;
            using {{id}}.Infrastructure;
            using Microsoft.EntityFrameworkCore;

            var builder = WebApplication.CreateBuilder(args);
            builder.Services.AddDbContext<FactoryDb>(options =>
                options.UseSqlite(builder.Configuration.GetConnectionString("App")));
            var app = builder.Build();
            using (var scope = app.Services.CreateScope())
            {
                scope.ServiceProvider.GetRequiredService<FactoryDb>().Database.EnsureCreated();
            }

            app.MapGet("/health", () => Results.Ok(new
            {
                status = "ok",
                state = builder.Configuration["StateProfile:Code"]
            }));

            app.MapPost("/api/investor-applications", async (InvestorApplication input, FactoryDb db, CancellationToken ct) =>
            {
                var errors = InvestorApplicationRules.Validate(input);
                if (errors.Count > 0)
                {
                    return Results.BadRequest(new { errors });
                }

                input.Id = Guid.NewGuid();
                input.Status = ApplicationStatuses.Submitted;
                input.StateCode = builder.Configuration["StateProfile:Code"] ?? "";
                db.Applications.Add(input);
                await db.SaveChangesAsync(ct);
                return Results.Ok(input);
            });

            app.MapGet("/api/investor-applications/{id:guid}", async (Guid id, FactoryDb db, CancellationToken ct) =>
            {
                var row = await db.Applications.FindAsync([id], ct);
                return row is null ? Results.NotFound() : Results.Ok(row);
            });

            app.Run();
            """, cancellationToken);
    }

    private static async Task WriteWeb(string src, string id, SolutionBlueprint blueprint, CancellationToken cancellationToken)
    {
        var dir = Path.Combine(src, $"{id}.Web");
        await Write(Path.Combine(dir, $"{id}.Web.csproj"), $$"""
            <Project Sdk="Microsoft.NET.Sdk.Web">
              <PropertyGroup>
                <TargetFramework>net10.0</TargetFramework>
                <Nullable>enable</Nullable>
                <ImplicitUsings>enable</ImplicitUsings>
              </PropertyGroup>
              <ItemGroup>
                <ProjectReference Include="..\{{id}}.Application\{{id}}.Application.csproj" />
              </ItemGroup>
            </Project>
            """, cancellationToken);
        var statuses = string.Join(", ", blueprint.Statuses);
        await Write(Path.Combine(dir, "appsettings.json"), $$"""
            {
              "StateProfile": {
                "Code": "{{blueprint.StateCode}}",
                "Name": "{{blueprint.StateName}}",
                "Statuses": "{{statuses}}"
              }
            }
            """, cancellationToken);
        await Write(Path.Combine(dir, "Program.cs"), """
            var builder = WebApplication.CreateBuilder(args);
            builder.Services.AddRazorPages();
            var app = builder.Build();
            app.UseStaticFiles();
            app.MapRazorPages();
            app.Run();
            """, cancellationToken);
        await Write(Path.Combine(dir, "Pages", "Index.cshtml"), """
            @page
            @model IndexModel
            <h1>@Model.StateName single window pilot</h1>
            <p>State code: @Model.StateCode</p>
            <p>Statuses configured for this state: @Model.Statuses</p>
            <p><a href="/Apply">Check an investor application</a></p>
            """, cancellationToken);
        await Write(Path.Combine(dir, "Pages", "Index.cshtml.cs"), $$"""
            using Microsoft.AspNetCore.Mvc.RazorPages;
            using Microsoft.Extensions.Configuration;
            using Microsoft.Extensions.DependencyInjection;

            public class IndexModel : PageModel
            {
                public string StateCode { get; private set; } = "";
                public string StateName { get; private set; } = "";
                public string Statuses { get; private set; } = "";

                public void OnGet()
                {
                    StateCode = HttpContext.RequestServices.GetRequiredService<IConfiguration>()["StateProfile:Code"] ?? "";
                    StateName = HttpContext.RequestServices.GetRequiredService<IConfiguration>()["StateProfile:Name"] ?? "";
                    Statuses = HttpContext.RequestServices.GetRequiredService<IConfiguration>()["StateProfile:Statuses"] ?? "";
                }
            }
            """, cancellationToken);
        await Write(Path.Combine(dir, "Pages", "Apply.cshtml"), """
            @page
            @model ApplyModel
            <h1>Investor application</h1>
            <p>This page uses the same rules as the API. It does not store the application. Persistence is the API.</p>
            <form method="post">
              <label>Name <input name="investorName" value="@Model.InvestorName" /></label>
              <label>Email <input name="email" value="@Model.Email" /></label>
              <label>Mobile <input name="mobile" value="@Model.Mobile" /></label>
              <button type="submit">Check</button>
            </form>
            @if (Model.Errors.Count > 0)
            {
              <ul>
              @foreach (var error in Model.Errors)
              {
                <li>@error</li>
              }
              </ul>
            }
            @if (Model.Accepted)
            {
              <p>The application passes validation for @Model.StateCode.</p>
            }
            """, cancellationToken);
        await Write(Path.Combine(dir, "Pages", "Apply.cshtml.cs"), $$"""
            using {{id}}.Application;
            using {{id}}.Domain;
            using Microsoft.AspNetCore.Mvc;
            using Microsoft.AspNetCore.Mvc.RazorPages;
            using Microsoft.Extensions.Configuration;
            using Microsoft.Extensions.DependencyInjection;

            public class ApplyModel : PageModel
            {
                [BindProperty] public string InvestorName { get; set; } = "";
                [BindProperty] public string Email { get; set; } = "";
                [BindProperty] public string Mobile { get; set; } = "";
                public List<string> Errors { get; private set; } = [];
                public bool Accepted { get; private set; }
                public string StateCode => HttpContext.RequestServices.GetRequiredService<IConfiguration>()["StateProfile:Code"] ?? "";

                public IActionResult OnPost()
                {
                    var application = new InvestorApplication
                    {
                        InvestorName = InvestorName,
                        Email = Email,
                        Mobile = Mobile
                    };
                    Errors = InvestorApplicationRules.Validate(application);
                    Accepted = Errors.Count == 0;
                    return Page();
                }
            }
            """, cancellationToken);
    }

    private static async Task WriteTests(string root, string id, CancellationToken cancellationToken)
    {
        var dir = Path.Combine(root, "tests", $"{id}.Tests");
        await Write(Path.Combine(dir, $"{id}.Tests.csproj"), $$"""
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup>
                <TargetFramework>net10.0</TargetFramework>
                <Nullable>enable</Nullable>
                <ImplicitUsings>enable</ImplicitUsings>
                <IsPackable>false</IsPackable>
              </PropertyGroup>
              <ItemGroup>
                <ProjectReference Include="..\..\src\{{id}}.Application\{{id}}.Application.csproj" />
                <PackageReference Include="Microsoft.NET.Test.Sdk" Version="17.14.1" />
                <PackageReference Include="xunit" Version="2.9.3" />
                <PackageReference Include="xunit.runner.visualstudio" Version="3.1.4" />
              </ItemGroup>
            </Project>
            """, cancellationToken);
        await Write(Path.Combine(dir, "InvestorApplicationRulesTests.cs"), $$"""
            using {{id}}.Application;
            using {{id}}.Domain;
            using Xunit;

            public class InvestorApplicationRulesTests
            {
                [Fact]
                public void Missing_name_is_rejected()
                {
                    var errors = InvestorApplicationRules.Validate(new InvestorApplication
                    {
                        Email = "person@example.com",
                        Mobile = "9999999999"
                    });
                    Assert.Contains(errors, error => error.Contains("Investor name", StringComparison.OrdinalIgnoreCase));
                }
            }
            """, cancellationToken);
    }

    private static string Solution(string id)
    {
        string Project(string name, string path)
        {
            var guid = Guid.NewGuid().ToString("D").ToUpperInvariant();
            return guid + "|" + name + "|" + path;
        }

        var projects = new[]
        {
            Project($"{id}.Domain", $@"src\{id}.Domain\{id}.Domain.csproj"),
            Project($"{id}.Application", $@"src\{id}.Application\{id}.Application.csproj"),
            Project($"{id}.Infrastructure", $@"src\{id}.Infrastructure\{id}.Infrastructure.csproj"),
            Project($"{id}.Api", $@"src\{id}.Api\{id}.Api.csproj"),
            Project($"{id}.Web", $@"src\{id}.Web\{id}.Web.csproj"),
            Project($"{id}.Tests", $@"tests\{id}.Tests\{id}.Tests.csproj")
        };
        var body = string.Join(Environment.NewLine, projects.Select(row =>
        {
            var parts = row.Split('|');
            return "Project(\"{FAE04EC0-301F-11D3-BF4B-00C04F79EFBC}\") = \"" + parts[1] + "\", \"" + parts[2] + "\", \"{" + parts[0] + "}\"" + Environment.NewLine + "EndProject";
        }));
        var config = string.Join(Environment.NewLine, projects.SelectMany(row =>
        {
            var guid = row.Split('|')[0];
            return new[]
            {
                $"\t\t{{{guid}}}.Debug|Any CPU.ActiveCfg = Debug|Any CPU",
                $"\t\t{{{guid}}}.Debug|Any CPU.Build.0 = Debug|Any CPU",
                $"\t\t{{{guid}}}.Release|Any CPU.ActiveCfg = Release|Any CPU",
                $"\t\t{{{guid}}}.Release|Any CPU.Build.0 = Release|Any CPU"
            };
        }));
        return $$"""
            Microsoft Visual Studio Solution File, Format Version 12.00
            # Visual Studio Version 17
            {{body}}
            Global
            	GlobalSection(SolutionConfigurationPlatforms) = preSolution
            		Debug|Any CPU = Debug|Any CPU
            		Release|Any CPU = Release|Any CPU
            	EndGlobalSection
            	GlobalSection(ProjectConfigurationPlatforms) = postSolution
            {{config}}
            	EndGlobalSection
            EndGlobal
            """;
    }

    private static string Readme(string id, SolutionBlueprint blueprint)
    {
        var modules = blueprint.Modules.Count == 0 ? "(none matched)" : string.Join(", ", blueprint.Modules);
        var gaps = blueprint.Gaps.Count == 0 ? "(none)" : string.Join("; ", blueprint.Gaps);
        return $"""
            # {blueprint.StateName} EODB pilot

            State code: {blueprint.StateCode}

            This solution was generated by the EODB factory. It does not reference TG-iPASS, Nivesh Mitra, Meghalaya, TTAP, or TG Industries.

            Implemented slice: investor application intake in `{id}.Api` and the same validation rules in `{id}.Web`.
            Modules identified from the approved requirements: {modules}.
            Only the investor application slice has source code. The other modules are not implemented.

            Gaps recorded at generation: {gaps}.

            Statuses stored as configuration, not as copied workflow code: {string.Join(", ", blueprint.Statuses)}.

            ## Run

            ```powershell
            dotnet test .\{id}.Eodb.sln
            dotnet run --project src\{id}.Api
            ```

            The API listens on the ASP.NET Core default URLs and creates a local SQLite file. Do not point it at a government database.
            """;
    }

    private static string Agents(string id) => $"""
        # Agent notes for {id}

        This generated application is a pilot. Do not add another state's stored procedure names, fee slabs, or gateway keys.
        State-specific values belong in appsettings.json StateProfile and in docs/blueprint.json.
        Do not deploy this folder to a production environment from an automated agent.
        """;

    private static async Task Write(string path, string contents, CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await File.WriteAllTextAsync(path, contents.Replace("\r\n", "\n").Replace("\n", Environment.NewLine), cancellationToken);
    }

    private static void TryGitInit(string root)
    {
        try
        {
            using var process = Process.Start(new ProcessStartInfo
            {
                FileName = "git",
                Arguments = "init",
                WorkingDirectory = root,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            });
            process?.WaitForExit(15000);
        }
        catch (Exception)
        {
            // Git is optional for the files themselves. The caller still has a folder.
        }
    }
}
