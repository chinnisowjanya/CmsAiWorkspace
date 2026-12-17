using System.Text.Json;
using EodbFactory.Domain;
using EodbFactory.DomainPacks;
using EodbFactory.Infrastructure;
using EodbFactory.Knowledge;
using EodbFactory.Requirements;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EodbFactory.Tests;

public class UniversalClassificationTests
{
    [Fact]
    public void Universal_kinds_round_trip_and_reject_unknown_names()
    {
        foreach (var kind in new[]
        {
            UniversalKind.NonFunctional,
            UniversalKind.Integration,
            UniversalKind.Security,
            UniversalKind.Data,
            UniversalKind.Workflow,
            UniversalKind.BusinessRule,
            UniversalKind.Functional,
            UniversalKind.Unknown
        })
        {
            var record = new RequirementRecord
            {
                Id = Guid.NewGuid(),
                RequirementKey = "REQ-KIND-0001",
                Text = "The investor shall register with name, email and mobile before applying.",
                Classification = "common-eodb",
                SourceDocument = "sample.md",
                SourceLocator = "line 1",
                StatementStatus = StatementStatus.Explicit,
                UniversalKind = kind,
                DomainPackId = "eodb",
                DomainPackVersion = "1.0.0",
                DomainLabel = "common-eodb",
                ModuleKey = "investor-registration"
            };
            var restored = FactoryJson.Deserialize<RequirementRecord>(FactoryJson.Serialize(record));
            Assert.Equal(kind, restored.UniversalKind);
            Assert.Equal(StatementStatus.Explicit, restored.StatementStatus);
            Assert.Equal("common-eodb", restored.DomainLabel);
            Assert.Equal("investor-registration", restored.ModuleKey);
            Assert.Equal("eodb", restored.DomainPackId);
        }

        var legacy = FactoryJson.Deserialize<RequirementRecord>("""
            {"requirementKey":"REQ-OLD-0001","text":"Keep the original sentence.","classification":"common-eodb","sourceLocator":"line 4"}
            """);
        Assert.Null(legacy.UniversalKind);
        Assert.Null(legacy.DomainLabel);
        Assert.Null(legacy.StatementStatus);
        Assert.Equal("REQ-OLD-0001", legacy.RequirementKey);
        Assert.Equal("line 4", legacy.SourceLocator);
        Assert.DoesNotContain("Functional", FactoryJson.Serialize(legacy), StringComparison.Ordinal);

        Assert.Throws<JsonException>(() => FactoryJson.Deserialize<RequirementRecord>("""{"universalKind":1}"""));
        Assert.Throws<InvalidOperationException>(() => UniversalKindParser.Parse("InvestorRegistration"));
        Assert.Throws<InvalidOperationException>(() => UniversalKindParser.Parse("functional"));
    }

