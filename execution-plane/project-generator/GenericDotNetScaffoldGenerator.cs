using System.Text;
using System.Text.RegularExpressions;
using EodbFactory.Domain;
using EodbFactory.Validation;

namespace EodbFactory.Generation;

public sealed class GenericDotNetScaffoldGenerator : IGenericApplicationScaffoldGenerator
{
    private readonly IScaffoldGenerationAdmission _admission;

    public GenericDotNetScaffoldGenerator(IScaffoldGenerationAdmission admission) => _admission = admission;

    public async Task<ScaffoldGenerationResult> GenerateAsync(ScaffoldGenerationRequest request, CancellationToken cancellationToken)
    {
        var admission = _admission.Evaluate(request);
        if (admission.Status is ScaffoldGenerationStatus.Blocked or ScaffoldGenerationStatus.Unsupported)
        {
            return admission;
        }

        var generationId = admission.GenerationId == Guid.Empty ? Guid.NewGuid() : admission.GenerationId;
        var files = new List<string>();
        var components = new List<string>();
        var warnings = new List<string>();
        var unsupported = new List<string>();
        var conflicts = DetectConflicts(request.Requirements);
        var trace = new List<ScaffoldTraceEntry>();
        RecordExclusions(request.Requirements, trace, unsupported);

        string? outputPath = null;
        try
        {
            outputPath = ScaffoldGenerationAdmission.ResolveOutputPath(
                request.DestinationRoot,
                request.OutputSlug ?? request.Blueprint.OutputSlug);
            var entities = ExtractEntities(request.Requirements, request.Blueprint, trace, warnings);
            if (entities.Count == 0)
            {
                return new ScaffoldGenerationResult
                {
                    GenerationId = generationId,
                    Status = ScaffoldGenerationStatus.Failed,
                    DomainPackId = request.DomainPackId,
                    DomainPackVersion = request.DomainPackVersion,
                    TechnologyPackId = request.TechnologyPackId,
                    TechnologyPackVersion = request.TechnologyPackVersion,
                    Traceability = trace,
                    Warnings = warnings,
                    UnsupportedRequirements = unsupported,
                    Conflicts = conflicts,
                    Detail = "No accepted entity definitions were available for scaffold generation.",
                    FilesWritten = false
                };
            }

            if (conflicts.Count > 0)
            {
                warnings.Add("Conflicting requirements were recorded and were not resolved into definitive behavior.");
            }

            Directory.CreateDirectory(outputPath);
            var id = ToIdentifier(Path.GetFileName(outputPath));
            await WriteSolutionAsync(outputPath, id, entities, request, generationId, files, components, trace, unsupported, conflicts, warnings, cancellationToken);

            var secrets = SecretScan.ScanDirectory(outputPath);
            if (secrets.Count > 0)
            {
                return new ScaffoldGenerationResult
                {
                    GenerationId = generationId,
                    Status = ScaffoldGenerationStatus.Failed,
                    OutputPath = outputPath,
                    DomainPackId = request.DomainPackId,
                    DomainPackVersion = request.DomainPackVersion,
                    TechnologyPackId = request.TechnologyPackId,
                    TechnologyPackVersion = request.TechnologyPackVersion,
                    GeneratedFiles = files,
                    GeneratedComponents = components,
                    Traceability = trace,
                    Warnings = warnings,
                    UnsupportedRequirements = unsupported,
                    Conflicts = conflicts,
                    Detail = "Generated output failed the secret scan: " + string.Join(", ", secrets),
                    FilesWritten = true
                };
            }

            return new ScaffoldGenerationResult
            {
                GenerationId = generationId,
                Status = ScaffoldGenerationStatus.Succeeded,
                OutputPath = outputPath,
                DomainPackId = request.DomainPackId,
                DomainPackVersion = request.DomainPackVersion,
                TechnologyPackId = request.TechnologyPackId,
                TechnologyPackVersion = request.TechnologyPackVersion,
                GeneratedFiles = files,
                GeneratedComponents = components,
                Traceability = trace,
                Warnings = warnings,
                UnsupportedRequirements = unsupported,
                Conflicts = conflicts,
                Detail = "Generic modular-monolith scaffold generated.",
                FilesWritten = true
            };
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return new ScaffoldGenerationResult
            {
                GenerationId = generationId,
                Status = outputPath is not null && Directory.Exists(outputPath)
                    ? ScaffoldGenerationStatus.Partial
                    : ScaffoldGenerationStatus.Failed,
                OutputPath = outputPath,
                DomainPackId = request.DomainPackId,
                DomainPackVersion = request.DomainPackVersion,
                TechnologyPackId = request.TechnologyPackId,
                TechnologyPackVersion = request.TechnologyPackVersion,
                GeneratedFiles = files,
                GeneratedComponents = components,
                Traceability = trace,
                Warnings = warnings,
                UnsupportedRequirements = unsupported,
                Conflicts = conflicts,
                Detail = ex.Message,
                FilesWritten = files.Count > 0
            };
        }
    }

