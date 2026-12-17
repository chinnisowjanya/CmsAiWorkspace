using System.Diagnostics;
using EodbFactory.Domain;
using EodbFactory.DomainPacks;

namespace EodbFactory.Validation;

public sealed class ValidationReporter : IValidationReporter
{
    private static readonly string[] ForbiddenNames =
    [
        "TG-iPASS",
        "Nivesh Mitra",
        "Meghalaya",
        "TTAP",
        "TG Industries"
    ];

    public async Task<ValidationReport> EvaluateAsync(ValidationEvaluationRequest request, CancellationToken cancellationToken)
    {
        var architecture = request.Architecture;
        var pilot = request.PilotBlueprint;
        var stages = new List<ValidationResult>();
        var now = DateTimeOffset.UtcNow;

        stages.Add(Stage(request, 1, ValidationStages.Names[0], RequirementCompleteness(request.Requirements), now));
        stages.Add(Stage(request, 2, ValidationStages.Names[1], ArchitectureConsistency(architecture, pilot, request.SolutionWasGenerated), now));
        stages.Add(Stage(request, 3, ValidationStages.Names[2], DatabaseConsistency(architecture, pilot), now));
        stages.Add(Stage(request, 4, ValidationStages.Names[3], ApiContract(architecture, pilot, request.SolutionWasGenerated), now));
        stages.Add(Stage(request, 5, ValidationStages.Names[4], CodeQuality(request), now));

        var unitTests = await UnitTestsAsync(request, cancellationToken);
        stages.Add(Stage(request, 6, ValidationStages.Names[5], unitTests, now));
        stages.Add(Stage(request, 7, ValidationStages.Names[6],
            (ValidationStageStatus.Unimplemented, "No integration-test project is generated."), now));
        stages.Add(Stage(request, 8, ValidationStages.Names[7], SecurityChecks(request.OutputPath, request.SolutionWasGenerated), now));
        stages.Add(Stage(request, 9, ValidationStages.Names[8],
            (ValidationStageStatus.Unimplemented, "No dependency audit is registered."), now));
        stages.Add(Stage(request, 10, ValidationStages.Names[9],
            unitTests.Status == ValidationStageStatus.Passed || unitTests.Status == ValidationStageStatus.Failed
                ? (ValidationStageStatus.Skipped, "Build validation was covered by unit-test execution.")
                : (ValidationStageStatus.Skipped, "No solution was available for a separate build."), now));
        stages.Add(Stage(request, 11, ValidationStages.Names[10], ArtifactValidation(request), now));

        return new ValidationReport
        {
            ProjectId = request.ProjectId,
            RunId = request.RunId,
            ReportVersion = 1,
            Stages = stages
        };
    }

    private static (ValidationStageStatus Status, string Detail) CodeQuality(ValidationEvaluationRequest request)
    {
        if (!request.SolutionWasGenerated || string.IsNullOrWhiteSpace(request.OutputPath) || !Directory.Exists(request.OutputPath))
        {
            return (ValidationStageStatus.Skipped, "Code-quality review requires generated output.");
        }

        var secrets = SecretScan.ScanDirectory(request.OutputPath);
        if (secrets.Count > 0)
        {
            return (ValidationStageStatus.Failed, "Code-quality review found secret-shaped content: " + string.Join(", ", secrets));
        }

        return (ValidationStageStatus.Passed,
            "Deterministic code-quality checks completed (secret markers). Model opinions are not treated as proof.");
    }

    private static (ValidationStageStatus Status, string Detail) RequirementCompleteness(IReadOnlyList<RequirementRecord> requirements)
    {
        if (requirements.Count == 0)
        {
            return (ValidationStageStatus.Failed, "No requirements were extracted.");
        }

        var explicitRows = requirements.Where(record => record.StatementStatus is null or StatementStatus.Explicit ||
                                                        record.StatementReview == StatementReviewState.Accepted).ToList();
        var missingKind = explicitRows.Where(record => record.UniversalKind is null).Select(record => record.RequirementKey).ToList();
        var unresolved = requirements.Where(record => record.StatementStatus == StatementStatus.Unresolved)
            .Select(record => record.RequirementKey).ToList();
        if (missingKind.Count > 0)
        {
            return (ValidationStageStatus.Failed,
                "Explicit statements missing universal kind: " + string.Join(", ", missingKind));
        }

        return (ValidationStageStatus.Passed,
            unresolved.Count == 0
                ? "Every recorded statement has a kind where required. No unresolved items."
                : "Unresolved items listed: " + string.Join(", ", unresolved));
    }

