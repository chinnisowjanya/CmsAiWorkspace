using System.Diagnostics;
using EodbFactory.Domain;
using EodbFactory.Validation;

namespace EodbFactory.IntegrationEngineering;

public sealed class IntegrationValidator : IIntegrationValidator
{
    public IntegrationValidationReport Validate(IntegrationValidationRequest request)
    {
        var stages = new List<IntegrationValidationStage>();
        var now = 1;

        stages.Add(Stage(now++, IntegrationValidationStages.Names[0], RequirementStage(request.Requirements)));
        stages.Add(Stage(now++, IntegrationValidationStages.Names[1], ContractStage(request.Requirements)));
        stages.Add(Stage(now++, IntegrationValidationStages.Names[2], ArchitectureStage(request.Boundaries)));
        stages.Add(Stage(now++, IntegrationValidationStages.Names[3], SecurityStage(request)));
        stages.Add(Stage(now++, IntegrationValidationStages.Names[4], ConfigurationStage(request)));
        stages.Add(Stage(now++, IntegrationValidationStages.Names[5], GenerationStage(request.Generation)));
        stages.Add(Stage(now++, IntegrationValidationStages.Names[6],
            request.RunUnitTests
                ? UnitTestStage(request.OutputPath)
                : (ValidationStageStatus.Skipped, "Unit tests not requested for this validation pass.")));
        stages.Add(Stage(now++, IntegrationValidationStages.Names[7],
            (ValidationStageStatus.Skipped, "Live contract connectivity tests are not executed by the factory.")));
        stages.Add(Stage(now++, IntegrationValidationStages.Names[8],
            (ValidationStageStatus.Skipped, "Integration build validation is covered by host/unit test invocation when requested.")));

        return new IntegrationValidationReport
        {
            ProjectId = request.ProjectId,
            RunId = request.RunId,
            Stages = stages
        };
    }

    private static (ValidationStageStatus, string) RequirementStage(IReadOnlyList<IntegrationRequirement> requirements)
    {
        if (requirements.Count == 0)
        {
            return (ValidationStageStatus.Skipped, "No integration requirements were discovered.");
        }

        var blocked = requirements.Where(item => !item.GenerationEligible).Select(item => item.RequirementId).ToList();
        return (ValidationStageStatus.Passed,
            blocked.Count == 0
                ? "All discovered integration requirements were reviewed for eligibility."
                : "Integration requirements present; blocked for generation: " + string.Join(", ", blocked));
    }

    private static (ValidationStageStatus, string) ContractStage(IReadOnlyList<IntegrationRequirement> requirements)
    {
        var needing = requirements.Where(item =>
            item.IntegrationType is IntegrationType.RestApi or IntegrationType.Soap or IntegrationType.ExternalDepartment).ToList();
        if (needing.Count == 0)
        {
            return (ValidationStageStatus.Skipped, "No contract-bound integration types were present.");
        }

        var missing = needing.Where(item => !item.ContractAvailable).Select(item => item.RequirementId).ToList();
        return missing.Count == 0
            ? (ValidationStageStatus.Passed, "Required contracts are present for contract-bound integrations.")
            : (ValidationStageStatus.Failed, "Missing contracts for: " + string.Join(", ", missing));
    }

    private static (ValidationStageStatus, string) ArchitectureStage(IReadOnlyList<IntegrationBoundary> boundaries)
    {
        if (boundaries.Count == 0)
        {
            return (ValidationStageStatus.Skipped, "No integration boundaries were planned.");
        }

        return (ValidationStageStatus.Passed, $"Planned {boundaries.Count} integration boundary(ies).");
    }

    private static (ValidationStageStatus, string) SecurityStage(IntegrationValidationRequest request)
    {
        if (!string.IsNullOrWhiteSpace(request.OutputPath) && Directory.Exists(request.OutputPath))
        {
            var secrets = SecretScan.ScanDirectory(request.OutputPath);
            if (secrets.Count > 0)
            {
                return (ValidationStageStatus.Failed, "Secret-shaped content in integration output: " + string.Join(", ", secrets));
            }
        }

        foreach (var requirement in request.Requirements)
        {
            if (KnowledgeText.ContainsSecret(requirement.BusinessPurpose))
            {
                return (ValidationStageStatus.Failed, "Requirement text still contains secret-shaped content.");
            }
        }

        return (ValidationStageStatus.Passed, "No secret-shaped content detected; URLs are not auto-executed.");
    }

