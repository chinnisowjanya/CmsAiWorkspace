using EodbFactory.Domain;
using EodbFactory.Validation;

namespace EodbFactory.AiEngineering;

public sealed class CodeReviewService : ICodeReviewService
{
    private static readonly string[] UnsupportedPackages =
    [
        "System.Data.SqlClient",
        "Oracle.ManagedDataAccess",
        "MongoDB.Driver"
    ];

    public CodeReviewReport Review(CodeReviewRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.OutputPath) || !Directory.Exists(request.OutputPath))
        {
            return new CodeReviewReport
            {
                ReportId = Guid.NewGuid(),
                ProjectId = request.ProjectId,
                RunId = request.RunId,
                CorrelationId = request.CorrelationId,
                CreatedAt = DateTimeOffset.UtcNow,
                Findings =
                [
                    new CodeReviewFinding
                    {
                        FindingId = Guid.NewGuid(),
                        Severity = ReviewSeverity.High,
                        Category = "missing-implementation",
                        RelativePath = "",
                        Explanation = "Generated output path was missing; review could not inspect source files.",
                        Evidence = request.OutputPath,
                        SuggestedRemediation = "Generate under the approved write gate before review.",
                        ReviewStatus = "open"
                    }
                ]
            };
        }

        var findings = new List<CodeReviewFinding>();
        foreach (var file in Directory.EnumerateFiles(request.OutputPath, "*.*", SearchOption.AllDirectories))
        {
            var relative = Path.GetRelativePath(request.OutputPath, file).Replace('\\', '/');
            if (relative.Contains("/bin/", StringComparison.OrdinalIgnoreCase) ||
                relative.Contains("/obj/", StringComparison.OrdinalIgnoreCase) ||
                relative.StartsWith("bin/", StringComparison.OrdinalIgnoreCase) ||
                relative.StartsWith("obj/", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var info = new FileInfo(file);
            if (info.Length > 500_000 || !IsText(relative))
            {
                continue;
            }

            var text = File.ReadAllText(file);
            ScanSecrets(findings, relative, text);
            ScanUnsupportedPackages(findings, relative, text);
            ScanArchitecture(findings, relative, text, request.Architecture);
            ScanValidation(findings, relative, text);
        }

        ScanTraceability(findings, request);
        ScanPlanCoverage(findings, request);

        return new CodeReviewReport
        {
            ReportId = Guid.NewGuid(),
            ProjectId = request.ProjectId,
            RunId = request.RunId,
            CorrelationId = request.CorrelationId,
            AgentId = "security-review",
            FilesModified = false,
            SelfApprovedCorrection = false,
            Findings = findings,
            CreatedAt = DateTimeOffset.UtcNow
        };
    }

    private static void ScanSecrets(List<CodeReviewFinding> findings, string relative, string text)
    {
        var hits = SecretScan.ScanText(text);
        foreach (var hit in hits)
        {
            findings.Add(new CodeReviewFinding
            {
                FindingId = Guid.NewGuid(),
                Severity = ReviewSeverity.Critical,
                Category = "secrets-exposure",
                RelativePath = relative,
                Explanation = "Secret-shaped content was detected in generated source.",
                Evidence = hit,
                SuggestedRemediation = "Remove credentials and use configuration placeholders.",
                ReviewStatus = "open"
            });
        }
    }

    private static void ScanUnsupportedPackages(List<CodeReviewFinding> findings, string relative, string text)
    {
        if (!relative.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        foreach (var package in UnsupportedPackages)
        {
            if (text.Contains(package, StringComparison.OrdinalIgnoreCase))
            {
                findings.Add(new CodeReviewFinding
                {
                    FindingId = Guid.NewGuid(),
                    Severity = ReviewSeverity.High,
                    Category = "unsupported-technology",
                    RelativePath = relative,
                    Explanation = $"Package '{package}' is not an approved technology-pack capability.",
                    Evidence = package,
                    SuggestedRemediation = "Remove the package or register and implement a technology capability.",
                    ReviewStatus = "open"
                });
            }
        }
    }

    private static void ScanArchitecture(
        List<CodeReviewFinding> findings,
        string relative,
        string text,
        ArchitectureBlueprint? architecture)
    {
        if (architecture is null)
        {
            return;
        }

        if (architecture.DomainId.Equals("eodb", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        if (text.Contains("TG-iPASS", StringComparison.OrdinalIgnoreCase) ||
            text.Contains("Nivesh Mitra", StringComparison.OrdinalIgnoreCase))
        {
            findings.Add(new CodeReviewFinding
            {
                FindingId = Guid.NewGuid(),
                Severity = ReviewSeverity.Critical,
                Category = "architecture-consistency",
                RelativePath = relative,
                Explanation = "Generated output references a forbidden source-application product name.",
                Evidence = "forbidden-name",
                SuggestedRemediation = "Remove forbidden product references.",
                ReviewStatus = "open"
            });
        }
    }

    private static void ScanValidation(List<CodeReviewFinding> findings, string relative, string text)
    {
        if (!relative.EndsWith(".cs", StringComparison.OrdinalIgnoreCase) ||
            !relative.Contains("/Domain/", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        if (text.Contains("class ", StringComparison.Ordinal) &&
            !text.Contains("throw new", StringComparison.Ordinal) &&
            !text.Contains("ArgumentException", StringComparison.Ordinal) &&
            !text.Contains("IsNullOrWhiteSpace", StringComparison.Ordinal))
        {
            findings.Add(new CodeReviewFinding
            {
                FindingId = Guid.NewGuid(),
                Severity = ReviewSeverity.Medium,
                Category = "input-validation",
                RelativePath = relative,
                Explanation = "Domain type may lack explicit validation or argument guards.",
                Evidence = "no ArgumentException / IsNullOrWhiteSpace markers",
                SuggestedRemediation = "Add deterministic validation for required fields.",
                ReviewStatus = "open"
            });
        }
    }

    private static void ScanTraceability(List<CodeReviewFinding> findings, CodeReviewRequest request)
    {
        var manifestPath = Path.Combine(request.OutputPath, "generation-manifest.json");
        if (!File.Exists(manifestPath))
        {
            if (request.Architecture?.SliceId.Equals("investor-application", StringComparison.OrdinalIgnoreCase) == true)
            {
                return;
            }

            findings.Add(new CodeReviewFinding
            {
                FindingId = Guid.NewGuid(),
                Severity = ReviewSeverity.Medium,
                Category = "requirement-traceability",
                RelativePath = "generation-manifest.json",
                Explanation = "No generation manifest was found for requirement-to-code traceability.",
                Evidence = "missing manifest",
                SuggestedRemediation = "Emit generation-manifest.json for scaffold generations.",
                ReviewStatus = "open"
            });
            return;
        }

        var accepted = request.Requirements.Where(StatementAssessor.IsGenerationInput).Select(r => r.RequirementKey).ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (accepted.Count == 0)
        {
            return;
        }

        var manifest = File.ReadAllText(manifestPath);
        var missing = accepted.Where(key => !manifest.Contains(key, StringComparison.OrdinalIgnoreCase)).Take(5).ToList();
        if (missing.Count > 0)
        {
            findings.Add(new CodeReviewFinding
            {
                FindingId = Guid.NewGuid(),
                Severity = ReviewSeverity.High,
                Category = "requirement-traceability",
                RelativePath = "generation-manifest.json",
                Explanation = "Accepted requirements were not referenced in the generation manifest.",
                RequirementReference = string.Join(", ", missing),
                Evidence = "manifest omission",
                SuggestedRemediation = "Ensure each accepted requirement is traced or explicitly excluded with a reason.",
                ReviewStatus = "open"
            });
        }
    }

    private static void ScanPlanCoverage(List<CodeReviewFinding> findings, CodeReviewRequest request)
    {
        if (request.Plan is null)
        {
            return;
        }

        foreach (var component in request.Plan.Components.Where(item =>
                     item.GenerationStatus.Equals("planned", StringComparison.OrdinalIgnoreCase)))
        {
            foreach (var path in component.PlannedFilePaths.Where(p =>
                         !p.Contains('*') &&
                         !p.EndsWith('/') &&
                         !p.StartsWith("api:", StringComparison.OrdinalIgnoreCase)))
            {
                var full = Path.Combine(request.OutputPath, path.Replace('/', Path.DirectorySeparatorChar));
                if (!File.Exists(full) && !Directory.Exists(full))
                {
                    findings.Add(new CodeReviewFinding
                    {
                        FindingId = Guid.NewGuid(),
                        Severity = ReviewSeverity.Medium,
                        Category = "missing-implementation",
                        RelativePath = path,
                        Explanation = $"Planned component '{component.ComponentId}' path was not present after generation.",
                        Evidence = component.ComponentId,
                        SuggestedRemediation = "Regenerate under an approved plan or mark the component unsupported.",
                        ReviewStatus = "open"
                    });
                }
            }
        }
    }

    private static bool IsText(string relative) =>
        relative.EndsWith(".cs", StringComparison.OrdinalIgnoreCase) ||
        relative.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase) ||
        relative.EndsWith(".json", StringComparison.OrdinalIgnoreCase) ||
        relative.EndsWith(".md", StringComparison.OrdinalIgnoreCase) ||
        relative.EndsWith(".sql", StringComparison.OrdinalIgnoreCase);
}