    private static void RecordExclusions(
        IReadOnlyList<RequirementRecord> requirements,
        List<ScaffoldTraceEntry> trace,
        List<string> unsupported)
    {
        foreach (var record in requirements)
        {
            // Scaffold generation never materializes Unresolved rows even though the pilot
            // IsGenerationInput helper still treats them as visible generation-set members.
            if (record.StatementStatus != StatementStatus.Unresolved &&
                StatementAssessor.IsGenerationInput(record))
            {
                continue;
            }

            var reason = record.StatementStatus switch
            {
                StatementStatus.Suggested => "Suggested requirements are excluded until accepted.",
                StatementStatus.Inferred => "Inferred requirements are excluded until accepted through review.",
                StatementStatus.Unresolved => "Unresolved requirements are not converted into business behavior.",
                _ => record.StatementReview == StatementReviewState.Rejected
                    ? "Rejected requirements are excluded."
                    : "Requirement is not an accepted generation input."
            };
            unsupported.Add(record.RequirementKey);
            trace.Add(new ScaffoldTraceEntry
            {
                RequirementKey = record.RequirementKey,
                RequirementText = record.Text,
                StatementStatus = record.StatementStatus is null ? null : StatementStatusParser.Format(record.StatementStatus.Value),
                EvidenceReference = PublicEvidence(record),
                ComponentKind = "excluded",
                ComponentName = "",
                RelativePath = "",
                GenerationStatus = "Excluded",
                ExclusionReason = reason
            });
        }
    }

    private static IReadOnlyList<string> DetectConflicts(IReadOnlyList<RequirementRecord> requirements)
    {
        var inputs = requirements.Where(StatementAssessor.IsGenerationInput).ToList();
        var conflicts = new List<string>();
        for (var i = 0; i < inputs.Count; i++)
        {
            for (var j = i + 1; j < inputs.Count; j++)
            {
                var left = inputs[i];
                var right = inputs[j];
                if (left.Text.Contains("must not", StringComparison.OrdinalIgnoreCase) &&
                    right.Text.Contains("shall", StringComparison.OrdinalIgnoreCase) &&
                    ShareTopic(left.Text, right.Text))
                {
                    conflicts.Add($"{left.RequirementKey} conflicts with {right.RequirementKey}");
                }
                else if (right.Text.Contains("must not", StringComparison.OrdinalIgnoreCase) &&
                         left.Text.Contains("shall", StringComparison.OrdinalIgnoreCase) &&
                         ShareTopic(left.Text, right.Text))
                {
                    conflicts.Add($"{right.RequirementKey} conflicts with {left.RequirementKey}");
                }
            }
        }

        return conflicts.Distinct(StringComparer.Ordinal).ToList();
    }

    private static bool ShareTopic(string left, string right)
    {
        var leftWords = left.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(word => word.Length > 4)
            .Select(word => word.Trim('.', ',', ';').ToLowerInvariant())
            .ToHashSet();
        return right.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(word => word.Trim('.', ',', ';').ToLowerInvariant())
            .Any(word => word.Length > 4 && leftWords.Contains(word));
    }

