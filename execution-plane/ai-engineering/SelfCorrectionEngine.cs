using System.Diagnostics;
using EodbFactory.Domain;

namespace EodbFactory.AiEngineering;

public sealed class SelfCorrectionEngine : ISelfCorrectionEngine
{
    public SelfCorrectionResult Apply(SelfCorrectionRequest request)
    {
        var limits = request.Limits ?? new CorrectionLimits();
        var proposal = request.Proposal ?? throw new ArgumentException("Correction proposal is required.");
        var attemptNumber = request.PriorAttempts + 1;

        if (attemptNumber > limits.MaxAttemptsPerGeneration)
        {
            return Limit(request, attemptNumber, "Correction retry limit reached.");
        }

        if (!proposal.Authorized)
        {
            return Reject(request, attemptNumber, "Correction was not authorized.");
        }

        if (proposal.RemovesTests)
        {
            return Reject(request, attemptNumber, "Corrections must not remove or disable failing tests to obtain a pass.");
        }

        if (proposal.ChangesArchitecture || proposal.ChangesRequirements || proposal.ChangesDomain || proposal.ChangesTechnology)
        {
            return Reject(request, attemptNumber, "Corrections cannot silently change architecture, requirements, domain, or technology.");
        }

        if (string.IsNullOrWhiteSpace(proposal.FailureEvidence))
        {
            return Reject(request, attemptNumber, "Corrections require actual build, test, or validation failure evidence.");
        }

        if (proposal.FilePatches.Count == 0)
        {
            return Reject(request, attemptNumber, "Correction proposal did not identify any files to modify.");
        }

        if (proposal.FilePatches.Count > limits.MaxFilesChangedPerCorrection)
        {
            return Reject(request, attemptNumber, "Correction exceeds max files changed per attempt.");
        }

        if (request.PriorFilesChanged + proposal.FilePatches.Count > limits.MaxTotalFilesChanged)
        {
            return Limit(request, attemptNumber, "Correction exceeds max total files changed.");
        }

        var root = Path.GetFullPath(request.GeneratedProjectRoot);
        var factoryRoot = Path.GetFullPath(request.FactoryGeneratedRoot);
        if (!root.StartsWith(factoryRoot, StringComparison.OrdinalIgnoreCase))
        {
            return Reject(request, attemptNumber, "Generated project root must remain inside the factory generated-projects directory.");
        }

        if (!Directory.Exists(root))
        {
            return Reject(request, attemptNumber, "Generated project root does not exist.");
        }

        var modified = new List<string>();
        long bytes = 0;
        foreach (var (relative, content) in proposal.FilePatches)
        {
            if (string.IsNullOrWhiteSpace(relative) ||
                relative.Contains("..", StringComparison.Ordinal) ||
                Path.IsPathRooted(relative))
            {
                return Reject(request, attemptNumber, $"Unsafe correction path rejected: '{relative}'.");
            }

            var full = Path.GetFullPath(Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar)));
            if (!full.StartsWith(root, StringComparison.OrdinalIgnoreCase))
            {
                return Reject(request, attemptNumber, $"Path escape rejected: '{relative}'.");
            }

            if (full.Contains($"{Path.DirectorySeparatorChar}source-applications{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase))
            {
                return Reject(request, attemptNumber, "Reference repository writes are rejected.");
            }

            bytes += content.Length;
            if (bytes > limits.MaxGeneratedOutputBytes)
            {
                return Reject(request, attemptNumber, "Correction exceeds max generated output size.");
            }

            Directory.CreateDirectory(Path.GetDirectoryName(full)!);
            File.WriteAllText(full, content);
            modified.Add(relative.Replace('\\', '/'));
        }

        var rebuildSucceeded = false;
        string? rebuildOutput = null;
        var rebuildExecuted = false;
        if (request.Rebuild)
        {
            rebuildExecuted = true;
            var sln = Directory.EnumerateFiles(root, "*.sln", SearchOption.TopDirectoryOnly).FirstOrDefault();
            if (sln is null)
            {
                return new SelfCorrectionResult
                {
                    Outcome = CorrectionOutcome.Failed,
                    AttemptNumber = attemptNumber,
                    ModifiedFiles = modified,
                    Detail = "Correction wrote files but no solution was found for rebuild.",
                    RebuildExecuted = true,
                    RebuildSucceeded = false,
                    Attempt = Audit(request, attemptNumber, CorrectionOutcome.Failed, "No solution for rebuild.")
                };
            }

            var psi = new ProcessStartInfo("dotnet", $"test \"{sln}\" --nologo")
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
                WorkingDirectory = root
            };
            using var process = Process.Start(psi) ?? throw new InvalidOperationException("Unable to start dotnet test.");
            if (!process.WaitForExit(limits.MaxBuildTestSeconds * 1000))
            {
                try { process.Kill(entireProcessTree: true); } catch { /* ignore */ }
                return new SelfCorrectionResult
                {
                    Outcome = CorrectionOutcome.Failed,
                    AttemptNumber = attemptNumber,
                    ModifiedFiles = modified,
                    Detail = "Rebuild exceeded configured timeout.",
                    RebuildExecuted = true,
                    RebuildSucceeded = false,
                    Attempt = Audit(request, attemptNumber, CorrectionOutcome.Failed, "Rebuild timeout.")
                };
            }

            rebuildOutput = (process.StandardOutput.ReadToEnd() + process.StandardError.ReadToEnd()).Trim();
            if (rebuildOutput.Length > 800)
            {
                rebuildOutput = rebuildOutput[..800];
            }

            rebuildSucceeded = process.ExitCode == 0;
        }

        var outcome = rebuildExecuted
            ? (rebuildSucceeded ? CorrectionOutcome.Applied : CorrectionOutcome.Failed)
            : CorrectionOutcome.Applied;

        return new SelfCorrectionResult
        {
            Outcome = outcome,
            AttemptNumber = attemptNumber,
            ModifiedFiles = modified,
            Detail = rebuildExecuted
                ? (rebuildSucceeded ? "Authorized correction applied and rebuild succeeded." : "Authorized correction applied but rebuild failed.")
                : "Authorized correction applied.",
            RebuildExecuted = rebuildExecuted,
            RebuildSucceeded = rebuildSucceeded,
            RebuildOutput = rebuildOutput,
            Attempt = Audit(request, attemptNumber, outcome, proposal.Description)
        };
    }

    private static SelfCorrectionResult Reject(SelfCorrectionRequest request, int attemptNumber, string detail) =>
        new()
        {
            Outcome = CorrectionOutcome.Rejected,
            AttemptNumber = attemptNumber,
            Detail = detail,
            Attempt = Audit(request, attemptNumber, CorrectionOutcome.Rejected, detail)
        };

    private static SelfCorrectionResult Limit(SelfCorrectionRequest request, int attemptNumber, string detail) =>
        new()
        {
            Outcome = CorrectionOutcome.LimitReached,
            AttemptNumber = attemptNumber,
            Detail = detail,
            Attempt = Audit(request, attemptNumber, CorrectionOutcome.LimitReached, detail)
        };

    private static CorrectionAttemptRecord Audit(
        SelfCorrectionRequest request,
        int attemptNumber,
        CorrectionOutcome outcome,
        string detail) =>
        new()
        {
            Id = Guid.NewGuid(),
            ProjectId = request.ProjectId,
            RunId = request.RunId,
            ProposalId = request.Proposal.ProposalId,
            AttemptNumber = attemptNumber,
            Actor = request.Actor,
            Detail = detail,
            Outcome = outcome,
            CorrelationId = request.CorrelationId,
            At = DateTimeOffset.UtcNow
        };
}
