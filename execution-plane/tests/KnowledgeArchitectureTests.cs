using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using EodbFactory.Agents;
using EodbFactory.Context;
using EodbFactory.Domain;
using EodbFactory.Infrastructure;
using EodbFactory.Knowledge;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EodbFactory.Tests;

public class KnowledgeArchitectureTests
{
    [Fact]
    public void Knowledge_class_rejects_an_unknown_value_and_keeps_missing_metadata_null()
    {
        Assert.Equal(KnowledgeClass.Document, KnowledgeClassParser.Parse("Document"));
        Assert.Equal(KnowledgeClass.Domain, KnowledgeClassParser.Parse("Domain"));
        Assert.Equal(KnowledgeClass.Implementation, KnowledgeClassParser.Parse("Implementation"));
        Assert.Equal(KnowledgeClass.Technology, KnowledgeClassParser.Parse("Technology"));
        Assert.Throws<ArgumentException>(() => KnowledgeClassParser.Parse("Gold"));
        Assert.Null(KnowledgeClassParser.ParseStored(null));
        Assert.Null(KnowledgeClassParser.ParseStored(""));
        Assert.Equal(KnowledgeClass.Implementation, KnowledgeClassParser.Effective(null));
        Assert.Equal(0, ContextSize.Tokens(0));
        Assert.Equal(1, ContextSize.Tokens(1));
        Assert.Equal(1, ContextSize.Tokens(4));
        Assert.Equal(2, ContextSize.Tokens(5));
    }

    [Fact]
    public void Agent_context_permissions_follow_the_agent_and_do_not_grant_every_class()
    {
        Assert.Equal(16, AgentCatalogLoader.RequiredIds.Length);
        foreach (var id in AgentCatalogLoader.RequiredIds)
        {
            var classes = AgentKnowledgeAccess.ClassesFor(id);
            Assert.NotEmpty(classes);
            Assert.True(classes.Distinct().Count() < 4);
        }

        Assert.Equal([KnowledgeClass.Document], AgentKnowledgeAccess.ClassesFor("domain-discovery"));
        Assert.DoesNotContain(KnowledgeClass.Implementation, AgentKnowledgeAccess.ClassesFor("solution-architect"));
        Assert.DoesNotContain(KnowledgeClass.Implementation, AgentKnowledgeAccess.ClassesFor("platform.project-generator"));
        Assert.Contains(KnowledgeClass.Technology, AgentKnowledgeAccess.ClassesFor("platform.project-generator"));
        Assert.Empty(AgentKnowledgeAccess.ClassesFor("all-knowledge"));
    }

    [Fact]
    public async Task Retrieval_keeps_keyword_embedding_hybrid_rank_dedup_and_provenance()
    {
        var store = new ChunkStore();
        var catalog = new NoteCatalog();
        var search = new HybridKnowledgeSearch(store, catalog);
        var hybridText = "investor registration portal";
        store.Chunks.Add(Chunk("hybrid", hybridText, embed: true, projectKey: "SAMPLE", symbol: "Register", path: "src/Register.cs", start: 4, end: 9));
        store.Chunks.Add(Chunk("keyword", hybridText, embed: false, projectKey: "SAMPLE", symbol: "KeywordOnly", path: "src/Keyword.cs"));
        store.Chunks.Add(Chunk("embedding", "zzzz unrelated", embedFrom: hybridText, projectKey: "SAMPLE", symbol: "Embedded", path: "src/Embedded.cs"));
        store.Chunks.Add(Chunk("duplicate", hybridText, embed: true, projectKey: "SAMPLE", symbol: "Register", path: "src/Register.cs", start: 4, end: 9));
        store.Chunks.Add(Chunk("old", "investor registration retired", embed: true, projectKey: "SAMPLE", symbol: "Retired", path: "src/Old.cs", state: "superseded"));
        store.Chunks.Add(Chunk("absolute", "investor registration portal", embed: true, projectKey: "SAMPLE", symbol: "Hidden", path: @"D:\secret\hidden.cs"));

        var hits = await search.SearchAsync(new KnowledgeQuery { Text = hybridText, Limit = 20 }, CancellationToken.None);
        var register = Assert.Single(hits, hit => hit.Symbol == "Register");
        Assert.Equal("hybrid", register.RetrievalMethod);
        Assert.Equal("index", register.Origin);
        Assert.Equal(KnowledgeClassParser.Format(KnowledgeClass.Implementation), register.KnowledgeClass);
        Assert.Equal(4, register.StartLine);
        Assert.Equal(9, register.EndLine);
        Assert.False(string.IsNullOrWhiteSpace(register.ContentHash));
        Assert.True(register.Score >= hits.Single(hit => hit.Symbol == "KeywordOnly").Score);
        Assert.Contains(hits, hit => hit.Symbol == "KeywordOnly" && hit.RetrievalMethod == "keyword");
        Assert.Contains(hits, hit => hit.Symbol == "Embedded" && hit.RetrievalMethod == "embedding");
        Assert.DoesNotContain(hits, hit => hit.Symbol == "Retired");
        Assert.Contains(hits, hit => hit.Symbol == "Hidden" && hit.Path == "hidden.cs");
        Assert.DoesNotContain(hits, hit => hit.Path.Contains(':'));
        Assert.All(hits, hit => Assert.False(string.IsNullOrWhiteSpace(hit.Reason)));
        Assert.Empty(await search.SearchAsync(new KnowledgeQuery { Text = " " }, CancellationToken.None));
        Assert.Empty(await search.SearchAsync(new KnowledgeQuery
        {
            Text = "zzzz-no-such-token",
            KnowledgeClass = KnowledgeClass.Document,
            FactoryProjectId = Guid.NewGuid()
        }, CancellationToken.None));
    }