    private static List<ScaffoldEntity> ExtractEntities(
        IReadOnlyList<RequirementRecord> requirements,
        ArchitectureBlueprint blueprint,
        List<ScaffoldTraceEntry> trace,
        List<string> warnings)
    {
        var entities = new Dictionary<string, ScaffoldEntity>(StringComparer.OrdinalIgnoreCase);
        foreach (var record in requirements.Where(StatementAssessor.IsGenerationInput))
        {
            if (record.StatementStatus == StatementStatus.Unresolved ||
                record.Text.Contains("must not", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var match = Regex.Match(
                record.Text,
                @"\bEntity\s+([A-Za-z][A-Za-z0-9]*)\b(?:\s+shall\s+have\s+([A-Za-z0-9,\s]+))?",
                RegexOptions.IgnoreCase);
            if (!match.Success)
            {
                match = Regex.Match(
                    record.Text,
                    @"\b(?:manage|register|track|store)\s+([A-Za-z][A-Za-z0-9]*)\s+records?\b(?:\s+with\s+([A-Za-z0-9,\s]+))?",
                    RegexOptions.IgnoreCase);
            }

            if (!match.Success)
            {
                warnings.Add($"{record.RequirementKey} did not contain a structured entity definition and was not used to invent properties.");
                continue;
            }

            var name = ToIdentifier(match.Groups[1].Value);
            if (name.Equals("InvestorApplication", StringComparison.OrdinalIgnoreCase))
            {
                warnings.Add($"{record.RequirementKey} names InvestorApplication, which belongs to the investor generator and was skipped.");
                continue;
            }

            var properties = ParseProperties(match.Groups.Count > 2 ? match.Groups[2].Value : "Name");
            if (!entities.TryGetValue(name, out var entity))
            {
                entity = new ScaffoldEntity { Name = name, Properties = properties, SourceKeys = [record.RequirementKey] };
                entities[name] = entity;
            }
            else
            {
                foreach (var property in properties.Where(property => !entity.Properties.Contains(property, StringComparer.OrdinalIgnoreCase)))
                {
                    entity.Properties.Add(property);
                }

                entity.SourceKeys.Add(record.RequirementKey);
            }

            trace.Add(new ScaffoldTraceEntry
            {
                RequirementKey = record.RequirementKey,
                RequirementText = record.Text,
                StatementStatus = record.StatementStatus is null ? null : StatementStatusParser.Format(record.StatementStatus.Value),
                EvidenceReference = PublicEvidence(record),
                ComponentKind = "entity",
                ComponentName = name,
                RelativePath = $"src/{{id}}.Domain/{name}.cs",
                GenerationStatus = "Generated"
            });
        }

        if (entities.Count == 0 && blueprint.Modules.Count > 0)
        {
            warnings.Add("Blueprint modules were not converted into entities because they are not accepted structured entity statements.");
        }

        return entities.Values.ToList();
    }

    private static List<string> ParseProperties(string text)
    {
        var parts = text.Split([",", " ", "and"], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(ToIdentifier)
            .Where(part => part.Length > 0 &&
                           !part.Equals("Shall", StringComparison.OrdinalIgnoreCase) &&
                           !part.Equals("Have", StringComparison.OrdinalIgnoreCase) &&
                           !part.Equals("And", StringComparison.OrdinalIgnoreCase))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        return parts.Count == 0 ? ["Name"] : parts;
    }

    private async Task WriteSolutionAsync(
        string root,
        string id,
        IReadOnlyList<ScaffoldEntity> entities,
        ScaffoldGenerationRequest request,
        Guid generationId,
        List<string> files,
        List<string> components,
        List<ScaffoldTraceEntry> trace,
        IReadOnlyList<string> unsupported,
        IReadOnlyList<string> conflicts,
        IReadOnlyList<string> warnings,
        CancellationToken cancellationToken)
    {
        async Task Put(string relative, string content)
        {
            var path = Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            await File.WriteAllTextAsync(path, content, cancellationToken);
            files.Add(relative.Replace('\\', '/'));
        }

        var primary = entities[0];
        components.AddRange(entities.Select(entity => "entity:" + entity.Name));
        components.Add("api:health");
        components.Add("api:" + primary.Name);

        foreach (var entity in entities)
        {
            await Put($"src/{id}.Domain/{entity.Name}.cs", DomainEntity(id, entity));
            components.Add($"domain:{entity.Name}");
        }

        await Put($"src/{id}.Domain/{id}.Domain.csproj", Csproj());
        await Put($"src/{id}.Application/{id}.Application.csproj", Csproj($"../{id}.Domain/{id}.Domain.csproj"));
        await Put($"src/{id}.Application/I{primary.Name}Service.cs", ApplicationContract(id, primary));
        await Put($"src/{id}.Application/{primary.Name}Service.cs", ApplicationService(id, primary));
        await Put($"src/{id}.Application/{primary.Name}Dto.cs", ApplicationDto(id, primary));
        await Put($"src/{id}.Infrastructure/{id}.Infrastructure.csproj", InfrastructureCsproj(id));
        await Put($"src/{id}.Infrastructure/ScaffoldDbContext.cs", DbContext(id, entities));
        await Put($"src/{id}.Infrastructure/{primary.Name}Repository.cs", Repository(id, primary));
        await Put($"src/{id}.Api/{id}.Api.csproj", ApiCsproj(id));
        await Put($"src/{id}.Api/Program.cs", ApiProgram(id, primary));
        await Put($"src/{id}.Api/appsettings.json", """{ "ConnectionStrings": { "App": "Data Source=scaffold.db" } }""");
        await Put($"tests/{id}.UnitTests/{id}.UnitTests.csproj", TestCsproj(id));
        await Put($"tests/{id}.UnitTests/{primary.Name}Tests.cs", UnitTests(id, primary));
        await Put($"{id}.sln", Solution(id));
        await Put("README.md", Readme(id, request, entities));
        await Put(".gitignore", "bin/\nobj/\n.vs/\n*.db\n*.user\n");

        foreach (var entry in trace.Where(item => item.ComponentKind == "entity"))
        {
            entry.RelativePath = $"src/{id}.Domain/{entry.ComponentName}.cs";
        }

        foreach (var entity in entities)
        {
            var key = entity.SourceKeys.FirstOrDefault() ?? "";
            var source = request.Requirements.FirstOrDefault(record => record.RequirementKey == key);
            trace.Add(new ScaffoldTraceEntry
            {
                RequirementKey = key,
                RequirementText = source?.Text ?? "",
                StatementStatus = source?.StatementStatus is null ? null : StatementStatusParser.Format(source.StatementStatus.Value),
                EvidenceReference = source is null ? null : PublicEvidence(source),
                ComponentKind = "endpoint",
                ComponentName = $"POST /api/{entity.Name.ToLowerInvariant()}s",
                RelativePath = $"src/{id}.Api/Program.cs",
                GenerationStatus = "Generated"
            });
        }

        var manifest = new GenerationManifest
        {
            GenerationId = generationId,
            CorrelationId = request.CorrelationId,
            FactoryProjectId = request.FactoryProjectId,
            DomainPackId = request.DomainPackId,
            DomainPackVersion = request.DomainPackVersion,
            TechnologyPackId = request.TechnologyPackId,
            TechnologyPackVersion = request.TechnologyPackVersion,
            CapabilityId = DotNetScaffoldCapability.Id,
            Status = ScaffoldGenerationStatusParser.Format(ScaffoldGenerationStatus.Succeeded),
            OutputSlug = Path.GetFileName(root),
            CreatedAt = DateTimeOffset.UtcNow,
            GeneratedFiles = files.ToList(),
            Traceability = trace.ToList(),
            Warnings = warnings.ToList(),
            UnsupportedRequirements = unsupported.ToList(),
            Conflicts = conflicts.ToList(),
            AdmissionFailures = []
        };
        await Put("generation-manifest.json", FactoryJson.Serialize(manifest));
    }

    private static string Csproj(string? projectReference = null) => $$"""
        <Project Sdk="Microsoft.NET.Sdk">
          <PropertyGroup>
            <TargetFramework>net10.0</TargetFramework>
            <Nullable>enable</Nullable>
            <ImplicitUsings>enable</ImplicitUsings>
          </PropertyGroup>
          {{(projectReference is null ? "" : $"<ItemGroup><ProjectReference Include=\"{projectReference}\" /></ItemGroup>")}}
        </Project>
        """;

    private static string InfrastructureCsproj(string id) => $$"""
        <Project Sdk="Microsoft.NET.Sdk">
          <PropertyGroup>
            <TargetFramework>net10.0</TargetFramework>
            <Nullable>enable</Nullable>
            <ImplicitUsings>enable</ImplicitUsings>
          </PropertyGroup>
          <ItemGroup>
            <PackageReference Include="Microsoft.EntityFrameworkCore.Sqlite" Version="10.0.0" />
            <ProjectReference Include="../{{id}}.Application/{{id}}.Application.csproj" />
            <ProjectReference Include="../{{id}}.Domain/{{id}}.Domain.csproj" />
          </ItemGroup>
        </Project>
        """;

    private static string ApiCsproj(string id) => $$"""
        <Project Sdk="Microsoft.NET.Sdk.Web">
          <PropertyGroup>
            <TargetFramework>net10.0</TargetFramework>
            <Nullable>enable</Nullable>
            <ImplicitUsings>enable</ImplicitUsings>
          </PropertyGroup>
          <ItemGroup>
            <PackageReference Include="Microsoft.AspNetCore.OpenApi" Version="10.0.0" />
            <ProjectReference Include="../{{id}}.Application/{{id}}.Application.csproj" />
            <ProjectReference Include="../{{id}}.Infrastructure/{{id}}.Infrastructure.csproj" />
          </ItemGroup>
        </Project>
        """;

    private static string TestCsproj(string id) => $$"""
        <Project Sdk="Microsoft.NET.Sdk">
          <PropertyGroup>
            <TargetFramework>net10.0</TargetFramework>
            <Nullable>enable</Nullable>
            <ImplicitUsings>enable</ImplicitUsings>
            <IsPackable>false</IsPackable>
          </PropertyGroup>
          <ItemGroup>
            <PackageReference Include="Microsoft.NET.Test.Sdk" Version="17.14.1" />
            <PackageReference Include="xunit" Version="2.9.3" />
            <PackageReference Include="xunit.runner.visualstudio" Version="3.1.4" />
            <ProjectReference Include="../../src/{{id}}.Domain/{{id}}.Domain.csproj" />
            <ProjectReference Include="../../src/{{id}}.Application/{{id}}.Application.csproj" />
          </ItemGroup>
        </Project>
        """;

    private static string DomainEntity(string id, ScaffoldEntity entity)
    {
        var props = string.Join("\n", entity.Properties.Select(property =>
            $"    public string {property} {{ get; set; }} = \"\";"));
        return $$"""
            namespace {{id}}.Domain;

            public sealed class {{entity.Name}}
            {
                public Guid Id { get; set; }
            {{props}}

                public void EnsureValid()
                {
                    if (string.IsNullOrWhiteSpace({{entity.Properties[0]}}))
                    {
                        throw new InvalidOperationException("{{entity.Properties[0]}} is required.");
                    }
                }
            }
            """;
    }

    private static string ApplicationDto(string id, ScaffoldEntity entity)
    {
        var props = string.Join("\n", entity.Properties.Select(property =>
            $"    public string {property} {{ get; set; }} = \"\";"));
        return $$"""
            namespace {{id}}.Application;

            public sealed class {{entity.Name}}Dto
            {
                public Guid Id { get; set; }
            {{props}}
            }
            """;
    }

    private static string ApplicationContract(string id, ScaffoldEntity entity) => $$"""
        namespace {{id}}.Application;

        public interface I{{entity.Name}}Service
        {
            {{entity.Name}}Dto Create({{entity.Name}}Dto dto);
        }
        """;

    private static string ApplicationService(string id, ScaffoldEntity entity)
    {
        var assigns = string.Join("\n", entity.Properties.Select(property =>
            $"            {property} = dto.{property},"));
        var map = string.Join("\n", entity.Properties.Select(property =>
            $"            {property} = entity.{property},"));
        return $$"""
            using {{id}}.Domain;

            namespace {{id}}.Application;

            public sealed class {{entity.Name}}Service : I{{entity.Name}}Service
            {
                public {{entity.Name}}Dto Create({{entity.Name}}Dto dto)
                {
                    var entity = new {{entity.Name}}
                    {
                        Id = Guid.NewGuid(),
            {{assigns}}
                    };
                    entity.EnsureValid();
                    return new {{entity.Name}}Dto
                    {
                        Id = entity.Id,
            {{map}}
                    };
                }
            }
            """;
    }

    private static string DbContext(string id, IReadOnlyList<ScaffoldEntity> entities)
    {
        var sets = string.Join("\n", entities.Select(entity =>
            $"    public DbSet<{entity.Name}> {entity.Name}s => Set<{entity.Name}>();"));
        return $$"""
            using {{id}}.Domain;
            using Microsoft.EntityFrameworkCore;

            namespace {{id}}.Infrastructure;

            public sealed class ScaffoldDbContext : DbContext
            {
                public ScaffoldDbContext(DbContextOptions<ScaffoldDbContext> options) : base(options) { }

            {{sets}}
            }
            """;
    }

    private static string Repository(string id, ScaffoldEntity entity) => $$"""
        using {{id}}.Domain;
        using Microsoft.EntityFrameworkCore;

        namespace {{id}}.Infrastructure;

        public sealed class {{entity.Name}}Repository
        {
            private readonly ScaffoldDbContext _db;

            public {{entity.Name}}Repository(ScaffoldDbContext db) => _db = db;

            public async Task<{{entity.Name}}> AddAsync({{entity.Name}} entity, CancellationToken cancellationToken)
            {
                entity.EnsureValid();
                _db.{{entity.Name}}s.Add(entity);
                await _db.SaveChangesAsync(cancellationToken);
                return entity;
            }
        }
        """;

    private static string ApiProgram(string id, ScaffoldEntity entity) => $$"""
        using {{id}}.Application;
        using {{id}}.Infrastructure;
        using Microsoft.EntityFrameworkCore;

        var builder = WebApplication.CreateBuilder(args);
        builder.Services.AddDbContext<ScaffoldDbContext>(options =>
            options.UseSqlite(builder.Configuration.GetConnectionString("App") ?? "Data Source=scaffold.db"));
        builder.Services.AddScoped<I{{entity.Name}}Service, {{entity.Name}}Service>();
        builder.Services.AddScoped<{{entity.Name}}Repository>();
        builder.Services.AddOpenApi();
        var app = builder.Build();
        app.MapOpenApi();
        app.MapGet("/health", () => Results.Ok(new { status = "ok" }));
        app.MapPost("/api/{{entity.Name.ToLowerInvariant()}}s", ({{entity.Name}}Dto dto, I{{entity.Name}}Service service) =>
            Results.Ok(service.Create(dto)));
        app.Run();

        public partial class Program;
        """;

    private static string UnitTests(string id, ScaffoldEntity entity)
    {
        var assigns = string.Join(", ", entity.Properties.Select(property => $"{property} = \"sample\""));
        return $$"""
            using {{id}}.Application;
            using Xunit;

            namespace {{id}}.UnitTests;

            public class {{entity.Name}}Tests
            {
                [Fact]
                public void Create_requires_{{entity.Properties[0].ToLowerInvariant()}}()
                {
                    var service = new {{entity.Name}}Service();
                    Assert.Throws<InvalidOperationException>(() => service.Create(new {{entity.Name}}Dto()));
                }

                [Fact]
                public void Create_returns_identifier_for_valid_input()
                {
                    var service = new {{entity.Name}}Service();
                    var created = service.Create(new {{entity.Name}}Dto { {{assigns}} });
                    Assert.NotEqual(Guid.Empty, created.Id);
                    Assert.Equal("sample", created.{{entity.Properties[0]}});
                }
            }
            """;
    }

    private static string Solution(string id) => $$"""
        Microsoft Visual Studio Solution File, Format Version 12.00
        Project("{FAE04EC0-301F-11D3-BF4B-00C04F79EFBC}") = "{{id}}.Domain", "src\{{id}}.Domain\{{id}}.Domain.csproj", "{11111111-1111-1111-1111-111111111111}"
        EndProject
        Project("{FAE04EC0-301F-11D3-BF4B-00C04F79EFBC}") = "{{id}}.Application", "src\{{id}}.Application\{{id}}.Application.csproj", "{22222222-2222-2222-2222-222222222222}"
        EndProject
        Project("{FAE04EC0-301F-11D3-BF4B-00C04F79EFBC}") = "{{id}}.Infrastructure", "src\{{id}}.Infrastructure\{{id}}.Infrastructure.csproj", "{33333333-3333-3333-3333-333333333333}"
        EndProject
        Project("{FAE04EC0-301F-11D3-BF4B-00C04F79EFBC}") = "{{id}}.Api", "src\{{id}}.Api\{{id}}.Api.csproj", "{44444444-4444-4444-4444-444444444444}"
        EndProject
        Project("{FAE04EC0-301F-11D3-BF4B-00C04F79EFBC}") = "{{id}}.UnitTests", "tests\{{id}}.UnitTests\{{id}}.UnitTests.csproj", "{55555555-5555-5555-5555-555555555555}"
        EndProject
        Global
        	GlobalSection(SolutionConfigurationPlatforms) = preSolution
        		Debug|Any CPU = Debug|Any CPU
        	EndGlobalSection
        	GlobalSection(ProjectConfigurationPlatforms) = postSolution
        		{11111111-1111-1111-1111-111111111111}.Debug|Any CPU.ActiveCfg = Debug|Any CPU
        		{11111111-1111-1111-1111-111111111111}.Debug|Any CPU.Build.0 = Debug|Any CPU
        		{22222222-2222-2222-2222-222222222222}.Debug|Any CPU.ActiveCfg = Debug|Any CPU
        		{22222222-2222-2222-2222-222222222222}.Debug|Any CPU.Build.0 = Debug|Any CPU
        		{33333333-3333-3333-3333-333333333333}.Debug|Any CPU.ActiveCfg = Debug|Any CPU
        		{33333333-3333-3333-3333-333333333333}.Debug|Any CPU.Build.0 = Debug|Any CPU
        		{44444444-4444-4444-4444-444444444444}.Debug|Any CPU.ActiveCfg = Debug|Any CPU
        		{44444444-4444-4444-4444-444444444444}.Debug|Any CPU.Build.0 = Debug|Any CPU
        		{55555555-5555-5555-5555-555555555555}.Debug|Any CPU.ActiveCfg = Debug|Any CPU
        		{55555555-5555-5555-5555-555555555555}.Debug|Any CPU.Build.0 = Debug|Any CPU
        	EndGlobalSection
        Global
        """;

    private static string Readme(string id, ScaffoldGenerationRequest request, IReadOnlyList<ScaffoldEntity> entities) => $"""
        # {id}

        Generic modular-monolith scaffold generated by the factory capability `{DotNetScaffoldCapability.Id}`.
        Domain pack: {request.DomainPackId} {request.DomainPackVersion}.
        Technology pack: {request.TechnologyPackId} {request.TechnologyPackVersion}.
        Entities: {string.Join(", ", entities.Select(entity => entity.Name))}.

        This solution is a scaffold from accepted requirements. It is not production-ready software.
        It does not reference TG-iPASS, Nivesh Mitra, Meghalaya, TTAP, or TG Industries.

        Run:

        ```powershell
        dotnet test
        ```
        """;

    private static string? PublicEvidence(RequirementRecord record)
    {
        var document = string.IsNullOrWhiteSpace(record.SourceDocument) ? null : Path.GetFileName(record.SourceDocument);
        if (document is null && string.IsNullOrWhiteSpace(record.SourceLocator))
        {
            return null;
        }

        return string.IsNullOrWhiteSpace(record.SourceLocator) ? document : $"{document}:{record.SourceLocator}";
    }

    private static string ToIdentifier(string text)
    {
        var letters = new string(text.Where(char.IsLetterOrDigit).ToArray());
        if (letters.Length == 0)
        {
            return "Item";
        }

        return char.ToUpperInvariant(letters[0]) + letters[1..];
    }

    private sealed class ScaffoldEntity
    {
        public string Name { get; init; } = "";
        public List<string> Properties { get; init; } = [];
        public List<string> SourceKeys { get; init; } = [];
    }
}
