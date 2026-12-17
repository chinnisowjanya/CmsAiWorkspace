using EodbFactory.Domain;
using Microsoft.EntityFrameworkCore;

namespace EodbFactory.Infrastructure;

public sealed class FactoryDbContext : DbContext
{
    public FactoryDbContext(DbContextOptions<FactoryDbContext> options) : base(options) { }

    public DbSet<FactoryProject> Projects => Set<FactoryProject>();
    public DbSet<RequirementDocument> Documents => Set<RequirementDocument>();
    public DbSet<RequirementRecord> Requirements => Set<RequirementRecord>();
    public DbSet<TraceLink> TraceLinks => Set<TraceLink>();
    public DbSet<KnowledgeChunk> Chunks => Set<KnowledgeChunk>();
    public DbSet<CodeSymbolRecord> Symbols => Set<CodeSymbolRecord>();
    public DbSet<OrchestrationRun> Runs => Set<OrchestrationRun>();
    public DbSet<OrchestrationTask> Tasks => Set<OrchestrationTask>();
    public DbSet<ApprovalRecord> Approvals => Set<ApprovalRecord>();
    public DbSet<AuditEntry> Audits => Set<AuditEntry>();
    public DbSet<AiUsageEntry> AiUsage => Set<AiUsageEntry>();
    public DbSet<GeneratedArtifact> Artifacts => Set<GeneratedArtifact>();
    public DbSet<BlueprintRecord> Blueprints => Set<BlueprintRecord>();
    public DbSet<DomainDiscoveryRecord> DomainDiscoveries => Set<DomainDiscoveryRecord>();
    public DbSet<ValidationResult> ValidationResults => Set<ValidationResult>();
    public DbSet<ReviewFindingRecord> ReviewFindings => Set<ReviewFindingRecord>();
    public DbSet<CorrectionAttemptRecord> CorrectionAttempts => Set<CorrectionAttemptRecord>();
    public DbSet<IntegrationRequirementRecord> IntegrationRequirements => Set<IntegrationRequirementRecord>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<FactoryProject>().HasKey(project => project.Id);
        modelBuilder.Entity<RequirementDocument>().HasKey(document => document.Id);
        modelBuilder.Entity<RequirementRecord>().HasKey(record => record.Id);
        modelBuilder.Entity<RequirementRecord>().HasIndex(record => record.ProjectId);
        modelBuilder.Entity<RequirementRecord>().Property(record => record.StatementStatus)
            .HasConversion(value => value == null ? null : StatementStatusParser.Format(value.Value), value => StatementStatusParser.ParseStored(value));
        modelBuilder.Entity<RequirementRecord>().Property(record => record.StatementReview)
            .HasConversion(value => value == null ? null : StatementReviewParser.Format(value.Value), value => StatementReviewParser.ParseStored(value));
        modelBuilder.Entity<RequirementRecord>().Property(record => record.UniversalKind)
            .HasConversion(value => value == null ? null : UniversalKindParser.Format(value.Value), value => UniversalKindParser.ParseStored(value));
        modelBuilder.Entity<TraceLink>().HasKey(link => link.Id);
        modelBuilder.Entity<KnowledgeChunk>().HasKey(chunk => chunk.Id);
        modelBuilder.Entity<KnowledgeChunk>().HasIndex(chunk => chunk.ProjectKey);
        modelBuilder.Entity<CodeSymbolRecord>().HasKey(symbol => symbol.Id);
        modelBuilder.Entity<CodeSymbolRecord>().HasIndex(symbol => new { symbol.ProjectKey, symbol.Name });
        modelBuilder.Entity<OrchestrationRun>().HasKey(run => run.Id);
        modelBuilder.Entity<OrchestrationTask>().HasKey(task => task.Id);
        modelBuilder.Entity<OrchestrationTask>().HasIndex(task => task.RunId);
        modelBuilder.Entity<ApprovalRecord>().HasKey(record => record.Id);
        modelBuilder.Entity<ApprovalRecord>().Property(record => record.Decision)
            .HasConversion(value => value == null ? null : ApprovalDecisionParser.Format(value.Value), value => ApprovalDecisionParser.ParseStored(value));
        modelBuilder.Entity<ValidationResult>().HasKey(result => result.Id);
        modelBuilder.Entity<ValidationResult>().HasIndex(result => new { result.ProjectId, result.RunId });
        modelBuilder.Entity<ValidationResult>().Property(result => result.Status)
            .HasConversion(value => ValidationStageStatusParser.Format(value), value => ValidationStageStatusParser.Parse(value));
        modelBuilder.Entity<ReviewFindingRecord>().HasKey(finding => finding.Id);
        modelBuilder.Entity<ReviewFindingRecord>().HasIndex(finding => new { finding.ProjectId, finding.RunId });
        modelBuilder.Entity<CorrectionAttemptRecord>().HasKey(attempt => attempt.Id);
        modelBuilder.Entity<CorrectionAttemptRecord>().HasIndex(attempt => new { attempt.ProjectId, attempt.RunId });
        modelBuilder.Entity<CorrectionAttemptRecord>().Property(attempt => attempt.Outcome)
            .HasConversion(value => value.ToString(), value => Enum.Parse<CorrectionOutcome>(value, ignoreCase: true));
        modelBuilder.Entity<IntegrationRequirementRecord>().HasKey(record => record.Id);
        modelBuilder.Entity<IntegrationRequirementRecord>().HasIndex(record => record.ProjectId);
        modelBuilder.Entity<AuditEntry>().HasKey(entry => entry.Id);
        modelBuilder.Entity<AiUsageEntry>().HasKey(entry => entry.Id);
        modelBuilder.Entity<GeneratedArtifact>().HasKey(artifact => artifact.Id);
        modelBuilder.Entity<BlueprintRecord>().HasKey(record => record.ProjectId);
        modelBuilder.Entity<DomainDiscoveryRecord>().HasKey(record => record.Id);
        modelBuilder.Entity<DomainDiscoveryRecord>().HasIndex(record => record.ProjectId);
        modelBuilder.Entity<DomainDiscoveryRecord>().Property(record => record.DiscoveryStatus)
            .HasConversion(value => DiscoveryStatusParser.Format(value), value => DiscoveryStatusParser.Parse(value));
        modelBuilder.Entity<DomainDiscoveryRecord>().Property(record => record.PackAvailability)
            .HasConversion(value => PackAvailabilityParser.Format(value), value => PackAvailabilityParser.Parse(value));
        modelBuilder.Entity<DomainDiscoveryRecord>().Property(record => record.ConfirmationStatus)
            .HasConversion(value => ConfirmationStatusParser.Format(value), value => ConfirmationStatusParser.Parse(value));
        modelBuilder.Entity<KnowledgeChunk>().Property(chunk => chunk.Text).HasMaxLength(4000);
        modelBuilder.Entity<KnowledgeChunk>().Property(chunk => chunk.KnowledgeClass)
            .HasConversion(value => value == null ? null : KnowledgeClassParser.Format(value.Value), value => KnowledgeClassParser.ParseStored(value));
    }
}
