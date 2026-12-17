using System.Text.Json;
using EodbFactory.DocumentIntelligence;
using EodbFactory.Domain;
using EodbFactory.Infrastructure;
using EodbFactory.Requirements;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EodbFactory.Tests;

public class StatementStatusTests
{
    [Fact]
    public void Four_statuses_round_trip_and_invalid_values_are_rejected()
    {
        foreach (var status in new[] { StatementStatus.Explicit, StatementStatus.Inferred, StatementStatus.Suggested, StatementStatus.Unresolved })
        {
            var record = new RequirementRecord
            {
                Id = Guid.NewGuid(),
                RequirementKey = "REQ-STATUS-0001",
                Text = "The investor shall register with name, email and mobile before applying.",
                Classification = "common-eodb",
                SourceDocument = "sample.md",
                SourceLocator = "line 2",
                StatementStatus = status,
                StatementEvidence = "The investor shall register with name, email and mobile before applying."
            };
            var restored = FactoryJson.Deserialize<RequirementRecord>(FactoryJson.Serialize(record));
            Assert.Equal(status, restored.StatementStatus);
            Assert.Equal(record.Id, restored.Id);
            Assert.Equal(record.RequirementKey, restored.RequirementKey);
            Assert.Equal(record.Text, restored.Text);
            Assert.Equal(record.Classification, restored.Classification);
            Assert.Equal("sample.md", restored.SourceDocument);
            Assert.Equal("line 2", restored.SourceLocator);
        }

        Assert.Throws<InvalidOperationException>(() => FactoryJson.Deserialize<RequirementRecord>("""{"statementStatus":"Gold"}"""));
        Assert.Throws<JsonException>(() => FactoryJson.Deserialize<RequirementRecord>("""{"statementStatus":1}"""));
        Assert.Throws<InvalidOperationException>(() => StatementStatusParser.Parse("explicit"));
        Assert.Throws<InvalidOperationException>(() => StatementReviewParser.ParseDecision("Approved"));
    }

    [Fact]
    public void Legacy_json_without_status_stays_unrecorded()
    {
        var legacy = FactoryJson.Deserialize<RequirementRecord>("""
            {
              "id": "11111111-1111-1111-1111-111111111111",
              "requirementKey": "REQ-OLD-0001",
              "text": "The investor shall register with name, email and mobile before applying.",
              "classification": "common-eodb",
              "sourceDocument": "legacy.md",
              "sourceLocator": "line 4"
            }
            """);
        Assert.Null(legacy.StatementStatus);
        Assert.Null(legacy.StatementReview);
        Assert.Equal("REQ-OLD-0001", legacy.RequirementKey);
        Assert.Equal("line 4", legacy.SourceLocator);
        Assert.Equal("common-eodb", legacy.Classification);
        Assert.DoesNotContain("Explicit", FactoryJson.Serialize(legacy), StringComparison.Ordinal);
    }