    [Fact]
    public async Task Retrieval_isolates_project_domain_technology_repository_and_legacy_class()
    {
        var store = new ChunkStore();
        var search = new HybridKnowledgeSearch(store, new NoteCatalog());
        var projectA = Guid.NewGuid();
        var projectB = Guid.NewGuid();
        store.Chunks.Add(Document("kphase5 project alpha private memorandum", projectA, "a.md"));
        store.Chunks.Add(Document("kphase5 project beta private memorandum", projectB, "b.md"));
        var legacyChunk = Chunk("legacy", "legacy implementation fragment", embed: true, projectKey: "SAMPLE", symbol: "LegacyMethod");
        legacyChunk.KnowledgeClass = null;
        store.Chunks.Add(legacyChunk);
        store.Chunks.Add(Chunk("other", "other repository fragment", embed: true, projectKey: "OTHER", symbol: "OtherMethod"));
        store.Chunks.Add(Technology("dotnet", "minimal API pattern for this factory"));
        store.Chunks.Add(Technology("java", "spring boot pattern for another stack"));

        var alpha = await search.SearchAsync(new KnowledgeQuery
        {
            Text = "private memorandum",
            KnowledgeClass = KnowledgeClass.Document,
            FactoryProjectId = projectA
        }, CancellationToken.None);
        Assert.Contains(alpha, hit => hit.Snippet.Contains("alpha", StringComparison.Ordinal));
        Assert.DoesNotContain(alpha, hit => hit.Snippet.Contains("beta", StringComparison.Ordinal));
        Assert.All(alpha, hit => Assert.Equal("Document", hit.KnowledgeClass));
        Assert.DoesNotContain(alpha, hit => hit.Origin == "catalog");

        var legacy = await search.SearchAsync(new KnowledgeQuery
        {
            Text = "legacy implementation fragment",
            KnowledgeClass = KnowledgeClass.Implementation,
            RepositoryKeys = ["SAMPLE"]
        }, CancellationToken.None);
        var legacyHit = Assert.Single(legacy);
        Assert.Equal("Implementation", legacyHit.KnowledgeClass);
        Assert.Equal("index", legacyHit.Origin);
        Assert.Equal("LegacyMethod", legacyHit.Symbol);
        Assert.Null(legacyHit.GitCommit);

        Assert.Empty(await search.SearchAsync(new KnowledgeQuery
        {
            Text = "implementation fragment",
            KnowledgeClass = KnowledgeClass.Implementation,
            RepositoryKeys = []
        }, CancellationToken.None));

        var technology = await search.SearchAsync(new KnowledgeQuery
        {
            Text = "pattern",
            KnowledgeClass = KnowledgeClass.Technology,
            TechnologyId = "dotnet"
        }, CancellationToken.None);
        Assert.Contains(technology, hit => hit.TechnologyId == "dotnet");
        Assert.DoesNotContain(technology, hit => hit.TechnologyId == "java" || hit.KnowledgeClass == "Domain");

        var eodb = await search.SearchAsync(new KnowledgeQuery
        {
            Text = "department approval routing",
            KnowledgeClass = KnowledgeClass.Domain,
            DomainPackId = "eodb",
            DomainPackVersion = "1.0.0"
        }, CancellationToken.None);
        Assert.Contains(eodb, hit => hit.Origin == "catalog" && hit.Symbol == "insertDepartmentProcess" && hit.RetrievalMethod == "catalog");
        Assert.Contains(eodb, hit => hit.Origin == "catalog" && hit.StartLine is null && hit.GitCommit is null);

        Assert.Empty(await search.SearchAsync(new KnowledgeQuery
        {
            Text = "department approval routing",
            KnowledgeClass = KnowledgeClass.Domain,
            DomainPackId = "healthcare",
            RequireConfirmedDomain = true
        }, CancellationToken.None));
        Assert.Empty(await search.SearchAsync(new KnowledgeQuery
        {
            Text = "department approval routing",
            KnowledgeClass = KnowledgeClass.Domain,
            RequireConfirmedDomain = true
        }, CancellationToken.None));
    }