    private static (ValidationStageStatus Status, string Detail) ArchitectureConsistency(
        ArchitectureBlueprint? architecture,
        SolutionBlueprint? pilot,
        bool generated)
    {
        if (architecture is null && pilot is null)
        {
            return (ValidationStageStatus.Failed, "No blueprint was stored.");
        }

        if (architecture is not null)
        {
            if (!architecture.Ready && !architecture.Approved)
            {
                return (ValidationStageStatus.Failed, "Architecture blueprint is not ready.");
            }

            var unlabeled = architecture.Assumptions.Where(item => string.IsNullOrWhiteSpace(item)).ToList();
            if (unlabeled.Count > 0)
            {
                return (ValidationStageStatus.Failed, "An assumption was blank.");
            }

            if (generated && architecture.Modules.Count > 0 && architecture.NotGenerated.Count == 0 &&
                !architecture.SliceId.Equals(DotNetTechnologyPackInvestor(), StringComparison.OrdinalIgnoreCase) &&
                !architecture.SliceId.Equals(DotNetTechnologyPackScaffold(), StringComparison.OrdinalIgnoreCase))
            {
                return (ValidationStageStatus.Failed, "Generated modules must be named on the blueprint.");
            }

            return (ValidationStageStatus.Passed, "Blueprint assumptions are labelled and module claims are recorded.");
        }

        return (ValidationStageStatus.Passed, "Pilot SolutionBlueprint is present.");
    }

    private static (ValidationStageStatus Status, string Detail) DatabaseConsistency(
        ArchitectureBlueprint? architecture,
        SolutionBlueprint? pilot)
    {
        var sql = architecture?.Sql ?? pilot?.Sql ?? "";
        if (string.IsNullOrWhiteSpace(sql))
        {
            var domain = architecture?.DomainId ?? EodbDomainPack.DomainId;
            if (!domain.Equals(EodbDomainPack.DomainId, StringComparison.OrdinalIgnoreCase))
            {
                return (ValidationStageStatus.Skipped, "No SQL was generated for a non-EODB domain.");
            }

            return (ValidationStageStatus.Skipped, "No SQL was present on the blueprint.");
        }

        try
        {
            SqlSafety.EnsureCreateOnly(sql);
        }
        catch (Exception ex)
        {
            return (ValidationStageStatus.Failed, ex.Message);
        }

        if (architecture is not null &&
            !architecture.DomainId.Equals(EodbDomainPack.DomainId, StringComparison.OrdinalIgnoreCase) &&
            sql.Contains("investor_application", StringComparison.OrdinalIgnoreCase))
        {
            return (ValidationStageStatus.Failed, "Investor SQL must not appear for a non-EODB domain.");
        }

        return (ValidationStageStatus.Passed, "SQL is create-only and consistent with the domain.");
    }

    private static (ValidationStageStatus Status, string Detail) ApiContract(
        ArchitectureBlueprint? architecture,
        SolutionBlueprint? pilot,
        bool generated)
    {
        if (!generated)
        {
            return (ValidationStageStatus.Unimplemented, "No API routes were generated for this run.");
        }

        var endpoints = architecture?.Endpoints ?? pilot?.Endpoints ?? [];
        if (endpoints.Count == 0)
        {
            return (ValidationStageStatus.Failed, "Generated solution has no blueprint endpoints.");
        }

        return (ValidationStageStatus.Passed, $"Blueprint lists {endpoints.Count} endpoint(s).");
    }

    private static async Task<(ValidationStageStatus Status, string Detail)> UnitTestsAsync(
        ValidationEvaluationRequest request,
        CancellationToken cancellationToken)
    {
        if (!request.SolutionWasGenerated || string.IsNullOrWhiteSpace(request.OutputPath) || !Directory.Exists(request.OutputPath))
        {
            return (ValidationStageStatus.Skipped, "No generated solution was available for unit tests.");
        }

        if (!request.RunUnitTests)
        {
            return (ValidationStageStatus.Skipped, "Unit-test execution was not requested for this evaluation.");
        }

        var solution = Directory.GetFiles(request.OutputPath, "*.sln", SearchOption.TopDirectoryOnly).FirstOrDefault();
        if (solution is null)
        {
            return (ValidationStageStatus.Failed, "Generated output has no solution file.");
        }

        var start = new ProcessStartInfo
        {
            FileName = "dotnet",
            Arguments = $"test \"{solution}\" --nologo",
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = request.OutputPath
        };
        using var process = Process.Start(start) ?? throw new InvalidOperationException("Failed to start dotnet test.");
        var output = await process.StandardOutput.ReadToEndAsync(cancellationToken);
        var error = await process.StandardError.ReadToEndAsync(cancellationToken);
        await process.WaitForExitAsync(cancellationToken);
        if (process.ExitCode == 0)
        {
            return (ValidationStageStatus.Passed, "dotnet test exited 0.");
        }

        return (ValidationStageStatus.Failed, "dotnet test failed: " + Trim(output + error));
    }

