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

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<FactoryProject>().HasKey(project => project.Id);
        modelBuilder.Entity<RequirementDocument>().HasKey(document => document.Id);
        modelBuilder.Entity<RequirementRecord>().HasKey(record => record.Id);
        modelBuilder.Entity<RequirementRecord>().HasIndex(record => record.ProjectId);
        modelBuilder.Entity<TraceLink>().HasKey(link => link.Id);
        modelBuilder.Entity<KnowledgeChunk>().HasKey(chunk => chunk.Id);
        modelBuilder.Entity<KnowledgeChunk>().HasIndex(chunk => chunk.ProjectKey);
        modelBuilder.Entity<CodeSymbolRecord>().HasKey(symbol => symbol.Id);
        modelBuilder.Entity<CodeSymbolRecord>().HasIndex(symbol => new { symbol.ProjectKey, symbol.Name });
        modelBuilder.Entity<OrchestrationRun>().HasKey(run => run.Id);
        modelBuilder.Entity<OrchestrationTask>().HasKey(task => task.Id);
        modelBuilder.Entity<OrchestrationTask>().HasIndex(task => task.RunId);
        modelBuilder.Entity<ApprovalRecord>().HasKey(record => record.Id);
        modelBuilder.Entity<AuditEntry>().HasKey(entry => entry.Id);
        modelBuilder.Entity<AiUsageEntry>().HasKey(entry => entry.Id);
        modelBuilder.Entity<GeneratedArtifact>().HasKey(artifact => artifact.Id);
        modelBuilder.Entity<BlueprintRecord>().HasKey(record => record.ProjectId);
        modelBuilder.Entity<KnowledgeChunk>().Property(chunk => chunk.Text).HasMaxLength(4000);
    }
}