    [Fact]
    public async Task Context_assembly_filters_by_agent_domain_budget_conflict_and_secret()
    {
        var requirements = new RequirementStore();
        var search = new ScriptedSearch();
        var discovery = new ScriptedDiscovery();
        var assembler = new ContextAssembler(search, requirements, discovery, new ContextBudgetOptions { MaxCharacters = 8000 });
        var projectId = Guid.NewGuid();
        requirements.Requirements.Add(Fact(projectId, "REQ-1", "The investor shall register.", StatementStatus.Explicit));
        requirements.Requirements.Add(Fact(projectId, "REQ-2", "Fees should be reasonable etc.", StatementStatus.Unresolved));
        requirements.Requirements.Add(Fact(projectId, "REQ-3", "It is recommended that the office keep a paper copy.", StatementStatus.Suggested));
        requirements.Requirements.Add(Fact(projectId, "REQ-4", "Password=hunter2 must never be copied.", StatementStatus.Explicit));

        var sized = await assembler.AssembleAsync(new ContextRequest
        {
            ProjectId = projectId,
            AgentId = "solution-architect",
            TaskText = "investor",
            UsePilotEodbScope = true
        }, CancellationToken.None);
        Assert.NotEqual(Guid.Empty, sized.Id);
        Assert.Equal(ContextSize.TokenEstimate, sized.TokenEstimate);
        Assert.Equal(ContextSize.Tokens(sized.UsedCharacters), sized.EstimatedTokens);
        Assert.Contains(sized.ApprovedFacts, fact => fact.RequirementKey == "REQ-1" && fact.Approved);
        Assert.Contains(sized.Unresolved, fact => fact.RequirementKey == "REQ-2" && fact.Unresolved && !fact.Approved);
        Assert.Contains(sized.NotApproved, fact => fact.RequirementKey == "REQ-3" && !fact.Approved);
        Assert.Contains(sized.NotApproved, fact => fact.RequirementKey == "REQ-4" && fact.Text == "[redacted]");
        Assert.DoesNotContain("hunter2", FactoryJson.Serialize(sized), StringComparison.Ordinal);
        Assert.Equal("eodb", sized.DomainPackId);
        Assert.Equal(0, discovery.Reads);
        Assert.Contains(search.Queries, query => query.KnowledgeClass == KnowledgeClass.Document && query.FactoryProjectId == projectId);
        Assert.DoesNotContain(search.Queries, query => query.KnowledgeClass == KnowledgeClass.Implementation);

        search.Queries.Clear();
        discovery.Current = null;
        var unconfirmed = await assembler.AssembleAsync(new ContextRequest
        {
            ProjectId = projectId,
            AgentId = "business-analyst",
            TaskText = "department approval routing",
            UsePilotEodbScope = false
        }, CancellationToken.None);
        Assert.Null(unconfirmed.DomainPackId);
        Assert.Contains(unconfirmed.Exclusions, item => item.Reason.Contains("not confirmed", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(search.Queries, query => query.KnowledgeClass == KnowledgeClass.Domain);
        Assert.Equal(1, discovery.Reads);

        search.Queries.Clear();
        discovery.Current = new DomainDiscoveryView
        {
            ConfirmationStatus = ConfirmationStatus.Confirmed,
            ConfirmedPackId = "healthcare",
            ConfirmedPackVersion = "1.0.0"
        };
        var healthcare = await assembler.AssembleAsync(new ContextRequest
        {
            ProjectId = projectId,
            AgentId = "business-analyst",
            TaskText = "patient records",
            UsePilotEodbScope = false
        }, CancellationToken.None);
        Assert.Equal("healthcare", healthcare.DomainPackId);
        Assert.Equal("1.0.0", healthcare.DomainPackVersion);
        Assert.Contains(search.Queries, query => query.DomainPackId == "healthcare");
        Assert.DoesNotContain(search.Queries, query => query.DomainPackId == "eodb");

        search.Hits.Add(new SearchHit { Origin = "index", KnowledgeClass = "Domain", Symbol = "FeeRule", Path = "eodb", Snippet = "The computed fee is waived.", Score = 0.9, ChunkId = Guid.NewGuid() });
        search.Hits.Add(new SearchHit { Origin = "index", KnowledgeClass = "Domain", Symbol = "FeeRule", Path = "eodb", Snippet = "The computed fee is doubled.", Score = 0.8, ChunkId = Guid.NewGuid() });
        search.Hits.Add(new SearchHit { Origin = "index", KnowledgeClass = "Domain", Symbol = "FeeRule", Path = "eodb", Snippet = "The computed fee is waived.", Score = 0.7, ChunkId = Guid.NewGuid() });
        discovery.Current = new DomainDiscoveryView
        {
            ConfirmationStatus = ConfirmationStatus.Confirmed,
            ConfirmedPackId = "eodb",
            ConfirmedPackVersion = "1.0.0"
        };
        var conflict = await assembler.AssembleAsync(new ContextRequest
        {
            ProjectId = projectId,
            AgentId = "business-analyst",
            TaskText = "computed fee",
            UsePilotEodbScope = false
        }, CancellationToken.None);
        Assert.Equal("eodb", conflict.DomainPackId);
        Assert.Equal("1.0.0", conflict.DomainPackVersion);
        Assert.Equal(2, conflict.Evidence.Count(hit => hit.Symbol == "FeeRule"));
        var disagreement = Assert.Single(conflict.Conflicts);
        Assert.Equal("FeeRule", disagreement.Symbol);
        Assert.Contains("disagree", disagreement.Note, StringComparison.OrdinalIgnoreCase);

        var discoveryContext = await assembler.AssembleAsync(new ContextRequest
        {
            ProjectId = projectId,
            AgentId = "domain-discovery",
            TaskText = "single-window",
            UsePilotEodbScope = false
        }, CancellationToken.None);
        Assert.Equal(["Document"], discoveryContext.PermittedClasses);
        Assert.DoesNotContain(discoveryContext.Evidence, hit => hit.KnowledgeClass is "Implementation" or "Domain");

        search.Queries.Clear();
        var source = await assembler.AssembleAsync(new ContextRequest
        {
            ProjectId = projectId,
            AgentId = "source-discovery",
            TaskText = "method",
            RepositoryKeys = ["SAMPLE"]
        }, CancellationToken.None);
        Assert.Contains(search.Queries, query => query.KnowledgeClass == KnowledgeClass.Implementation && query.RepositoryKeys is not null && query.RepositoryKeys.Contains("SAMPLE"));
        Assert.DoesNotContain(source.PermittedClasses, item => item == "Technology");

        var tight = await assembler.AssembleAsync(new ContextRequest
        {
            ProjectId = projectId,
            AgentId = "solution-architect",
            TaskText = "investor",
            MaxCharacters = 20,
            UsePilotEodbScope = true
        }, CancellationToken.None);
        Assert.Empty(tight.ApprovedFacts);
        Assert.Empty(tight.Evidence);
        Assert.Contains(tight.Exclusions, item => item.Category == "budget" && item.Count > 0);
        Assert.True(tight.UsedCharacters <= tight.BudgetCharacters);

        var generator = await assembler.AssembleAsync(new ContextRequest
        {
            ProjectId = projectId,
            AgentId = "platform.project-generator",
            TaskText = "investor"
        }, CancellationToken.None);
        Assert.DoesNotContain(generator.PermittedClasses, item => item == "Implementation");
        Assert.DoesNotContain(generator.ApprovedFacts, fact => fact.StatementStatus == "Suggested");
        Assert.Contains(generator.Unresolved, fact => fact.RequirementKey == "REQ-2");
        Assert.Contains(generator.Exclusions, item => item.Category == "statement");
    }

    [Fact]
    public async Task Fresh_sqlite_and_phase4_chunk_migration_keep_existing_rows()
    {
        var fresh = Path.Combine(Path.GetTempPath(), "eodb-knowledge-" + Guid.NewGuid().ToString("N") + ".db");
        var legacy = Path.Combine(Path.GetTempPath(), "eodb-knowledge-legacy-" + Guid.NewGuid().ToString("N") + ".db");
        try
        {
            var chunkId = Guid.NewGuid();
            await using (var db = new FactoryDbContext(Options(fresh)))
            {
                await db.Database.EnsureCreatedAsync();
                await KnowledgeChunkSchema.ApplyAsync(db, CancellationToken.None);
                db.Chunks.Add(new KnowledgeChunk
                {
                    Id = chunkId,
                    ProjectKey = "",
                    RelativePath = "note.md",
                    Kind = "technology",
                    Text = "Use the minimal API pattern.",
                    EmbeddingJson = "[]",
                    KnowledgeClass = KnowledgeClass.Technology,
                    TechnologyId = "dotnet"
                });
                await db.SaveChangesAsync();
            }

            await using (var reading = new FactoryDbContext(Options(fresh)))
            {
                var stored = await reading.Chunks.SingleAsync();
                Assert.Equal(chunkId, stored.Id);
                Assert.Equal(KnowledgeClass.Technology, stored.KnowledgeClass);
                Assert.Null(stored.GitCommit);
                Assert.Null(stored.FactoryProjectId);
                Assert.Null(stored.StartLine);
                Assert.Equal("dotnet", stored.TechnologyId);
            }

            var requirementId = Guid.NewGuid();
            var legacyChunkId = Guid.NewGuid();
            await using (var db = new FactoryDbContext(Options(legacy)))
            {
                await db.Database.EnsureCreatedAsync();
                db.Requirements.Add(new RequirementRecord
                {
                    Id = requirementId,
                    ProjectId = Guid.NewGuid(),
                    RequirementKey = "REQ-OLD-0001",
                    Text = "The investor shall register with name, email and mobile before applying.",
                    Classification = "common-eodb",
                    ModuleKey = "investor-registration",
                    SourceDocument = "legacy.md",
                    SourceLocator = "line 4",
                    StatementStatus = StatementStatus.Explicit,
                    UniversalKind = UniversalKind.Functional,
                    DomainPackId = "eodb",
                    DomainPackVersion = "1.0.0",
                    DomainLabel = "common-eodb"
                });
                await db.SaveChangesAsync();
                await db.Database.ExecuteSqlRawAsync("DROP TABLE \"Chunks\"");
                await db.Database.ExecuteSqlRawAsync("""
                    CREATE TABLE "Chunks" (
                        "Id" TEXT NOT NULL CONSTRAINT "PK_Chunks" PRIMARY KEY,
                        "ProjectKey" TEXT NOT NULL,
                        "RelativePath" TEXT NOT NULL,
                        "Symbol" TEXT NULL,
                        "Kind" TEXT NOT NULL,
                        "StartLine" INTEGER NULL,
                        "EndLine" INTEGER NULL,
                        "GitCommit" TEXT NULL,
                        "Text" TEXT NOT NULL,
                        "EmbeddingJson" TEXT NOT NULL
                    )
                    """);
                await db.Database.ExecuteSqlInterpolatedAsync($"""
                    INSERT INTO "Chunks" ("Id", "ProjectKey", "RelativePath", "Symbol", "Kind", "StartLine", "EndLine", "GitCommit", "Text", "EmbeddingJson")
                    VALUES ({legacyChunkId.ToString()}, {"LEGACY"}, {"src/Legacy.cs"}, {"LegacyMethod"}, {"Method"}, {3}, {9}, {"abc123"}, {"legacy implementation text"}, {"[]"})
                    """);
                await KnowledgeChunkSchema.ApplyAsync(db, CancellationToken.None);
                await KnowledgeChunkSchema.ApplyAsync(db, CancellationToken.None);
            }

            await using (var reading = new FactoryDbContext(Options(legacy)))
            {
                var requirement = await reading.Requirements.SingleAsync();
                Assert.Equal(requirementId, requirement.Id);
                Assert.Equal(StatementStatus.Explicit, requirement.StatementStatus);
                Assert.Equal(UniversalKind.Functional, requirement.UniversalKind);
                Assert.Equal("common-eodb", requirement.DomainLabel);
                Assert.Equal("line 4", requirement.SourceLocator);
                var chunk = await reading.Chunks.SingleAsync();
                Assert.Equal(legacyChunkId, chunk.Id);
                Assert.Null(chunk.KnowledgeClass);
                Assert.Equal("legacy implementation text", chunk.Text);
                Assert.Equal("abc123", chunk.GitCommit);
                Assert.Equal(KnowledgeClass.Implementation, KnowledgeClassParser.Effective(chunk.KnowledgeClass));
            }

            var postgres = KnowledgeChunkSchema.AddColumnSql("Npgsql.EntityFrameworkCore.PostgreSQL", "KnowledgeClass");
            Assert.Contains("ALTER TABLE \"Chunks\"", postgres, StringComparison.Ordinal);
            Assert.Contains("ADD COLUMN IF NOT EXISTS", postgres, StringComparison.Ordinal);
            Assert.DoesNotContain("DROP", postgres, StringComparison.OrdinalIgnoreCase);
            var sqlite = KnowledgeChunkSchema.AddColumnSql("Microsoft.EntityFrameworkCore.Sqlite", "ContentHash");
            Assert.Contains("ALTER TABLE \"Chunks\" ADD COLUMN \"ContentHash\" TEXT NULL", sqlite, StringComparison.Ordinal);
            Assert.Throws<InvalidOperationException>(() => KnowledgeChunkSchema.AddColumnSql("Sqlite", "StatementStatus"));
        }
        finally
        {
            TryDelete(fresh);
            TryDelete(legacy);
        }
    }

    private static KnowledgeChunk Chunk(string name, string text, bool embed = false, string? embedFrom = null, string projectKey = "", string? symbol = null, string path = "src/File.cs", int? start = null, int? end = null, string? state = "active")
    {
        var vectorSource = embedFrom ?? (embed ? text : null);
        return new KnowledgeChunk
        {
            Id = Guid.NewGuid(),
            ProjectKey = projectKey,
            RelativePath = path,
            Symbol = symbol ?? name,
            Kind = "Method",
            StartLine = start,
            EndLine = end,
            Text = text,
            EmbeddingJson = vectorSource is null ? "[]" : FactoryJson.Serialize(DeterministicEmbedding.Embed(vectorSource)),
            KnowledgeClass = KnowledgeClass.Implementation,
            SourceType = "repository",
            ContentHash = KnowledgeText.Sha256(text),
            RecordState = state
        };
    }

    private static KnowledgeChunk Document(string text, Guid projectId, string name) => new()
    {
        Id = Guid.NewGuid(),
        ProjectKey = "",
        RelativePath = name,
        Kind = "document",
        Text = text,
        EmbeddingJson = FactoryJson.Serialize(DeterministicEmbedding.Embed(text)),
        KnowledgeClass = KnowledgeClass.Document,
        FactoryProjectId = projectId.ToString("D"),
        DocumentName = name,
        Locator = "line 1",
        ContentHash = KnowledgeText.Sha256(text),
        RecordState = "active",
        SourceType = "document"
    };

    private static KnowledgeChunk Technology(string id, string text) => new()
    {
        Id = Guid.NewGuid(),
        ProjectKey = "",
        RelativePath = id,
        Kind = "technology",
        Text = text,
        EmbeddingJson = FactoryJson.Serialize(DeterministicEmbedding.Embed(text)),
        KnowledgeClass = KnowledgeClass.Technology,
        TechnologyId = id,
        ContentHash = KnowledgeText.Sha256(text),
        RecordState = "active",
        SourceType = "technology"
    };

    private static RequirementRecord Fact(Guid projectId, string key, string text, StatementStatus status) => new()
    {
        Id = Guid.NewGuid(),
        ProjectId = projectId,
        RequirementKey = key,
        Text = text,
        Classification = "common-eodb",
        SourceDocument = "srs.md",
        SourceLocator = "line 1",
        StatementStatus = status
    };

    private static DbContextOptions<FactoryDbContext> Options(string path) =>
        new DbContextOptionsBuilder<FactoryDbContext>().UseSqlite($"Data Source={path}").Options;

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (IOException)
        {
        }
    }

    private sealed class NoteCatalog : IModuleCatalog
    {
        private readonly EodbModule _module = new()
        {
            Key = "investor-registration",
            Name = "Investor registration",
            Sources =
            [
                new EodbModuleSource
                {
                    ProjectKey = "NIVESH_MITRA",
                    Path = "notes/register.cs",
                    Symbol = "insertDepartmentProcess",
                    Note = "department approval routing"
                }
            ]
        };

        public IReadOnlyList<EodbModule> Modules => [_module];

        public EodbModule? Find(string key) => _module.Key == key ? _module : null;

        public IReadOnlyList<ModuleMatch> Match(string text, int limit = 3) =>
            text.Contains("approval", StringComparison.OrdinalIgnoreCase)
                ? [new ModuleMatch { Module = _module, Score = 1 }]
                : [];
    }

    private sealed class ScriptedSearch : IKnowledgeSearch
    {
        public List<KnowledgeQuery> Queries { get; } = [];
        public List<SearchHit> Hits { get; } = [];

        public Task<IReadOnlyList<SearchHit>> SearchAsync(KnowledgeQuery query, CancellationToken cancellationToken)
        {
            Queries.Add(query);
            var wanted = query.KnowledgeClass is null ? null : KnowledgeClassParser.Format(query.KnowledgeClass.Value);
            var matches = Hits.Where(hit => wanted is null || hit.KnowledgeClass == wanted).ToList();
            return Task.FromResult<IReadOnlyList<SearchHit>>(matches);
        }
    }

    private sealed class ScriptedDiscovery : IDomainDiscoveryService
    {
        public DomainDiscoveryView? Current { get; set; }
        public int Reads { get; private set; }

        public Task<DomainDiscoveryView?> GetCurrentAsync(Guid projectId, CancellationToken cancellationToken)
        {
            Reads++;
            return Task.FromResult(Current);
        }

        public Task<DomainDiscoveryView> StartAsync(Guid projectId, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<DomainDiscoveryView> ConfirmAsync(Guid projectId, Guid discoveryId, string? domainId, string? actor, string? note, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<DomainDiscoveryView> RejectAsync(Guid projectId, Guid discoveryId, string? actor, string? note, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<DomainDiscoveryView> ReassessAsync(Guid projectId, Guid discoveryId, string? actor, string? note, CancellationToken cancellationToken) => throw new NotSupportedException();
    }

    private class ThrowingStore : IFactoryStore
    {
        public virtual Task<FactoryProject> AddProjectAsync(FactoryProject project, CancellationToken cancellationToken) => throw new NotSupportedException();
        public virtual Task<FactoryProject?> GetProjectAsync(Guid id, CancellationToken cancellationToken) => throw new NotSupportedException();
        public virtual Task<IReadOnlyList<FactoryProject>> ListProjectsAsync(CancellationToken cancellationToken) => throw new NotSupportedException();
        public virtual Task UpdateProjectAsync(FactoryProject project, CancellationToken cancellationToken) => throw new NotSupportedException();
        public virtual Task AddDocumentAsync(RequirementDocument document, CancellationToken cancellationToken) => throw new NotSupportedException();
        public virtual Task<IReadOnlyList<RequirementDocument>> ListDocumentsAsync(Guid projectId, CancellationToken cancellationToken) => throw new NotSupportedException();
        public virtual Task SaveRequirementsAsync(Guid projectId, IReadOnlyList<RequirementRecord> requirements, IReadOnlyList<TraceLink> links, CancellationToken cancellationToken) => throw new NotSupportedException();
        public virtual Task<IReadOnlyList<RequirementRecord>> ListRequirementsAsync(Guid projectId, CancellationToken cancellationToken) => throw new NotSupportedException();
        public virtual Task<IReadOnlyList<TraceLink>> ListTraceLinksAsync(Guid projectId, CancellationToken cancellationToken) => throw new NotSupportedException();
        public virtual Task<RequirementRecord> ReviewStatementAsync(Guid projectId, string requirementKey, string decision, string? note, CancellationToken cancellationToken) => throw new NotSupportedException();
        public virtual Task SaveRunAsync(OrchestrationRun run, IReadOnlyList<OrchestrationTask> tasks, CancellationToken cancellationToken) => throw new NotSupportedException();
        public virtual Task<OrchestrationRun?> GetRunAsync(Guid id, CancellationToken cancellationToken) => throw new NotSupportedException();
        public virtual Task<IReadOnlyList<OrchestrationRun>> ListRunsAsync(Guid? projectId, CancellationToken cancellationToken) => throw new NotSupportedException();
        public virtual Task UpdateRunAsync(OrchestrationRun run, CancellationToken cancellationToken) => throw new NotSupportedException();
        public virtual Task<IReadOnlyList<OrchestrationTask>> GetTasksAsync(Guid runId, CancellationToken cancellationToken) => throw new NotSupportedException();
        public virtual Task<OrchestrationTask?> GetTaskAsync(Guid taskId, CancellationToken cancellationToken) => throw new NotSupportedException();
        public virtual Task UpdateTaskAsync(OrchestrationTask task, CancellationToken cancellationToken) => throw new NotSupportedException();
        public virtual Task AddApprovalAsync(ApprovalRecord record, CancellationToken cancellationToken) => throw new NotSupportedException();
        public virtual Task<IReadOnlyList<ApprovalRecord>> ListApprovalsAsync(Guid projectId, CancellationToken cancellationToken) => throw new NotSupportedException();
        public virtual Task InvalidateApprovalsAsync(Guid projectId, IReadOnlyList<string> gates, CancellationToken cancellationToken) => throw new NotSupportedException();
        public virtual Task ReplaceValidationResultsAsync(Guid projectId, Guid runId, IReadOnlyList<ValidationResult> results, CancellationToken cancellationToken) => throw new NotSupportedException();
        public virtual Task<IReadOnlyList<ValidationResult>> ListValidationResultsAsync(Guid projectId, Guid? runId, CancellationToken cancellationToken) => throw new NotSupportedException();
        public virtual Task AddAuditAsync(AuditEntry entry, CancellationToken cancellationToken) => throw new NotSupportedException();
        public virtual Task<IReadOnlyList<AuditEntry>> ListAuditsAsync(int limit, CancellationToken cancellationToken) => throw new NotSupportedException();
        public virtual Task AddAiUsageAsync(AiUsageEntry entry, CancellationToken cancellationToken) => throw new NotSupportedException();
        public virtual Task ReplaceIndexedAsync(string projectKey, IReadOnlyCollection<string>? exactPaths, string? pathPrefix, IReadOnlyList<KnowledgeChunk> chunks, IReadOnlyList<CodeSymbolRecord> symbols, CancellationToken cancellationToken) => throw new NotSupportedException();
        public virtual Task<IReadOnlyList<KnowledgeChunk>> ListChunksAsync(string? projectKey, CancellationToken cancellationToken) => throw new NotSupportedException();
        public virtual Task SaveKnowledgeChunkAsync(KnowledgeChunk chunk, CancellationToken cancellationToken) => throw new NotSupportedException();
        public virtual Task<IReadOnlyList<CodeSymbolRecord>> ListSymbolsAsync(string? projectKey, string? name, CancellationToken cancellationToken) => throw new NotSupportedException();
        public virtual Task AddArtifactAsync(GeneratedArtifact artifact, CancellationToken cancellationToken) => throw new NotSupportedException();
        public virtual Task<IReadOnlyList<GeneratedArtifact>> ListArtifactsAsync(Guid projectId, CancellationToken cancellationToken) => throw new NotSupportedException();
        public virtual Task SaveBlueprintAsync(BlueprintRecord record, CancellationToken cancellationToken) => throw new InvalidOperationException("Context bundles are not stored.");
        public virtual Task<BlueprintRecord?> GetBlueprintAsync(Guid projectId, CancellationToken cancellationToken) => throw new NotSupportedException();
        public virtual Task AddReviewFindingAsync(ReviewFindingRecord finding, CancellationToken cancellationToken) => throw new NotSupportedException();
        public virtual Task<IReadOnlyList<ReviewFindingRecord>> ListReviewFindingsAsync(Guid projectId, Guid? runId, CancellationToken cancellationToken) => throw new NotSupportedException();
        public virtual Task AddCorrectionAttemptAsync(CorrectionAttemptRecord attempt, CancellationToken cancellationToken) => throw new NotSupportedException();
        public virtual Task<IReadOnlyList<CorrectionAttemptRecord>> ListCorrectionAttemptsAsync(Guid projectId, Guid? runId, CancellationToken cancellationToken) => throw new NotSupportedException();
        public virtual Task ReplaceIntegrationRequirementsAsync(Guid projectId, IReadOnlyList<IntegrationRequirementRecord> records, CancellationToken cancellationToken) => throw new NotSupportedException();
        public virtual Task<IReadOnlyList<IntegrationRequirementRecord>> ListIntegrationRequirementsAsync(Guid projectId, CancellationToken cancellationToken) => throw new NotSupportedException();
    }

    private sealed class ChunkStore : ThrowingStore
    {
        public List<KnowledgeChunk> Chunks { get; } = [];

        public override Task<IReadOnlyList<KnowledgeChunk>> ListChunksAsync(string? projectKey, CancellationToken cancellationToken)
        {
            IEnumerable<KnowledgeChunk> rows = Chunks;
            if (!string.IsNullOrWhiteSpace(projectKey))
            {
                rows = rows.Where(chunk => chunk.ProjectKey == projectKey);
            }

            return Task.FromResult<IReadOnlyList<KnowledgeChunk>>(rows.ToList());
        }
    }

    private sealed class RequirementStore : ThrowingStore
    {
        public List<RequirementRecord> Requirements { get; } = [];

        public override Task<IReadOnlyList<RequirementRecord>> ListRequirementsAsync(Guid projectId, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<RequirementRecord>>(Requirements.Where(record => record.ProjectId == projectId).ToList());
    }
}

[Collection("factory")]
public class KnowledgeApiTests
{
    private readonly FactoryWebApp _app;

    public KnowledgeApiTests(FactoryWebApp app) => _app = app;

    [Fact]
    public async Task Api_isolates_documents_domains_technology_and_context()
    {
        var client = _app.CreateClient();
        var projectA = await CreateProjectAsync(client, "KA");
        var projectB = await CreateProjectAsync(client, "KB");
        var created = await PostJsonAsync(client, $"/api/projects/{projectA}/knowledge", new
        {
            knowledgeClass = "Document",
            text = "kphase5 project alpha private memorandum",
            documentName = "alpha.md",
            locator = "line 1"
        });
        Assert.Equal("created", created.GetProperty("action").GetString());
        Assert.Equal("Document", created.GetProperty("knowledgeClass").GetString());
        await PostJsonAsync(client, $"/api/projects/{projectB}/knowledge", new
        {
            knowledgeClass = "Document",
            text = "kphase5 project beta private memorandum",
            documentName = "beta.md",
            locator = "line 1"
        });

        var alpha = await client.GetFromJsonAsync<List<JsonElement>>($"/api/knowledge/search?q=private%20memorandum&knowledgeClass=Document&factoryProjectId={projectA}");
        Assert.Contains(alpha!, hit => hit.GetProperty("snippet").GetString()!.Contains("alpha", StringComparison.Ordinal));
        Assert.DoesNotContain(alpha!, hit => hit.GetProperty("snippet").GetString()!.Contains("beta", StringComparison.Ordinal));
        Assert.All(alpha!, hit => Assert.Equal(projectA.ToString("D"), hit.GetProperty("factoryProjectId").GetString()));
        var alphaBody = FactoryJson.Serialize(alpha);
        Assert.DoesNotContain("uploads", alphaBody, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(@":\", alphaBody, StringComparison.Ordinal);

        var replaced = await PostJsonAsync(client, $"/api/projects/{projectA}/knowledge", new
        {
            knowledgeClass = "Document",
            text = "kphase5 project alpha revised memorandum",
            documentName = "alpha.md",
            locator = "line 1"
        });
        Assert.Equal("superseded", replaced.GetProperty("action").GetString());
        var revised = await client.GetFromJsonAsync<List<JsonElement>>($"/api/knowledge/search?q=kphase5%20project%20alpha&knowledgeClass=Document&factoryProjectId={projectA}");
        Assert.Contains(revised!, hit => hit.GetProperty("snippet").GetString()!.Contains("revised", StringComparison.Ordinal));
        Assert.DoesNotContain(revised!, hit => hit.GetProperty("snippet").GetString()!.Contains("private memorandum", StringComparison.Ordinal));

        await PostJsonAsync(client, $"/api/projects/{projectA}/knowledge", new
        {
            knowledgeClass = "Technology",
            text = "kphase5 dotnet minimal API pattern",
            technologyId = "dotnet",
            technologyVersion = "1.0.0"
        });
        var rejectedJava = await client.PostAsJsonAsync($"/api/projects/{projectA}/knowledge", new
        {
            knowledgeClass = "Technology",
            text = "kphase5 java spring pattern",
            technologyId = "java",
            technologyVersion = "1.0.0"
        });
        Assert.Equal(System.Net.HttpStatusCode.BadRequest, rejectedJava.StatusCode);
        var rejectedVersion = await client.PostAsJsonAsync($"/api/projects/{projectA}/knowledge", new
        {
            knowledgeClass = "Technology",
            text = "kphase5 invalid technology version",
            technologyId = "dotnet",
            technologyVersion = "10"
        });
        Assert.Equal(System.Net.HttpStatusCode.BadRequest, rejectedVersion.StatusCode);
        var dotnet = await client.GetFromJsonAsync<List<JsonElement>>("/api/knowledge/search?q=kphase5&knowledgeClass=Technology&technologyId=dotnet&technologyVersion=1.0.0");
        Assert.Contains(dotnet!, hit => hit.GetProperty("technologyId").GetString() == "dotnet" && hit.GetProperty("technologyVersion").GetString() == "1.0.0");
        Assert.DoesNotContain(dotnet!, hit => hit.GetProperty("knowledgeClass").GetString() == "Domain" || hit.GetProperty("technologyId").GetString() == "java");
        Assert.Contains(dotnet!, hit => hit.GetProperty("gitCommit").ValueKind == JsonValueKind.Null && hit.GetProperty("startLine").ValueKind == JsonValueKind.Null);

        var eodb = await client.GetFromJsonAsync<List<JsonElement>>("/api/knowledge/search?q=department-wise%20approval%20routing&knowledgeClass=Domain&domainPackId=eodb&domainPackVersion=1.0.0");
        Assert.Contains(eodb!, hit => hit.GetProperty("origin").GetString() == "catalog" && hit.GetProperty("symbol").GetString() == "insertDepartmentProcess" && hit.GetProperty("knowledgeClass").GetString() == "Domain" && hit.GetProperty("retrievalMethod").GetString() == "catalog");
        var healthcareEodbPhrase = await client.GetFromJsonAsync<List<JsonElement>>("/api/knowledge/search?q=single-window%20investor%20registration&knowledgeClass=Domain&domainPackId=healthcare&requireConfirmedDomain=true");
        Assert.DoesNotContain(healthcareEodbPhrase!, hit => (hit.GetProperty("snippet").GetString() ?? "").Contains("single-window", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(healthcareEodbPhrase!, hit => hit.GetProperty("origin").GetString() == "catalog");
        var healthcareOwn = await client.GetFromJsonAsync<List<JsonElement>>("/api/knowledge/search?q=patient%20registration&knowledgeClass=Domain&domainPackId=healthcare&domainPackVersion=1.0.0&requireConfirmedDomain=true");
        Assert.Contains(healthcareOwn!, hit => hit.GetProperty("domainPackId").GetString() == "healthcare");
        var unconfirmed = await client.GetStringAsync("/api/knowledge/search?q=department-wise%20approval%20routing&knowledgeClass=Domain&requireConfirmedDomain=true");
        Assert.Equal("[]", unconfirmed.Trim());

        var invalid = await client.GetAsync("/api/knowledge/search?q=investor&knowledgeClass=Gold");
        Assert.Equal(System.Net.HttpStatusCode.BadRequest, invalid.StatusCode);
        var secret = await client.PostAsJsonAsync($"/api/projects/{projectA}/knowledge", new { knowledgeClass = "Document", text = "Password=kphase5secret", documentName = "secret.md" });
        Assert.Equal(System.Net.HttpStatusCode.BadRequest, secret.StatusCode);
        var leaked = await client.GetStringAsync($"/api/knowledge/search?q=kphase5secret&knowledgeClass=Document&factoryProjectId={projectA}");
        Assert.DoesNotContain("kphase5secret", leaked, StringComparison.Ordinal);

        var healthcarePack = await client.PostAsJsonAsync($"/api/projects/{projectA}/knowledge", new { knowledgeClass = "Domain", text = "Patient records stay in the hospital for Phase9 isolation.", domainPackId = "healthcare", domainPackVersion = "1.0.0", symbol = "phase9-hc-note" });
        Assert.True(healthcarePack.IsSuccessStatusCode, await healthcarePack.Content.ReadAsStringAsync());
        var educationPack = await client.PostAsJsonAsync($"/api/projects/{projectA}/knowledge", new { knowledgeClass = "Domain", text = "Student enrollment stays in the school.", domainPackId = "education", domainPackVersion = "1.0.0" });
        Assert.Equal(System.Net.HttpStatusCode.BadRequest, educationPack.StatusCode);

        using var form = new MultipartFormDataContent();
        form.Add(new ByteArrayContent(Encoding.UTF8.GetBytes("kphase5documentline is long enough to exceed a tiny context budget when the assembler refuses to cut a citation in half.\nPassword=kphase5ingest\n")), "file", "ingest.md");
        var upload = await client.PostAsync($"/api/projects/{projectA}/documents", form);
        var uploadBody = await upload.Content.ReadAsStringAsync();
        Assert.True(upload.IsSuccessStatusCode, uploadBody);
        var storedPath = JsonDocument.Parse(uploadBody).RootElement.GetProperty("storedPath").GetString() ?? "";
        var ingest = await PostJsonAsync(client, $"/api/projects/{projectA}/knowledge/documents", new { });
        Assert.True(ingest.GetProperty("created").GetInt32() >= 1);
        Assert.True(ingest.GetProperty("skippedSecrets").GetInt32() >= 1);
        var ingested = await client.GetStringAsync($"/api/knowledge/search?q=kphase5documentline&knowledgeClass=Document&factoryProjectId={projectA}");
        Assert.Contains("ingest.md", ingested, StringComparison.Ordinal);
        Assert.Contains("line ", ingested, StringComparison.Ordinal);
        Assert.DoesNotContain(storedPath, ingested, StringComparison.Ordinal);
        Assert.DoesNotContain("kphase5ingest", ingested, StringComparison.Ordinal);

        var blocked = await PostJsonAsync(client, $"/api/projects/{projectB}/context", new { agentId = "solution-architect", taskText = "department-wise approval routing" });
        Assert.Contains(blocked.GetProperty("exclusions").EnumerateArray(), item => item.GetProperty("reason").GetString()!.Contains("not confirmed", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(blocked.GetProperty("evidence").EnumerateArray(), hit => hit.GetProperty("origin").GetString() == "catalog");
        Assert.Equal("ceil(characters / 4)", blocked.GetProperty("tokenEstimate").GetString());

        await UploadAsync(client, projectB, "The investor shall register through the single-window portal.");
        var discovery = await PostJsonAsync(client, $"/api/projects/{projectB}/domain-discovery", new { });
        var confirmed = await PostJsonAsync(client, $"/api/projects/{projectB}/domain-discovery/{discovery.GetProperty("id").GetGuid()}/confirm", new { domainId = "eodb", actor = "Reviewer" });
        Assert.Equal("Confirmed", confirmed.GetProperty("confirmationStatus").GetString());
        var allowed = await PostJsonAsync(client, $"/api/projects/{projectB}/context", new { agentId = "business-analyst", taskText = "department-wise approval routing" });
        Assert.Equal("eodb", allowed.GetProperty("domainPackId").GetString());
        Assert.Equal("1.0.0", allowed.GetProperty("domainPackVersion").GetString());
        Assert.Contains(allowed.GetProperty("evidence").EnumerateArray(), hit => hit.GetProperty("origin").GetString() == "catalog");

        var discoveryAgent = await PostJsonAsync(client, $"/api/projects/{projectB}/context", new { agentId = "domain-discovery", taskText = "single-window" });
        Assert.Equal("Document", Assert.Single(discoveryAgent.GetProperty("permittedClasses").EnumerateArray()).GetString());
        Assert.DoesNotContain(discoveryAgent.GetProperty("evidence").EnumerateArray(), hit => hit.GetProperty("knowledgeClass").GetString() is "Implementation" or "Domain");

        var budget = await PostJsonAsync(client, $"/api/projects/{projectA}/context", new { agentId = "requirement-extraction", taskText = "kphase5documentline", maxCharacters = 80 });
        Assert.True(budget.GetProperty("usedCharacters").GetInt32() <= budget.GetProperty("budgetCharacters").GetInt32());
        Assert.Contains(budget.GetProperty("exclusions").EnumerateArray(), item => item.GetProperty("category").GetString() == "budget");
        Assert.Empty(budget.GetProperty("evidence").EnumerateArray());

        var denied = await client.PostAsJsonAsync($"/api/projects/{projectA}/context", new { agentId = "all-knowledge", taskText = "investor" });
        Assert.Equal(System.Net.HttpStatusCode.BadRequest, denied.StatusCode);

        var open = await client.PostAsJsonAsync("/mcp", new { jsonrpc = "2.0", id = 7, method = "tools/call", @params = new { name = "search_source_code", arguments = new { query = "department-wise approval routing" } } });
        var openBody = await open.Content.ReadAsStringAsync();
        Assert.Contains("insertDepartmentProcess", openBody, StringComparison.Ordinal);
        var closed = await client.PostAsJsonAsync("/mcp", new { jsonrpc = "2.0", id = 8, method = "tools/call", @params = new { name = "search_source_code", arguments = new { query = "department-wise approval routing", knowledgeClass = "Domain", domainPackId = "healthcare", requireConfirmedDomain = true } } });
        var closedBody = await closed.Content.ReadAsStringAsync();
        Assert.DoesNotContain("insertDepartmentProcess", closedBody, StringComparison.Ordinal);
    }

    private static async Task<Guid> CreateProjectAsync(HttpClient client, string state)
    {
        var created = await client.PostAsJsonAsync("/api/projects", new { name = state + " knowledge", stateCode = state, stateName = state + " State" });
        created.EnsureSuccessStatusCode();
        return (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
    }

    private static async Task UploadAsync(HttpClient client, Guid projectId, string text)
    {
        using var form = new MultipartFormDataContent();
        form.Add(new ByteArrayContent(Encoding.UTF8.GetBytes(text)), "file", "brief.md");
        var upload = await client.PostAsync($"/api/projects/{projectId}/documents", form);
        upload.EnsureSuccessStatusCode();
    }

    private static async Task<JsonElement> PostJsonAsync(HttpClient client, string url, object body)
    {
        var response = await client.PostAsJsonAsync(url, body);
        var text = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, text);
        return JsonDocument.Parse(text).RootElement.Clone();
    }
}