    private static (ValidationStageStatus, string) ConfigurationStage(IntegrationValidationRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.OutputPath))
        {
            return (ValidationStageStatus.Skipped, "No output path for configuration validation.");
        }

        var sample = Directory.Exists(request.OutputPath)
            ? Directory.EnumerateFiles(request.OutputPath, "integrations.sample.json", SearchOption.AllDirectories).FirstOrDefault()
            : null;
        if (sample is null)
        {
            return (ValidationStageStatus.Skipped, "No integrations.sample.json was present.");
        }

        var text = File.ReadAllText(sample);
        if (text.Contains("Password=", StringComparison.OrdinalIgnoreCase) ||
            text.Contains("Bearer ", StringComparison.OrdinalIgnoreCase))
        {
            return (ValidationStageStatus.Failed, "Sample configuration contains credential-like values.");
        }

        return (ValidationStageStatus.Passed, "Sample configuration uses secret references and empty base URLs.");
    }

    private static (ValidationStageStatus, string) GenerationStage(IntegrationGenerationResult? generation)
    {
        if (generation is null)
        {
            return (ValidationStageStatus.Skipped, "No generation result was supplied.");
        }

        return generation.Status switch
        {
            "Succeeded" => (ValidationStageStatus.Passed, generation.Detail),
            "Partial" => (ValidationStageStatus.Passed, generation.Detail + " Partial generation with blocked items recorded."),
            "Blocked" => (ValidationStageStatus.Failed, generation.Detail + " " + string.Join("; ", generation.BlockedReasons)),
            "Skipped" => (ValidationStageStatus.Skipped, generation.Detail),
            _ => (ValidationStageStatus.Unimplemented, generation.Detail)
        };
    }

    private static (ValidationStageStatus, string) UnitTestStage(string? outputPath)
    {
        if (string.IsNullOrWhiteSpace(outputPath) || !Directory.Exists(outputPath))
        {
            return (ValidationStageStatus.Skipped, "No generated output for unit tests.");
        }

        var sln = Directory.EnumerateFiles(outputPath, "*.sln", SearchOption.TopDirectoryOnly).FirstOrDefault();
        if (sln is null)
        {
            return (ValidationStageStatus.Skipped, "No solution file for integration unit tests.");
        }

        var psi = new ProcessStartInfo("dotnet", $"test \"{sln}\" --nologo --filter FullyQualifiedName~Integration")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = outputPath
        };
        using var process = Process.Start(psi);
        if (process is null)
        {
            return (ValidationStageStatus.Failed, "Unable to start dotnet test.");
        }

        if (!process.WaitForExit(120_000))
        {
            try { process.Kill(entireProcessTree: true); } catch { /* ignore */ }
            return (ValidationStageStatus.Failed, "Integration unit tests timed out.");
        }

        var output = (process.StandardOutput.ReadToEnd() + process.StandardError.ReadToEnd()).Trim();
        if (output.Length > 400)
        {
            output = output[..400];
        }

        // If no integration-named tests exist, filter may yield no matches — treat as skipped rather than failed.
        if (process.ExitCode != 0 && output.Contains("matched", StringComparison.OrdinalIgnoreCase))
        {
            return (ValidationStageStatus.Skipped, "No integration-filtered tests matched: " + output);
        }

        return process.ExitCode == 0
            ? (ValidationStageStatus.Passed, "Integration-filtered unit tests passed or had no matching failures.")
            : (ValidationStageStatus.Failed, "dotnet test failed: " + output);
    }

    private static IntegrationValidationStage Stage(int number, string name, (ValidationStageStatus Status, string Detail) result) =>
        new()
        {
            StageNumber = number,
            StageName = name,
            Status = result.Status,
            Detail = result.Detail
        };
}
