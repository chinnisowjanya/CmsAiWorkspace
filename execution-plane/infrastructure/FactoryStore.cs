using EodbFactory.Domain;
using Microsoft.EntityFrameworkCore;

namespace EodbFactory.Infrastructure;

public sealed class FactoryStore : IFactoryStore
{
    private readonly FactoryDbContext _db;

    public FactoryStore(FactoryDbContext db) => _db = db;

    public async Task<FactoryProject> AddProjectAsync(FactoryProject project, CancellationToken cancellationToken)
    {
        _db.Projects.Add(project);
        await _db.SaveChangesAsync(cancellationToken);
        return project;
    }

    public Task<FactoryProject?> GetProjectAsync(Guid id, CancellationToken cancellationToken) =>
        _db.Projects.FirstOrDefaultAsync(project => project.Id == id, cancellationToken);

    public async Task<IReadOnlyList<FactoryProject>> ListProjectsAsync(CancellationToken cancellationToken) =>
        await _db.Projects.OrderByDescending(project => project.CreatedAt).ToListAsync(cancellationToken);

    public async Task UpdateProjectAsync(FactoryProject project, CancellationToken cancellationToken)
    {
        _db.Projects.Update(project);
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task AddDocumentAsync(RequirementDocument document, CancellationToken cancellationToken)
    {
        _db.Documents.Add(document);
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<RequirementDocument>> ListDocumentsAsync(Guid projectId, CancellationToken cancellationToken) =>
        await _db.Documents.Where(document => document.ProjectId == projectId).ToListAsync(cancellationToken);

    public async Task SaveRequirementsAsync(Guid projectId, IReadOnlyList<RequirementRecord> requirements, IReadOnlyList<TraceLink> links, CancellationToken cancellationToken)
    {
        var existing = await _db.Requirements.Where(record => record.ProjectId == projectId).ToListAsync(cancellationToken);
        var existingLinks = await _db.TraceLinks.Where(link => link.ProjectId == projectId).ToListAsync(cancellationToken);
        StatementAssessor.CarryForwardReview(existing, requirements);
        _db.Requirements.RemoveRange(existing);
        _db.TraceLinks.RemoveRange(existingLinks);
        _db.Requirements.AddRange(requirements);
        _db.TraceLinks.AddRange(links);
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<RequirementRecord>> ListRequirementsAsync(Guid projectId, CancellationToken cancellationToken) =>
        await _db.Requirements.Where(record => record.ProjectId == projectId).OrderBy(record => record.RequirementKey).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<TraceLink>> ListTraceLinksAsync(Guid projectId, CancellationToken cancellationToken) =>
        await _db.TraceLinks.Where(link => link.ProjectId == projectId).ToListAsync(cancellationToken);

    public async Task<RequirementRecord> ReviewStatementAsync(Guid projectId, string requirementKey, string decision, string? note, CancellationToken cancellationToken)
    {
        var record = await _db.Requirements.FirstOrDefaultAsync(
            item => item.ProjectId == projectId && item.RequirementKey == requirementKey,
            cancellationToken) ?? throw new InvalidOperationException($"Requirement '{requirementKey}' was not found.");
        var status = record.StatementStatus;
        var text = record.Text;
        var classification = record.Classification;
        var sourceDocument = record.SourceDocument;
        var sourceLocator = record.SourceLocator;
        var id = record.Id;
        StatementAssessor.ApplyReview(record, decision, note);
        if (record.StatementStatus != status || record.Text != text || record.Classification != classification ||
            record.SourceDocument != sourceDocument || record.SourceLocator != sourceLocator || record.Id != id)
        {
            throw new InvalidOperationException("A statement review cannot change the requirement text, status, classification, or source.");
        }

        await _db.SaveChangesAsync(cancellationToken);
        await AddAuditAsync(new AuditEntry
        {
            Id = Guid.NewGuid(),
            Actor = "statement-review",
            Action = StatementReviewParser.Format(record.StatementReview!.Value),
            Detail = requirementKey,
            At = DateTimeOffset.UtcNow
        }, cancellationToken);
        return record;
    }

    public async Task SaveRunAsync(OrchestrationRun run, IReadOnlyList<OrchestrationTask> tasks, CancellationToken cancellationToken)
    {
        _db.Runs.Add(run);
        _db.Tasks.AddRange(tasks);
        await _db.SaveChangesAsync(cancellationToken);
    }

    public Task<OrchestrationRun?> GetRunAsync(Guid id, CancellationToken cancellationToken) =>
        _db.Runs.FirstOrDefaultAsync(run => run.Id == id, cancellationToken);

    public async Task<IReadOnlyList<OrchestrationRun>> ListRunsAsync(Guid? projectId, CancellationToken cancellationToken)
    {
        var query = _db.Runs.AsQueryable();
        if (projectId is Guid id)
        {
            query = query.Where(run => run.ProjectId == id);
        }

        return await query.OrderByDescending(run => run.CreatedAt).ToListAsync(cancellationToken);
    }

    public async Task UpdateRunAsync(OrchestrationRun run, CancellationToken cancellationToken)
    {
        _db.Runs.Update(run);
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<OrchestrationTask>> GetTasksAsync(Guid runId, CancellationToken cancellationToken) =>
        await _db.Tasks.Where(task => task.RunId == runId).ToListAsync(cancellationToken);

    public Task<OrchestrationTask?> GetTaskAsync(Guid taskId, CancellationToken cancellationToken) =>
        _db.Tasks.FirstOrDefaultAsync(task => task.Id == taskId, cancellationToken);

    public async Task UpdateTaskAsync(OrchestrationTask task, CancellationToken cancellationToken)
    {
        _db.Tasks.Update(task);
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task AddApprovalAsync(ApprovalRecord record, CancellationToken cancellationToken)
    {
        _db.Approvals.Add(record);
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<ApprovalRecord>> ListApprovalsAsync(Guid projectId, CancellationToken cancellationToken) =>
        await _db.Approvals.Where(record => record.ProjectId == projectId).OrderByDescending(record => record.ApprovedAt).ToListAsync(cancellationToken);

    public async Task InvalidateApprovalsAsync(Guid projectId, IReadOnlyList<string> gates, CancellationToken cancellationToken)
    {
        var set = gates.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var rows = await _db.Approvals.Where(record => record.ProjectId == projectId).ToListAsync(cancellationToken);
        foreach (var row in rows.Where(record => record.Gate is not null && set.Contains(record.Gate) &&
                                                 (record.Decision is null or ApprovalDecision.Approved)))
        {
            row.Decision = ApprovalDecision.Invalidated;
        }

        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task ReplaceValidationResultsAsync(Guid projectId, Guid runId, IReadOnlyList<ValidationResult> results, CancellationToken cancellationToken)
    {
        var existing = await _db.ValidationResults.Where(result => result.ProjectId == projectId && result.RunId == runId).ToListAsync(cancellationToken);
        _db.ValidationResults.RemoveRange(existing);
        _db.ValidationResults.AddRange(results);
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<ValidationResult>> ListValidationResultsAsync(Guid projectId, Guid? runId, CancellationToken cancellationToken)
    {
        var query = _db.ValidationResults.Where(result => result.ProjectId == projectId);
        if (runId is Guid id)
        {
            query = query.Where(result => result.RunId == id);
        }

        return await query.OrderBy(result => result.StageNumber).ToListAsync(cancellationToken);
    }

    public async Task AddAuditAsync(AuditEntry entry, CancellationToken cancellationToken)
    {
        _db.Audits.Add(entry);
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<AuditEntry>> ListAuditsAsync(int limit, CancellationToken cancellationToken) =>
        await _db.Audits.OrderByDescending(entry => entry.At).Take(limit).ToListAsync(cancellationToken);

    public async Task AddAiUsageAsync(AiUsageEntry entry, CancellationToken cancellationToken)
    {
        _db.AiUsage.Add(entry);
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task AddReviewFindingAsync(ReviewFindingRecord finding, CancellationToken cancellationToken)
    {
        _db.ReviewFindings.Add(finding);
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<ReviewFindingRecord>> ListReviewFindingsAsync(Guid projectId, Guid? runId, CancellationToken cancellationToken)
    {
        var query = _db.ReviewFindings.AsNoTracking().Where(finding => finding.ProjectId == projectId);
        if (runId is Guid id)
        {
            query = query.Where(finding => finding.RunId == id);
        }

        return await query.OrderByDescending(finding => finding.CreatedAt).ToListAsync(cancellationToken);
    }

    public async Task AddCorrectionAttemptAsync(CorrectionAttemptRecord attempt, CancellationToken cancellationToken)
    {
        _db.CorrectionAttempts.Add(attempt);
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<CorrectionAttemptRecord>> ListCorrectionAttemptsAsync(Guid projectId, Guid? runId, CancellationToken cancellationToken)
    {
        var query = _db.CorrectionAttempts.AsNoTracking().Where(attempt => attempt.ProjectId == projectId);
        if (runId is Guid id)
        {
            query = query.Where(attempt => attempt.RunId == id);
        }

        return await query.OrderBy(attempt => attempt.AttemptNumber).ToListAsync(cancellationToken);
    }

    public async Task ReplaceIntegrationRequirementsAsync(Guid projectId, IReadOnlyList<IntegrationRequirementRecord> records, CancellationToken cancellationToken)
    {
        var existing = await _db.IntegrationRequirements.Where(record => record.ProjectId == projectId).ToListAsync(cancellationToken);
        _db.IntegrationRequirements.RemoveRange(existing);
        _db.IntegrationRequirements.AddRange(records);
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<IntegrationRequirementRecord>> ListIntegrationRequirementsAsync(Guid projectId, CancellationToken cancellationToken) =>
        await _db.IntegrationRequirements.AsNoTracking()
            .Where(record => record.ProjectId == projectId)
            .OrderBy(record => record.RequirementId)
            .ToListAsync(cancellationToken);

    public async Task ReplaceIndexedAsync(string projectKey, IReadOnlyCollection<string>? exactPaths, string? pathPrefix, IReadOnlyList<KnowledgeChunk> chunks, IReadOnlyList<CodeSymbolRecord> symbols, CancellationToken cancellationToken)
    {
        var existingChunks = await _db.Chunks.Where(chunk => chunk.ProjectKey == projectKey).ToListAsync(cancellationToken);
        var existingSymbols = await _db.Symbols.Where(symbol => symbol.ProjectKey == projectKey).ToListAsync(cancellationToken);
        bool Match(string path)
        {
            if (exactPaths is { Count: > 0 })
            {
                return exactPaths.Contains(path, StringComparer.OrdinalIgnoreCase);
            }

            if (!string.IsNullOrEmpty(pathPrefix))
            {
                return path.StartsWith(pathPrefix, StringComparison.OrdinalIgnoreCase);
            }

            return true;
        }

        _db.Chunks.RemoveRange(existingChunks.Where(chunk => Match(chunk.RelativePath)));
        _db.Symbols.RemoveRange(existingSymbols.Where(symbol => Match(symbol.RelativePath)));
        _db.Chunks.AddRange(chunks);
        _db.Symbols.AddRange(symbols);
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<KnowledgeChunk>> ListChunksAsync(string? projectKey, CancellationToken cancellationToken)
    {
        var query = _db.Chunks.AsQueryable();
        if (!string.IsNullOrWhiteSpace(projectKey))
        {
            query = query.Where(chunk => chunk.ProjectKey == projectKey);
        }

        return await query.ToListAsync(cancellationToken);
    }

    public async Task SaveKnowledgeChunkAsync(KnowledgeChunk chunk, CancellationToken cancellationToken)
    {
        var tracked = await _db.Chunks.FirstOrDefaultAsync(item => item.Id == chunk.Id, cancellationToken);
        if (tracked is null)
        {
            _db.Chunks.Add(chunk);
        }
        else
        {
            _db.Entry(tracked).CurrentValues.SetValues(chunk);
        }

        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<CodeSymbolRecord>> ListSymbolsAsync(string? projectKey, string? name, CancellationToken cancellationToken)
    {
        var query = _db.Symbols.AsQueryable();
        if (!string.IsNullOrWhiteSpace(projectKey))
        {
            query = query.Where(symbol => symbol.ProjectKey == projectKey);
        }

        if (!string.IsNullOrWhiteSpace(name))
        {
            query = query.Where(symbol => symbol.Name.Contains(name));
        }

        return await query.Take(100).ToListAsync(cancellationToken);
    }

    public async Task AddArtifactAsync(GeneratedArtifact artifact, CancellationToken cancellationToken)
    {
        _db.Artifacts.Add(artifact);
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<GeneratedArtifact>> ListArtifactsAsync(Guid projectId, CancellationToken cancellationToken) =>
        await _db.Artifacts.Where(artifact => artifact.ProjectId == projectId).ToListAsync(cancellationToken);

    public async Task SaveBlueprintAsync(BlueprintRecord record, CancellationToken cancellationToken)
    {
        var existing = await _db.Blueprints.FirstOrDefaultAsync(item => item.ProjectId == record.ProjectId, cancellationToken);
        if (existing is null)
        {
            if (record.Version <= 0)
            {
                record.Version = 1;
            }

            _db.Blueprints.Add(record);
        }
        else
        {
            var changed = !string.Equals(existing.Json, record.Json, StringComparison.Ordinal);
            existing.Json = record.Json;
            existing.Approved = record.Approved;
            existing.ApprovedBy = record.ApprovedBy;
            existing.UpdatedAt = record.UpdatedAt;
            existing.DocumentKind = record.DocumentKind ?? existing.DocumentKind;
            if (changed)
            {
                existing.Version = existing.Version <= 0 ? 2 : existing.Version + 1;
            }
            else if (record.Version > existing.Version)
            {
                existing.Version = record.Version;
            }
        }

        await _db.SaveChangesAsync(cancellationToken);
    }

    public Task<BlueprintRecord?> GetBlueprintAsync(Guid projectId, CancellationToken cancellationToken) =>
        _db.Blueprints.FirstOrDefaultAsync(record => record.ProjectId == projectId, cancellationToken);
}