    [Fact]
    public void Universal_kind_does_not_use_eodb_names()
    {
        Assert.Equal(UniversalKind.Functional, UniversalKindAssessor.Assess("The investor shall register with name, email and mobile before applying.", "FR"));
        Assert.Equal(UniversalKind.NonFunctional, UniversalKindAssessor.Assess("The portal shall respond within 3 seconds for dashboard queries.", "NFR"));
        Assert.Equal(UniversalKind.Integration, UniversalKindAssessor.Assess("The portal shall integrate with an external system."));
        Assert.Equal(UniversalKind.Functional, UniversalKindAssessor.Assess("The investor shall submit the certificate through DigiLocker."));
        Assert.Equal("integration", RequirementPipeline.Classify("The investor shall submit the certificate through DigiLocker.", null));
        Assert.Equal(UniversalKind.Security, UniversalKindAssessor.Assess("The system must encrypt personally identifiable application files."));
        Assert.Equal(UniversalKind.Data, UniversalKindAssessor.Assess("The system must store the applicant record."));
        Assert.Equal(UniversalKind.Workflow, UniversalKindAssessor.Assess("Department-wise approval routing shall send the application to each selected department."));
        Assert.Equal(UniversalKind.BusinessRule, UniversalKindAssessor.Assess("The applicant shall submit one completed form.", "BR"));
        Assert.Equal(UniversalKind.Functional, UniversalKindAssessor.Assess("The applicant shall submit one completed form.", "FR"));
        Assert.Equal(UniversalKind.Unknown, UniversalKindAssessor.Assess("Fees should be reasonable etc."));

        var source = UniversalKindAssessor.Assess("The investor shall register with name, email and mobile before applying.").ToString();
        Assert.DoesNotContain("investor-registration", source, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("eodb", source, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Eodb_pack_classifies_modules_and_a_missing_pack_does_not_substitute_it()
    {
        var root = FactoryRoot();
        var catalog = ModuleCatalog.Load(Path.Combine(root, "knowledge-base", "eodb-module-catalog.json"));
        var registry = DomainPackLoader.LoadDirectory(Path.Combine(root, "domains"), root, catalog);
        var pack = registry.Require("eodb", "1.0.0");
        Assert.Equal(13, pack.Modules.Count);
        Assert.Contains(pack.Modules, module => module.Key == "investor-registration");

        var registration = pack.Classify("The investor shall register with name, email and mobile before applying.");
        Assert.Equal("investor-registration", registration!.ModuleKey);
        Assert.Equal("common-eodb", registration.Label);

        var road = pack.Classify("Road cutting permission must follow the local PWD flow.");
        Assert.Equal("road-cutting", road!.ModuleKey);
        Assert.Equal("state-specific", road.Label);

        var payment = pack.Classify("The investor shall pay the computed fee through the payment gateway.");
        Assert.Equal("payments", payment!.ModuleKey);
        Assert.Equal("common-eodb", payment.Label);
        Assert.NotEqual("integration", payment.Label);
        Assert.NotEqual("Integration", payment.Label);

        Assert.Null(pack.Classify("The office should clarify this wording later today."));
        var healthcare = registry.Find("healthcare", null);
        Assert.NotNull(healthcare);
        var classified = DomainPackLookup.Classify(registry, "healthcare", null, "Patient registration and appointment scheduling are required.");
        Assert.NotNull(classified);
        Assert.Equal("common-clinical", classified!.Label);
        Assert.Null(DomainPackLookup.Classify(registry, "education", null, "The university shall admit the student."));
    }

    [Fact]
    public void Dimensions_do_not_overwrite_each_other()
    {
        var record = new RequirementRecord
        {
            StatementStatus = StatementStatus.Explicit,
            UniversalKind = UniversalKind.Functional,
            DomainPackId = "eodb",
            DomainPackVersion = "1.0.0",
            DomainLabel = "common-eodb",
            ModuleKey = "investor-registration",
            Classification = "common-eodb",
            Text = "The investor shall register with name, email and mobile before applying.",
            SourceDocument = "sample.md",
            SourceLocator = "line 1"
        };
        record.UniversalKind = UniversalKind.NonFunctional;
        Assert.Equal(StatementStatus.Explicit, record.StatementStatus);
        Assert.Equal("common-eodb", record.DomainLabel);
        Assert.Equal("investor-registration", record.ModuleKey);
        record.StatementStatus = StatementStatus.Suggested;
        record.DomainLabel = null;
        record.ModuleKey = null;
        Assert.Equal(UniversalKind.NonFunctional, record.UniversalKind);
        Assert.Equal(StatementStatus.Suggested, record.StatementStatus);
        Assert.Equal("common-eodb", record.Classification);

        var unresolved = new RequirementRecord
        {
            StatementStatus = StatementStatus.Unresolved,
            UniversalKind = UniversalKind.Unknown,
            Text = "Fees should be reasonable etc.",
            Classification = "new-functionality",
            SourceLocator = "line 8"
        };
        Assert.Null(unresolved.DomainLabel);
        Assert.Null(unresolved.ModuleKey);
        Assert.Equal("line 8", unresolved.SourceLocator);
    }

    [Fact]
    public async Task Phase2_rows_gain_kind_columns_without_losing_status_or_classification()
    {
        var legacy = TempDatabase();
        var fresh = TempDatabase();
        try
        {
            var id = Guid.NewGuid();
            var projectId = Guid.NewGuid();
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
                        "GapReason" TEXT NULL,
                        "StatementStatus" TEXT NULL,
                        "StatementRuleId" TEXT NULL,
                        "StatementBasis" TEXT NULL,
                        "StatementEvidence" TEXT NULL,
                        "ClarificationNeeded" TEXT NULL,
                        "EvidenceRequirementKey" TEXT NULL,
                        "StatementReview" TEXT NULL,
                        "StatementReviewNote" TEXT NULL
                    );
                    """);
                await db.Database.ExecuteSqlInterpolatedAsync($"""
                    INSERT INTO "Requirements"
                    ("Id", "ProjectId", "RequirementKey", "Text", "Classification", "ModuleKey", "Confidence", "Ambiguous", "SourceDocument", "SourceLocator", "GapReason", "StatementStatus", "StatementReview", "StatementReviewNote")
                    VALUES ({id.ToString()}, {projectId.ToString()}, {"REQ-OLD-0001"}, {"The investor shall register with name, email and mobile before applying."}, {"common-eodb"}, {"investor-registration"}, {0.86}, {0}, {"legacy.md"}, {"line 4"}, {null}, {"Explicit"}, {"Rejected"}, {"Not adopted"});
                    """);
                await RequirementClassificationSchema.ApplyAsync(db, CancellationToken.None);
            }

            await using (var db = new FactoryDbContext(Options(legacy)))
            {
                var stored = await db.Requirements.SingleAsync();
                Assert.Equal(id, stored.Id);
                Assert.Null(stored.UniversalKind);
                Assert.Null(stored.DomainLabel);
                Assert.Equal(StatementStatus.Explicit, stored.StatementStatus);
                Assert.Equal(StatementReviewState.Rejected, stored.StatementReview);
                Assert.Equal("common-eodb", stored.Classification);
                Assert.Equal("investor-registration", stored.ModuleKey);
                Assert.Equal("line 4", stored.SourceLocator);
                Assert.Equal("Not adopted", stored.StatementReviewNote);
            }

            await using (var db = new FactoryDbContext(Options(fresh)))
            {
                await db.Database.EnsureCreatedAsync();
                await RequirementStatementSchema.ApplyAsync(db, CancellationToken.None);
                await RequirementClassificationSchema.ApplyAsync(db, CancellationToken.None);
                db.Requirements.Add(new RequirementRecord
                {
                    Id = Guid.NewGuid(),
                    ProjectId = Guid.NewGuid(),
                    RequirementKey = "REQ-NEW-0001",
                    Text = "The investor shall register with name, email and mobile before applying.",
                    Classification = "common-eodb",
                    ModuleKey = "investor-registration",
                    SourceDocument = "fresh.md",
                    SourceLocator = "line 1",
                    StatementStatus = StatementStatus.Explicit,
                    UniversalKind = UniversalKind.Functional,
                    DomainPackId = "eodb",
                    DomainPackVersion = "1.0.0",
                    DomainLabel = "common-eodb"
                });
                await db.SaveChangesAsync();
            }

            await using (var db = new FactoryDbContext(Options(fresh)))
            {
                var stored = await db.Requirements.SingleAsync();
                Assert.Equal(UniversalKind.Functional, stored.UniversalKind);
                Assert.Equal("eodb", stored.DomainPackId);
                Assert.Equal("common-eodb", stored.DomainLabel);
                Assert.Equal(StatementStatus.Explicit, stored.StatementStatus);
                await db.Database.ExecuteSqlRawAsync("""UPDATE "Requirements" SET "UniversalKind" = 'InvestorRegistration'""");
            }

            await using var reading = new FactoryDbContext(Options(fresh));
            var error = await Record.ExceptionAsync(() => reading.Requirements.SingleAsync());
            Assert.NotNull(error);
            Assert.Contains("invalid", error.ToString(), StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            Delete(legacy);
            Delete(fresh);
        }

        var postgres = RequirementClassificationSchema.AddColumnSql("Npgsql.EntityFrameworkCore.PostgreSQL", "UniversalKind");
        Assert.Contains("ADD COLUMN IF NOT EXISTS", postgres, StringComparison.Ordinal);
        Assert.Contains("text NULL", postgres, StringComparison.Ordinal);
        Assert.DoesNotContain("DROP", postgres, StringComparison.OrdinalIgnoreCase);
    }

    private static string FactoryRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "AGENTS.md")) && Directory.Exists(Path.Combine(dir.FullName, "execution-plane")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        throw new FileNotFoundException("AGENTS.md");
    }

    private static DbContextOptions<FactoryDbContext> Options(string path) =>
        new DbContextOptionsBuilder<FactoryDbContext>().UseSqlite($"Data Source={path}").Options;

    private static string TempDatabase() => Path.Combine(Path.GetTempPath(), "eodb-kind-" + Guid.NewGuid().ToString("N") + ".db");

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
        }
    }
}
