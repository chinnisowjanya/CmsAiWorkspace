using EodbFactory.Domain;
using EodbFactory.DomainPacks;
using EodbFactory.Generation;
using EodbFactory.Knowledge;
using EodbFactory.SourceIntelligence;
using Xunit;

namespace EodbFactory.Tests;

public class DomainPackTests
{
    [Fact]
    public void Eodb_pack_is_registered_as_established_1_0_0()
    {
        var registry = LoadProduction();
        var pack = registry.Require(EodbDomainPack.DomainId, EodbDomainPack.Version);
        Assert.Equal("eodb", pack.Manifest.DomainId);
        Assert.Equal("1.0.0", pack.Manifest.Version);
        Assert.Equal(DomainPackMaturity.Established, pack.Manifest.Maturity);
        Assert.Equal("Ease of Doing Business / Single Window", pack.Manifest.DisplayName);
        Assert.Contains("investor-application", pack.Manifest.Description);
        Assert.Equal(4, registry.List().Count);
        Assert.Contains(registry.List(), item => item.DomainId == "banking");
        Assert.Contains(registry.List(), item => item.DomainId == "healthcare");
        Assert.Contains(registry.List(), item => item.DomainId == "erp");
    }

    [Fact]
    public void Eodb_pack_metadata_points_at_existing_knowledge_files()
    {
        var pack = LoadProduction().Require("eodb", null);
        var root = FactoryRoot();
        Assert.Equal("knowledge-base/eodb-module-catalog.json", pack.Manifest.ModuleCatalogPath);
        Assert.Contains("control-plane/domain/sws-domain-glossary.md", pack.Manifest.GlossaryPaths);
        Assert.Contains("docs/investigation/EODB_COMMON_DOMAIN_ANALYSIS.md", pack.Manifest.DomainNotePaths);
        Assert.Equal("source-applications/manifest.json", pack.Manifest.ReferenceManifestPath);
        Assert.Contains(pack.ValidationRules, rule => rule.Id == "cite-state-specific");
        Assert.Contains(pack.Manifest.ForbiddenGeneratedNames, name => name == "TG-iPASS");
        Assert.All(pack.KnowledgeSources, source => Assert.True(File.Exists(Path.Combine(root, source.RelativePath.Replace('/', Path.DirectorySeparatorChar)))));
        var slice = Assert.Single(pack.Manifest.Slices);
        Assert.Equal("investor-application", slice.Id);
        Assert.Equal(DomainSliceStatus.Implemented, slice.Status);
    }