    private static (ValidationStageStatus Status, string Detail) SecurityChecks(string? outputPath, bool generated)
    {
        if (!generated || string.IsNullOrWhiteSpace(outputPath) || !Directory.Exists(outputPath))
        {
            return (ValidationStageStatus.Skipped, "No generated tree was available for secret scanning.");
        }

        var findings = SecretScan.ScanDirectory(outputPath).ToList();
        return findings.Count == 0
            ? (ValidationStageStatus.Passed, "SecretScan found no secret-shaped content.")
            : (ValidationStageStatus.Failed, "SecretScan findings: " + string.Join(", ", findings));
    }

    private static (ValidationStageStatus Status, string Detail) ArtifactValidation(ValidationEvaluationRequest request)
    {
        if (!request.SolutionWasGenerated || string.IsNullOrWhiteSpace(request.OutputPath))
        {
            return (ValidationStageStatus.Unimplemented, "No generated artifact directory was produced.");
        }

        var output = Path.GetFullPath(request.OutputPath);
        if (!Directory.Exists(output))
        {
            return (ValidationStageStatus.Failed, "Generated path does not exist.");
        }

        if (!string.IsNullOrWhiteSpace(request.GeneratedRoot))
        {
            var root = Path.GetFullPath(request.GeneratedRoot).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
            if (!output.StartsWith(root, comparison))
            {
                return (ValidationStageStatus.Failed, "Generated path escapes the configured generated-projects root.");
            }
        }

        var hits = new List<string>();
        foreach (var file in Directory.EnumerateFiles(output, "*", SearchOption.AllDirectories))
        {
            if (file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase) ||
                file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase) ||
                file.Contains($"{Path.DirectorySeparatorChar}.git{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var relative = Path.GetRelativePath(output, file).Replace('\\', '/');
            // Provenance and blueprint JSON intentionally cite reference sources; they are not generated product code.
            if (relative.StartsWith("docs/", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var extension = Path.GetExtension(file);
            if (extension is not (".cs" or ".csproj" or ".razor" or ".sql" or ".md" or ".json"))
            {
                continue;
            }

            var text = File.ReadAllText(file);
            foreach (var name in ForbiddenNames)
            {
                if (!text.Contains(name, StringComparison.Ordinal))
                {
                    continue;
                }

                // Generated READMEs may list forbidden products only to state that they are excluded.
                var exclusionNoted = text.Contains("does not reference", StringComparison.OrdinalIgnoreCase) ||
                                     text.Contains("must not reference", StringComparison.OrdinalIgnoreCase) ||
                                     text.Contains("forbidden product names", StringComparison.OrdinalIgnoreCase);
                if (exclusionNoted)
                {
                    continue;
                }

                hits.Add($"{Path.GetFileName(file)}:{name}");
            }
        }

        return hits.Count == 0
            ? (ValidationStageStatus.Passed, "Generated tree is inside the root and contains no forbidden product names.")
            : (ValidationStageStatus.Failed, "Forbidden names found: " + string.Join(", ", hits.Distinct()));
    }

    private static ValidationResult Stage(
        ValidationEvaluationRequest request,
        int number,
        string name,
        (ValidationStageStatus Status, string Detail) result,
        DateTimeOffset now) =>
        new()
        {
            Id = Guid.NewGuid(),
            ProjectId = request.ProjectId,
            RunId = request.RunId,
            StageNumber = number,
            StageName = name,
            Status = result.Status,
            Detail = result.Detail,
            CreatedAt = now
        };

    private static string DotNetTechnologyPackInvestor() => "investor-application";

    private static string DotNetTechnologyPackScaffold() => "modular-monolith-scaffold";

    private static string Trim(string text) =>
        text.Length <= 400 ? text.Trim() : text.Trim()[..400];
}