    [Fact]
    public void Status_follows_the_sentence_and_not_confidence_or_classification()
    {
        var stated = Draft("The investor shall register with name, email and mobile before applying.", ambiguous: false, "sample.md", "line 1");
        stated.Confidence = 0.11;
        var same = Draft(stated.Text, ambiguous: false, "sample.md", "line 1");
        same.Confidence = 0.99;
        Assert.Equal(StatementStatus.Explicit, StatementAssessor.Assess(stated).Status);
        Assert.Equal(StatementAssessor.Assess(stated).Status, StatementAssessor.Assess(same).Status);
        Assert.Equal(stated.Text, StatementAssessor.Assess(stated).Evidence);

        var vague = StatementAssessor.Assess(Draft("Fees should be reasonable etc.", ambiguous: true, "sample.md", "line 3"));
        Assert.Equal(StatementStatus.Unresolved, vague.Status);
        Assert.False(string.IsNullOrWhiteSpace(vague.Clarification));
        Assert.Equal("integration", RequirementPipeline.Classify("The investor shall pay the computed fee through the payment gateway.", null));
        Assert.Equal(StatementStatus.Explicit, StatementAssessor.Assess(Draft("The investor shall pay the computed fee through the payment gateway.", false, "sample.md", "line 4")).Status);

        var missing = StatementAssessor.Assess(Draft("The investor shall register with name, email and mobile before applying.", false, "", ""));
        Assert.Equal(StatementStatus.Unresolved, missing.Status);
        Assert.Null(missing.Evidence);
        Assert.Equal("missing-provenance", missing.RuleId);

        var recommendation = StatementAssessor.Assess(Draft("It is recommended that the office keep a paper copy of the submitted application.", false, "sample.md", "line 2"));
        Assert.Equal(StatementStatus.Suggested, recommendation.Status);
        Assert.Contains("recommendation", recommendation.Basis, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Model_claims_without_a_document_quote_cannot_become_explicit()
    {
        const string document = "The investor shall register with name, email and mobile before applying.";
        var invented = StatementAssessor.FromModelClaim("Explicit", "The fee is 500 rupees.", "stated", document, "line 1");
        Assert.Equal(StatementStatus.Unresolved, invented.Status);
        Assert.Equal("rejected-model-claim", invented.RuleId);
        Assert.Null(invented.Evidence);

        var supported = StatementAssessor.FromModelClaim("Explicit", document, "stated", document, "line 1");
        Assert.Equal(StatementStatus.Explicit, supported.Status);
        Assert.Equal(document, supported.Evidence);

        var numbered = StatementAssessor.FromModelClaim("Inferred", document, "The fee is 500.", document, "line 1");
        Assert.Equal(StatementStatus.Unresolved, numbered.Status);

        var suggestion = StatementAssessor.FromModelClaim("Suggested", null, "Consider a paper copy.", document, "line 9");
        Assert.Equal(StatementStatus.Suggested, suggestion.Status);
        Assert.StartsWith("Model recommendation.", suggestion.Basis, StringComparison.Ordinal);
    }

    [Fact]
    public void Suggested_and_inferred_require_a_human_decision()
    {
        var source = new RequirementRecord
        {
            Id = Guid.NewGuid(),
            RequirementKey = "REQ-REVW-0001",
            Text = "The investor shall register with name, email and mobile before applying.",
            Classification = "common-eodb",
            SourceDocument = "review.md",
            SourceLocator = "line 1",
            StatementStatus = StatementStatus.Explicit,
            StatementEvidence = "The investor shall register with name, email and mobile before applying."
        };
        var inferred = Assert.Single(StatementAssessor.InferActors([source]));
        Assert.Equal(StatementStatus.Inferred, inferred.StatementStatus);
        Assert.Equal(source.RequirementKey, inferred.EvidenceRequirementKey);
        Assert.Equal(source.Text, inferred.StatementEvidence);
        Assert.Equal(source.SourceLocator, inferred.SourceLocator);
        Assert.Null(inferred.ModuleKey);
        Assert.Null(inferred.StatementReview);
        Assert.False(StatementAssessor.IsGenerationInput(inferred));
        Assert.Contains("investor", inferred.Text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("fee", inferred.Text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("department", inferred.Text, StringComparison.OrdinalIgnoreCase);

        var suggested = new RequirementRecord
        {
            Id = Guid.NewGuid(),
            RequirementKey = "REQ-REVW-0002",
            Text = "It is recommended that the office keep a paper copy of the submitted application.",
            Classification = "new-functionality",
            SourceDocument = "review.md",
            SourceLocator = "line 2",
            StatementStatus = StatementStatus.Suggested
        };
        Assert.False(StatementAssessor.IsGenerationInput(suggested));
        StatementAssessor.ApplyReview(suggested, "Rejected", "Not adopted");
        Assert.Equal(StatementStatus.Suggested, suggested.StatementStatus);
        Assert.Equal(StatementReviewState.Rejected, suggested.StatementReview);
        Assert.False(StatementAssessor.IsGenerationInput(suggested));
        var replay = new RequirementRecord
        {
            Text = suggested.Text,
            SourceDocument = suggested.SourceDocument,
            SourceLocator = suggested.SourceLocator,
            StatementStatus = StatementStatus.Suggested
        };
        StatementAssessor.CarryForwardReview([suggested], [replay]);
        Assert.Equal(StatementReviewState.Rejected, replay.StatementReview);
        Assert.NotEqual(StatementReviewState.Accepted, replay.StatementReview);

        StatementAssessor.ApplyReview(inferred, "Accepted", "The actor word is in the sentence.");
        Assert.Equal(StatementStatus.Inferred, inferred.StatementStatus);
        Assert.Equal(source.Text, inferred.StatementEvidence);
        Assert.True(StatementAssessor.IsGenerationInput(inferred));
        Assert.Throws<InvalidOperationException>(() => StatementAssessor.ApplyReview(source, "Accepted", "no"));
        var unresolved = new RequirementRecord { StatementStatus = StatementStatus.Unresolved, Text = "Fees should be reasonable etc." };
        Assert.True(StatementAssessor.IsGenerationInput(unresolved));
        Assert.Throws<InvalidOperationException>(() => StatementAssessor.ApplyReview(unresolved, "Accepted", "guess"));
    }

    [Fact]
    public void Extractor_keeps_a_recommendation_sentence()
    {
        var drafts = new RequirementTextExtractor().Extract(new ExtractedDocument
        {
            FileName = "review.md",
            Segments = [new ExtractedSegment
            {
                Locator = "line 2",
                Text = "FR-2. It is recommended that the office keep a paper copy of the submitted application."
            }]
        });
        var draft = Assert.Single(drafts);
        Assert.Contains("recommended", draft.Text, StringComparison.OrdinalIgnoreCase);
        Assert.Equal("line 2", draft.Locator);
        Assert.Equal(StatementStatus.Suggested, StatementAssessor.Assess(draft).Status);
    }

    [Fact]
    public async Task Fresh_sqlite_stores_status_and_legacy_sqlite_keeps_null()
    {
        var fresh = TempDatabase();
        var legacy = TempDatabase();
        try
        {
            var id = Guid.NewGuid();
            var projectId = Guid.NewGuid();
            await using (var db = new FactoryDbContext(Options(fresh)))
            {
                await db.Database.EnsureCreatedAsync();
                await RequirementStatementSchema.ApplyAsync(db, CancellationToken.None);
                db.Requirements.Add(new RequirementRecord
                {
                    Id = id,
                    ProjectId = projectId,
                    RequirementKey = "REQ-NEW-0001",
                    Text = "The investor shall register with name, email and mobile before applying.",
                    Classification = "common-eodb",
                    Confidence = 0.86,
                    SourceDocument = "fresh.md",
                    SourceLocator = "line 1",
                    StatementStatus = StatementStatus.Explicit,
                    StatementEvidence = "The investor shall register with name, email and mobile before applying.",
                    StatementRuleId = "document-statement"
                });
                await db.SaveChangesAsync();
            }

            await using (var db = new FactoryDbContext(Options(fresh)))
            {
                var stored = await db.Requirements.SingleAsync();
                Assert.Equal(id, stored.Id);
                Assert.Equal(StatementStatus.Explicit, stored.StatementStatus);
                Assert.Equal("line 1", stored.SourceLocator);
                Assert.Equal("common-eodb", stored.Classification);
            }

            var legacyId = Guid.NewGuid();
            var legacyProject = Guid.NewGuid();
            await using (var db = new FactoryDbContext(Options(legacy)))
            {
                await db.Database.ExecuteSqlRawAsync("""
                    CREATE TABLE "Requirements" (
                        "Id" TEXT NOT NULL CONSTRAINT "PK_Requirements" PRIMARY KEY,
                        "ProjectId" TEXT NOT NULL,
                        "RequirementKey" TEXT NOT NULL,
                        "Text" TEXT NOT NULL,
                        "Classification" TEXT NOT NULL,
                        "ModuleKey" TEXT NULL,
                        "Confidence" REAL NOT NULL,
                        "Ambiguous" INTEGER NOT NULL,
                        "SourceDocument" TEXT NOT NULL,
                        "SourceLocator" TEXT NOT NULL,
                        "GapReason" TEXT NULL
                    );
                    """);
                await db.Database.ExecuteSqlInterpolatedAsync($"""
                    INSERT INTO "Requirements"
                    ("Id", "ProjectId", "RequirementKey", "Text", "Classification", "ModuleKey", "Confidence", "Ambiguous", "SourceDocument", "SourceLocator", "GapReason")
                    VALUES ({legacyId.ToString()}, {legacyProject.ToString()}, {"REQ-OLD-0001"}, {"The investor shall register with name, email and mobile before applying."}, {"common-eodb"}, {"investor-registration"}, {0.86}, {0}, {"legacy.md"}, {"line 4"}, {null});
                    """);
                await RequirementStatementSchema.ApplyAsync(db, CancellationToken.None);
                await RequirementClassificationSchema.ApplyAsync(db, CancellationToken.None);
            }

            await using (var db = new FactoryDbContext(Options(legacy)))
            {
                var stored = await db.Requirements.SingleAsync();
                Assert.Equal(legacyId, stored.Id);
                Assert.Null(stored.StatementStatus);
                Assert.NotEqual(StatementStatus.Explicit, stored.StatementStatus);
                Assert.Null(stored.UniversalKind);
                Assert.Null(stored.DomainLabel);
                Assert.Equal("REQ-OLD-0001", stored.RequirementKey);
                Assert.Equal("legacy.md", stored.SourceDocument);
                Assert.Equal("line 4", stored.SourceLocator);
                Assert.Equal("investor-registration", stored.ModuleKey);
            }

            await using (var db = new FactoryDbContext(Options(fresh)))
            {
                var suggested = new RequirementRecord
                {
                    Id = Guid.NewGuid(),
                    ProjectId = projectId,
                    RequirementKey = "REQ-NEW-0002",
                    Text = "It is recommended that the office keep a paper copy of the submitted application.",
                    Classification = "new-functionality",
                    SourceDocument = "fresh.md",
                    SourceLocator = "line 2",
                    StatementStatus = StatementStatus.Suggested,
                    StatementReview = StatementReviewState.Rejected,
                    StatementReviewNote = "Not adopted"
                };
                await db.Requirements.AddAsync(suggested);
                await db.SaveChangesAsync();
            }

            await using (var db = new FactoryDbContext(Options(fresh)))
            {
                var store = new FactoryStore(db);
                await store.SaveRequirementsAsync(projectId,
                [
                    new RequirementRecord
                    {
                        Id = Guid.NewGuid(),
                        ProjectId = projectId,
                        RequirementKey = "REQ-NEW-0002",
                        Text = "It is recommended that the office keep a paper copy of the submitted application.",
                        Classification = "new-functionality",
                        SourceDocument = "fresh.md",
                        SourceLocator = "line 2",
                        StatementStatus = StatementStatus.Suggested
                    }
                ], [], CancellationToken.None);
                var stored = await store.ListRequirementsAsync(projectId, CancellationToken.None);
                var carried = Assert.Single(stored, item => item.StatementStatus == StatementStatus.Suggested);
                Assert.Equal(StatementReviewState.Rejected, carried.StatementReview);
                Assert.Equal("Not adopted", carried.StatementReviewNote);
            }
        }
        finally
        {
            Delete(fresh);
            Delete(legacy);
        }
    }

    [Fact]
    public async Task Invalid_stored_status_is_rejected_and_postgres_sql_is_additive()
    {
        var path = TempDatabase();
        try
        {
            await using (var db = new FactoryDbContext(Options(path)))
            {
                await db.Database.EnsureCreatedAsync();
                db.Requirements.Add(new RequirementRecord
                {
                    Id = Guid.NewGuid(),
                    ProjectId = Guid.NewGuid(),
                    RequirementKey = "REQ-BAD-0001",
                    Text = "The investor shall register with name, email and mobile before applying.",
                    Classification = "common-eodb",
                    SourceDocument = "bad.md",
                    SourceLocator = "line 1",
                    StatementStatus = StatementStatus.Explicit
                });
                await db.SaveChangesAsync();
                await db.Database.ExecuteSqlRawAsync("""UPDATE "Requirements" SET "StatementStatus" = 'Gold'""");
            }

            await using var reading = new FactoryDbContext(Options(path));
            var error = await Record.ExceptionAsync(() => reading.Requirements.SingleAsync());
            Assert.NotNull(error);
            Assert.Contains("invalid", error.ToString(), StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            Delete(path);
        }

        var postgres = RequirementStatementSchema.AddColumnSql("Npgsql.EntityFrameworkCore.PostgreSQL", "StatementStatus");
        Assert.Contains("ADD COLUMN IF NOT EXISTS", postgres, StringComparison.Ordinal);
        Assert.Contains("text NULL", postgres, StringComparison.Ordinal);
        Assert.DoesNotContain("DROP", postgres, StringComparison.OrdinalIgnoreCase);
        var sqlite = RequirementStatementSchema.AddColumnSql("Microsoft.EntityFrameworkCore.Sqlite", "StatementEvidence");
        Assert.Contains("TEXT NULL", sqlite, StringComparison.Ordinal);
    }

    private static DraftRequirement Draft(string text, bool ambiguous, string document, string locator) => new()
    {
        Text = text,
        Ambiguous = ambiguous,
        DocumentName = document,
        Locator = locator,
        Confidence = 0.4
    };

    private static DbContextOptions<FactoryDbContext> Options(string path) =>
        new DbContextOptionsBuilder<FactoryDbContext>().UseSqlite($"Data Source={path}").Options;

    private static string TempDatabase() => Path.Combine(Path.GetTempPath(), "eodb-status-" + Guid.NewGuid().ToString("N") + ".db");

    private static void Delete(string path)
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
            // The test assertion has already run. A locked temp file is not the factory database.
        }
    }
}