    [Fact]
    public void Pack_version_resolution_returns_the_requested_or_highest_version()
    {
        var directory = NewDirectory();
        try
        {
            WriteValid(Path.Combine(directory, "v1", "pack.json"), "1.0.0");
            WriteValid(Path.Combine(directory, "v2", "pack.json"), "1.1.0");
            var registry = DomainPackLoader.LoadDirectory(directory, FactoryRoot(), Catalog());
            Assert.Equal("1.1.0", registry.Find("eodb", null)!.Manifest.Version);
            Assert.Equal("1.0.0", registry.Find("eodb", "1.0.0")!.Manifest.Version);
            Assert.Null(registry.Find("eodb", "2.0.0"));
            Assert.Throws<InvalidOperationException>(() => registry.Find("eodb", "1.0"));
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    [Fact]
    public void Missing_pack_is_reported_and_does_not_substitute_eodb()
    {
        var registry = LoadProduction();
        Assert.NotNull(registry.Find("healthcare", null));
        Assert.NotNull(registry.Find("banking", "1.0.0"));
        Assert.Null(registry.Find("education", null));
        var missing = Assert.Throws<InvalidOperationException>(() => registry.Require("education", null));
        Assert.Contains("not a substitute", missing.Message);
        Assert.DoesNotContain("Ease of Doing Business", missing.Message);
        var wrongVersion = Assert.Throws<InvalidOperationException>(() => registry.Require("eodb", "9.0.0"));
        Assert.Contains("9.0.0", wrongVersion.Message);
        Assert.DoesNotContain("not a substitute", wrongVersion.Message);
    }

    [Fact]
    public void Duplicate_pack_identity_is_rejected()
    {
        var directory = NewDirectory();
        try
        {
            WriteValid(Path.Combine(directory, "a", "pack.json"), "1.0.0");
            WriteValid(Path.Combine(directory, "b", "pack.json"), "1.0.0");
            var error = Assert.Throws<InvalidOperationException>(() => DomainPackLoader.LoadDirectory(directory, FactoryRoot(), Catalog()));
            Assert.Contains("registered more than once", error.Message);
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    [Fact]
    public void Invalid_pack_manifests_are_rejected()
    {
        var malformed = NewDirectory();
        var badVersion = NewDirectory();
        var badMaturity = NewDirectory();
        var missingFile = NewDirectory();
        var escaping = NewDirectory();
        var unsupported = NewDirectory();
        try
        {
            File.WriteAllText(Path.Combine(malformed, "pack.json"), "{");
            var malformedError = Assert.Throws<InvalidOperationException>(() => DomainPackLoader.LoadDirectory(malformed, FactoryRoot(), Catalog()));
            Assert.Contains("malformed", malformedError.Message);

            File.WriteAllText(Path.Combine(badVersion, "pack.json"), """{ "domainId": "eodb", "version": "latest" }""");
            var versionError = Assert.Throws<InvalidOperationException>(() => DomainPackLoader.LoadDirectory(badVersion, FactoryRoot(), Catalog()));
            Assert.Contains("invalid version", versionError.Message);

            WriteValid(Path.Combine(badMaturity, "pack.json"), "1.0.0", maturity: "gold");
            var maturityError = Assert.Throws<InvalidOperationException>(() => DomainPackLoader.LoadDirectory(badMaturity, FactoryRoot(), Catalog()));
            Assert.Contains("invalid maturity", maturityError.Message);

            WriteValid(Path.Combine(missingFile, "pack.json"), "1.0.0", catalog: "knowledge-base/missing-catalogue.json");
            var missingError = Assert.Throws<InvalidOperationException>(() => DomainPackLoader.LoadDirectory(missingFile, FactoryRoot(), Catalog()));
            Assert.Contains("missing module-catalogue", missingError.Message);

            WriteValid(Path.Combine(escaping, "pack.json"), "1.0.0", catalog: "../outside.json");
            var escapeError = Assert.Throws<InvalidOperationException>(() => DomainPackLoader.LoadDirectory(escaping, FactoryRoot(), Catalog()));
            Assert.Contains("escapes the factory root", escapeError.Message);

            File.WriteAllText(Path.Combine(unsupported, "pack.json"), """{ "domainId": "education", "version": "1.0.0" }""");
            var unsupportedError = Assert.Throws<InvalidOperationException>(() => DomainPackLoader.LoadDirectory(unsupported, FactoryRoot(), Catalog()));
            Assert.Contains("displayName", unsupportedError.Message, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            Directory.Delete(malformed, true);
            Directory.Delete(badVersion, true);
            Directory.Delete(badMaturity, true);
            Directory.Delete(missingFile, true);
            Directory.Delete(escaping, true);
            Directory.Delete(unsupported, true);
        }
    }

    [Fact]
    public void Eodb_pack_resolves_the_existing_catalogue()
    {
        var pack = LoadProduction().Require("eodb", "1.0.0");
        Assert.Equal(13, pack.Modules.Count);
        var routing = Assert.Single(pack.Modules, module => module.Key == "approval-routing");
        Assert.Contains(routing.Sources, source => source.Symbol == "insertDepartmentProcess" && source.Note.Contains("not in Git", StringComparison.Ordinal));
        Assert.Contains(routing.Sources, source => source.Symbol == "SaveDeptWiseWizardAsync");
        var classification = pack.Classify("department-wise approval routing");
        Assert.NotNull(classification);
        Assert.Equal("approval-routing", classification.ModuleKey);
        Assert.Equal("common-eodb", classification.Label);
        var stateSpecific = pack.Classify("Road cutting permission must follow the local PWD flow.");
        Assert.Equal("state-specific", stateSpecific!.Label);
        Assert.Equal("road-cutting", stateSpecific.ModuleKey);
    }

    [Fact]
    public async Task Unsupported_domain_and_technology_do_not_call_the_investor_generator()
    {
        var probe = new ProbeGenerator();
        var healthcare = await InvestorGenerationAdmission.WriteIfAdmittedAsync(
            "healthcare", "dotnet", "investor-application", new SolutionBlueprint { Approved = true }, probe, CancellationToken.None);
        Assert.Equal(GenerationAdmissionStatus.Unimplemented, healthcare.Status);
        Assert.Contains("Unimplemented", healthcare.Reason);
        Assert.False(probe.Called);

        var java = await InvestorGenerationAdmission.WriteIfAdmittedAsync(
            "eodb", "java", "investor-application", new SolutionBlueprint { Approved = true }, probe, CancellationToken.None);
        Assert.Equal(GenerationAdmissionStatus.Unimplemented, java.Status);
        Assert.False(probe.Called);

        var admitted = InvestorGenerationAdmission.Evaluate("eodb", "dotnet", "investor-application");
        Assert.Equal(GenerationAdmissionStatus.Admitted, admitted.Status);
    }

    [Fact]
    public async Task Generated_project_is_not_overwritten()
    {
        var root = NewDirectory();
        try
        {
            var generator = new ProjectGenerator(root);
            var blueprint = new SolutionBlueprint
            {
                StateCode = "GATE",
                StateName = "Gate State",
                Approved = true,
                ImplementedSlice = "investor-application",
                Sql = DatabaseScript.InvestorApplication()
            };
            var first = await InvestorGenerationAdmission.WriteIfAdmittedAsync(
                "eodb", "dotnet", "investor-application", blueprint, generator, CancellationToken.None);
            Assert.Equal(GenerationAdmissionStatus.Admitted, first.Status);
            var readme = Path.Combine(first.OutputPath!, "README.md");
            var before = await File.ReadAllTextAsync(readme);
            var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
                InvestorGenerationAdmission.WriteIfAdmittedAsync(
                    "eodb", "dotnet", "investor-application", blueprint, generator, CancellationToken.None));
            Assert.Contains("will not overwrite", error.Message);
            Assert.Equal(before, await File.ReadAllTextAsync(readme));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public void Source_manifest_marks_every_reference_repository_read_only()
    {
        var manifest = FileSourceManifest.Load(Path.Combine(FactoryRoot(), "source-applications", "manifest.json"));
        Assert.Equal(6, manifest.Projects.Count);
        Assert.All(manifest.Projects, project => Assert.True(project.ReadOnly));
    }

    [Fact]
    public async Task Source_index_does_not_modify_the_reference_tree()
    {
        var root = NewDirectory();
        var file = Path.Combine(root, "Widget.cs");
        await File.WriteAllTextAsync(file, """
            namespace Sample;

            public sealed class Widget
            {
                public void Save()
                {
                }
            }
            """);
        var beforeFiles = Files(root);
        var beforeText = await File.ReadAllTextAsync(file);
        try
        {
            var indexer = new SourceCorpusIndexer(new CSharpSyntaxIndexer(), new IndexStore(), new SingleManifest(root));
            var result = await indexer.IndexAsync(new IndexRequest
            {
                ProjectKey = "SAMPLE",
                RelativeFiles = ["Widget.cs"],
                MaxFiles = 5
            }, CancellationToken.None);
            Assert.True(result.Symbols > 0);
            Assert.Equal(beforeFiles, Files(root));
            Assert.Equal(beforeText, await File.ReadAllTextAsync(file));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public void Domain_discovery_thresholds_are_configurable_and_not_a_detector()
    {
        var defaults = new DomainDiscoveryOptions();
        defaults.EnsureValid();
        Assert.Equal(0.75, defaults.ConfirmationThreshold);
        Assert.Equal(0.10, defaults.AlternativeMargin);

        var configured = new DomainDiscoveryOptions { ConfirmationThreshold = 0.8, AlternativeMargin = 0.2 };
        configured.EnsureValid();
        Assert.Equal(0.8, configured.ConfirmationThreshold);

        var invalid = new DomainDiscoveryOptions { ConfirmationThreshold = 1.5 };
        Assert.Throws<InvalidOperationException>(invalid.EnsureValid);
    }

    private static DomainPackRegistry LoadProduction() =>
        DomainPackLoader.LoadDirectory(Path.Combine(FactoryRoot(), "domains"), FactoryRoot(), Catalog());

    private static IModuleCatalog Catalog() =>
        ModuleCatalog.Load(Path.Combine(FactoryRoot(), "knowledge-base", "eodb-module-catalog.json"));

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

    private static string NewDirectory()
    {
        var path = Path.Combine(Path.GetTempPath(), "eodb-pack-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        return path;
    }

    private static string[] Files(string root) =>
        Directory.GetFiles(root, "*", SearchOption.AllDirectories).Select(Path.GetFullPath).OrderBy(path => path, StringComparer.OrdinalIgnoreCase).ToArray();

    private static void WriteValid(string path, string version, string maturity = "established", string catalog = "knowledge-base/eodb-module-catalog.json")
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, $$"""
            {
              "domainId": "eodb",
              "version": "{{version}}",
              "maturity": "{{maturity}}",
              "displayName": "Ease of Doing Business / Single Window",
              "description": "Test manifest for investor-application.",
              "moduleCatalogPath": "{{catalog}}",
              "classifications": [ "common-eodb", "state-specific", "department-specific", "new-functionality" ],
              "slices": [ { "id": "investor-application", "status": "implemented" } ],
              "forbiddenGeneratedNames": [ "TG-iPASS", "Nivesh Mitra", "Meghalaya", "TTAP", "TG Industries" ],
              "validationRules": [ { "id": "cite-state-specific", "description": "Cite state-specific matches." } ]
            }
            """);
    }

    private sealed class ProbeGenerator : IProjectGenerator
    {
        public bool Called { get; private set; }

        public Task<string> GenerateAsync(SolutionBlueprint blueprint, CancellationToken cancellationToken)
        {
            Called = true;
            return Task.FromResult("probe");
        }
    }

    private sealed class SingleManifest : ISourceManifest
    {
        public SingleManifest(string root) =>
            Projects =
            [
                new SourceProjectEntry
                {
                    Key = "SAMPLE",
                    DisplayName = "Sample",
                    RootPath = root,
                    GitCommit = "test",
                    ReadOnly = true
                }
            ];

        public IReadOnlyList<SourceProjectEntry> Projects { get; }

        public SourceProjectEntry? Find(string key) =>
            Projects.FirstOrDefault(project => project.Key.Equals(key, StringComparison.OrdinalIgnoreCase));
    }

    private sealed class IndexStore : IFactoryStore
    {
        public Task ReplaceIndexedAsync(string projectKey, IReadOnlyCollection<string>? exactPaths, string? pathPrefix, IReadOnlyList<KnowledgeChunk> chunks, IReadOnlyList<CodeSymbolRecord> symbols, CancellationToken cancellationToken) =>
            Task.CompletedTask;

        public Task AddAuditAsync(AuditEntry entry, CancellationToken cancellationToken) => Task.CompletedTask;

        public Task<FactoryProject> AddProjectAsync(FactoryProject project, CancellationToken cancellationToken) => Unused<FactoryProject>();
        public Task<FactoryProject?> GetProjectAsync(Guid id, CancellationToken cancellationToken) => Unused<FactoryProject?>();
        public Task<IReadOnlyList<FactoryProject>> ListProjectsAsync(CancellationToken cancellationToken) => Unused<IReadOnlyList<FactoryProject>>();
        public Task UpdateProjectAsync(FactoryProject project, CancellationToken cancellationToken) => Unused();
        public Task AddDocumentAsync(RequirementDocument document, CancellationToken cancellationToken) => Unused();
        public Task<IReadOnlyList<RequirementDocument>> ListDocumentsAsync(Guid projectId, CancellationToken cancellationToken) => Unused<IReadOnlyList<RequirementDocument>>();
        public Task SaveRequirementsAsync(Guid projectId, IReadOnlyList<RequirementRecord> requirements, IReadOnlyList<TraceLink> links, CancellationToken cancellationToken) => Unused();
        public Task<IReadOnlyList<RequirementRecord>> ListRequirementsAsync(Guid projectId, CancellationToken cancellationToken) => Unused<IReadOnlyList<RequirementRecord>>();
        public Task<IReadOnlyList<TraceLink>> ListTraceLinksAsync(Guid projectId, CancellationToken cancellationToken) => Unused<IReadOnlyList<TraceLink>>();
        public Task<RequirementRecord> ReviewStatementAsync(Guid projectId, string requirementKey, string decision, string? note, CancellationToken cancellationToken) => Unused<RequirementRecord>();
        public Task SaveRunAsync(OrchestrationRun run, IReadOnlyList<OrchestrationTask> tasks, CancellationToken cancellationToken) => Unused();
        public Task<OrchestrationRun?> GetRunAsync(Guid id, CancellationToken cancellationToken) => Unused<OrchestrationRun?>();
        public Task<IReadOnlyList<OrchestrationRun>> ListRunsAsync(Guid? projectId, CancellationToken cancellationToken) => Unused<IReadOnlyList<OrchestrationRun>>();
        public Task UpdateRunAsync(OrchestrationRun run, CancellationToken cancellationToken) => Unused();
        public Task<IReadOnlyList<OrchestrationTask>> GetTasksAsync(Guid runId, CancellationToken cancellationToken) => Unused<IReadOnlyList<OrchestrationTask>>();
        public Task<OrchestrationTask?> GetTaskAsync(Guid taskId, CancellationToken cancellationToken) => Unused<OrchestrationTask?>();
        public Task UpdateTaskAsync(OrchestrationTask task, CancellationToken cancellationToken) => Unused();
        public Task AddApprovalAsync(ApprovalRecord record, CancellationToken cancellationToken) => Unused();
        public Task<IReadOnlyList<ApprovalRecord>> ListApprovalsAsync(Guid projectId, CancellationToken cancellationToken) => Unused<IReadOnlyList<ApprovalRecord>>();
        public Task InvalidateApprovalsAsync(Guid projectId, IReadOnlyList<string> gates, CancellationToken cancellationToken) => Unused();
        public Task ReplaceValidationResultsAsync(Guid projectId, Guid runId, IReadOnlyList<ValidationResult> results, CancellationToken cancellationToken) => Unused();
        public Task<IReadOnlyList<ValidationResult>> ListValidationResultsAsync(Guid projectId, Guid? runId, CancellationToken cancellationToken) => Unused<IReadOnlyList<ValidationResult>>();
        public Task<IReadOnlyList<AuditEntry>> ListAuditsAsync(int limit, CancellationToken cancellationToken) => Unused<IReadOnlyList<AuditEntry>>();
        public Task AddAiUsageAsync(AiUsageEntry entry, CancellationToken cancellationToken) => Unused();
        public Task<IReadOnlyList<KnowledgeChunk>> ListChunksAsync(string? projectKey, CancellationToken cancellationToken) => Unused<IReadOnlyList<KnowledgeChunk>>();
        public Task SaveKnowledgeChunkAsync(KnowledgeChunk chunk, CancellationToken cancellationToken) => Unused();
        public Task<IReadOnlyList<CodeSymbolRecord>> ListSymbolsAsync(string? projectKey, string? name, CancellationToken cancellationToken) => Unused<IReadOnlyList<CodeSymbolRecord>>();
        public Task AddArtifactAsync(GeneratedArtifact artifact, CancellationToken cancellationToken) => Unused();
        public Task<IReadOnlyList<GeneratedArtifact>> ListArtifactsAsync(Guid projectId, CancellationToken cancellationToken) => Unused<IReadOnlyList<GeneratedArtifact>>();
        public Task SaveBlueprintAsync(BlueprintRecord record, CancellationToken cancellationToken) => Unused();
        public Task<BlueprintRecord?> GetBlueprintAsync(Guid projectId, CancellationToken cancellationToken) => Unused<BlueprintRecord?>();
        public Task AddReviewFindingAsync(ReviewFindingRecord finding, CancellationToken cancellationToken) => Unused();
        public Task<IReadOnlyList<ReviewFindingRecord>> ListReviewFindingsAsync(Guid projectId, Guid? runId, CancellationToken cancellationToken) => Unused<IReadOnlyList<ReviewFindingRecord>>();
        public Task AddCorrectionAttemptAsync(CorrectionAttemptRecord attempt, CancellationToken cancellationToken) => Unused();
        public Task<IReadOnlyList<CorrectionAttemptRecord>> ListCorrectionAttemptsAsync(Guid projectId, Guid? runId, CancellationToken cancellationToken) => Unused<IReadOnlyList<CorrectionAttemptRecord>>();
        public Task ReplaceIntegrationRequirementsAsync(Guid projectId, IReadOnlyList<IntegrationRequirementRecord> records, CancellationToken cancellationToken) => Unused();
        public Task<IReadOnlyList<IntegrationRequirementRecord>> ListIntegrationRequirementsAsync(Guid projectId, CancellationToken cancellationToken) => Unused<IReadOnlyList<IntegrationRequirementRecord>>();

        private static Task Unused() => throw new NotSupportedException("The indexer must not use this store method.");

        private static Task<T> Unused<T>() => throw new NotSupportedException("The indexer must not use this store method.");
    }
}
