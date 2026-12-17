using System.Security.Cryptography;
using System.Text;
using EodbFactory.Domain;

namespace EodbFactory.DomainDiscovery;

public sealed class DomainDiscoveryService : IDomainDiscoveryService
{
    public const string GenerationStatement = "Discovery does not authorize code generation.";
    private readonly IDomainDiscoveryStore _discoveries;
    private readonly IFactoryStore _store;
    private readonly IDocumentIntelligence _documents;
    private readonly IDomainDetector _detector;
    private readonly IDomainPackRegistry _registry;

    public DomainDiscoveryService(
        IDomainDiscoveryStore discoveries,
        IFactoryStore store,
        IDocumentIntelligence documents,
        IDomainDetector detector,
        IDomainPackRegistry registry)
    {
        _discoveries = discoveries;
        _store = store;
        _documents = documents;
        _detector = detector;
        _registry = registry;
    }

    public async Task<DomainDiscoveryView> StartAsync(Guid projectId, CancellationToken cancellationToken)
    {
        await RequireProjectAsync(projectId, cancellationToken);
        var rows = await _discoveries.ListAsync(projectId, cancellationToken);
        var current = rows.FirstOrDefault(row => row.Current);
        if (current is not null && current.ConfirmationStatus is ConfirmationStatus.Confirmed or ConfirmationStatus.Rejected)
        {
            return View(current, rows, preserved: true, "The existing human decision was kept. Request reassessment before a new assessment can replace it.");
        }

        var evidence = await ReadEvidenceAsync(projectId, cancellationToken);
        var fingerprint = Fingerprint(evidence);
        if (current is not null && current.ConfirmationStatus == ConfirmationStatus.Pending && current.AssessmentFingerprint == fingerprint)
        {
            return View(current, rows, preserved: false, null);
        }

        var assessment = _detector.Assess(evidence);
        if (current is not null)
        {
            current.Current = false;
            await _discoveries.UpdateAsync(current, cancellationToken);
        }

        var record = RecordFrom(projectId, rows.Count == 0 ? 1 : rows.Max(row => row.Sequence) + 1, assessment, fingerprint);
        await _discoveries.AddAsync(record, cancellationToken);
        rows = await _discoveries.ListAsync(projectId, cancellationToken);
        return View(record, rows, preserved: false, null);
    }

    public async Task<DomainDiscoveryView?> GetCurrentAsync(Guid projectId, CancellationToken cancellationToken)
    {
        await RequireProjectAsync(projectId, cancellationToken);
        var rows = await _discoveries.ListAsync(projectId, cancellationToken);
        var current = rows.FirstOrDefault(row => row.Current);
        return current is null ? null : View(current, rows, preserved: false, null);
    }

    public async Task<DomainDiscoveryView> ConfirmAsync(Guid projectId, Guid discoveryId, string? domainId, string? actor, string? note, CancellationToken cancellationToken)
    {
        var (record, rows) = await CurrentAsync(projectId, discoveryId, cancellationToken);
        var name = Actor(actor);
        var selected = (domainId ?? "").Trim().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(selected) || selected.Length > 40 || selected.Any(character => !char.IsAsciiLetterOrDigit(character) && character != '-'))
        {
            throw new ArgumentException("A domain id from this discovery result is required.");
        }

        if (record.ConfirmationStatus == ConfirmationStatus.Confirmed && string.Equals(record.ConfirmedDomainId, selected, StringComparison.Ordinal))
        {
            return View(record, rows, preserved: true, "The same confirmation was already recorded.");
        }

        if (record.ConfirmationStatus is ConfirmationStatus.Confirmed or ConfirmationStatus.Rejected or ConfirmationStatus.ReassessmentRequested)
        {
            throw new InvalidOperationException("A human decision is already recorded for this discovery result. Request reassessment before changing it.");
        }

        var alternatives = FactoryJson.Deserialize<List<DomainCandidateScore>>(record.AlternativesJson);
        var candidate = alternatives.FirstOrDefault(item => item.DomainId.Equals(selected, StringComparison.Ordinal));
        if (candidate is null || !candidate.Identified)
        {
            throw new ArgumentException($"Domain '{selected}' is not an identified candidate in this discovery result.");
        }

        var pack = _registry.Find(selected, null);
        if (pack is null)
        {
            throw new ArgumentException($"Domain '{selected}' has no registered pack. The EODB pack is not a substitute, and discovery does not start generation.");
        }

        record.ConfirmationStatus = ConfirmationStatus.Confirmed;
        record.ConfirmationActor = name;
        record.ConfirmedAt = DateTimeOffset.UtcNow;
        record.ConfirmationNote = CleanNote(note);
        record.ConfirmedDomainId = pack.Manifest.DomainId;
        record.ConfirmedPackId = pack.Manifest.DomainId;
        record.ConfirmedPackVersion = pack.Manifest.Version;
        record.ConfirmedPackMaturity = pack.Manifest.Maturity.ToString();
        record.ConfirmedSlicesJson = FactoryJson.Serialize(pack.Manifest.Slices.Select(slice => new PackSliceReport { Id = slice.Id, Status = slice.Status.ToString() }));
        await _discoveries.UpdateAsync(record, cancellationToken);
        await AuditAsync(projectId, "domain-confirmed", $"{record.Id} {pack.Manifest.DomainId}@{pack.Manifest.Version} actor-label={name}", cancellationToken);
        return View(record, rows, preserved: false, "The supplied actor name is stored and is not a verified identity. Discovery does not authorize code generation.");
    }

    public async Task<DomainDiscoveryView> RejectAsync(Guid projectId, Guid discoveryId, string? actor, string? note, CancellationToken cancellationToken)
    {
        var (record, rows) = await CurrentAsync(projectId, discoveryId, cancellationToken);
        var name = Actor(actor);
        if (record.ConfirmationStatus == ConfirmationStatus.Rejected)
        {
            return View(record, rows, preserved: true, "The same rejection was already recorded.");
        }

        if (record.ConfirmationStatus is ConfirmationStatus.Confirmed or ConfirmationStatus.ReassessmentRequested)
        {
            throw new InvalidOperationException("A human decision is already recorded for this discovery result. Request reassessment before changing it.");
        }

        record.ConfirmationStatus = ConfirmationStatus.Rejected;
        record.ConfirmationActor = name;
        record.ConfirmedAt = DateTimeOffset.UtcNow;
        record.ConfirmationNote = CleanNote(note);
        await _discoveries.UpdateAsync(record, cancellationToken);
        await AuditAsync(projectId, "domain-rejected", $"{record.Id} actor-label={name}", cancellationToken);
        return View(record, rows, preserved: false, "The supplied actor name is stored and is not a verified identity. No pack was bound.");
    }

    public async Task<DomainDiscoveryView> ReassessAsync(Guid projectId, Guid discoveryId, string? actor, string? note, CancellationToken cancellationToken)
    {
        var (record, rows) = await CurrentAsync(projectId, discoveryId, cancellationToken);
        var name = Actor(actor);
        if (record.ConfirmationStatus == ConfirmationStatus.Pending)
        {
            record.ConfirmationStatus = ConfirmationStatus.ReassessmentRequested;
            record.ConfirmationActor = name;
            record.ConfirmedAt = DateTimeOffset.UtcNow;
        }

        record.ConfirmationNote = CleanNote(note) ?? record.ConfirmationNote;
        record.Current = false;
        await _discoveries.UpdateAsync(record, cancellationToken);
        await AuditAsync(projectId, "domain-reassessment-requested", $"{record.Id} actor-label={name}", cancellationToken);
        return await StartAsync(projectId, cancellationToken);
    }

    private async Task<(DomainDiscoveryRecord Record, IReadOnlyList<DomainDiscoveryRecord> Rows)> CurrentAsync(Guid projectId, Guid discoveryId, CancellationToken cancellationToken)
    {
        await RequireProjectAsync(projectId, cancellationToken);
        var rows = await _discoveries.ListAsync(projectId, cancellationToken);
        var record = rows.FirstOrDefault(row => row.Id == discoveryId);
        if (record is null)
        {
            throw new InvalidOperationException("Discovery result was not found.");
        }

        if (!record.Current)
        {
            throw new InvalidOperationException("This discovery result is no longer current.");
        }

        return (record, rows);
    }

    private async Task RequireProjectAsync(Guid projectId, CancellationToken cancellationToken)
    {
        _ = await _store.GetProjectAsync(projectId, cancellationToken) ?? throw new InvalidOperationException("Project was not found.");
    }

    private async Task<List<DomainEvidenceText>> ReadEvidenceAsync(Guid projectId, CancellationToken cancellationToken)
    {
        var evidence = new List<DomainEvidenceText>();
        foreach (var document in await _store.ListDocumentsAsync(projectId, cancellationToken))
        {
            if (string.IsNullOrWhiteSpace(document.StoredPath) || !File.Exists(document.StoredPath))
            {
                evidence.Add(new DomainEvidenceText
                {
                    DocumentName = document.FileName,
                    Locator = "unavailable",
                    Text = "",
                    Kind = "document"
                });
                continue;
            }

            var extracted = await _documents.ExtractAsync(document.StoredPath, cancellationToken);
            foreach (var segment in extracted.Segments)
            {
                evidence.Add(new DomainEvidenceText
                {
                    DocumentName = document.FileName,
                    Locator = segment.Locator,
                    Text = segment.Text,
                    Kind = segment.Text.TrimStart().StartsWith('#') ? "heading" : "document"
                });
            }
        }

        foreach (var requirement in await _store.ListRequirementsAsync(projectId, cancellationToken))
        {
            evidence.Add(new DomainEvidenceText
            {
                DocumentName = requirement.SourceDocument,
                Locator = requirement.SourceLocator,
                Text = requirement.Text,
                Kind = "requirement"
            });
        }

        return evidence;
    }

    private static DomainDiscoveryRecord RecordFrom(Guid projectId, int sequence, DomainAssessment assessment, string fingerprint) => new()
    {
        Id = Guid.NewGuid(),
        ProjectId = projectId,
        Sequence = sequence,
        DetectedDomainId = assessment.DetectedDomainId,
        DetectedSubdomain = assessment.DetectedSubdomain,
        Confidence = assessment.Confidence,
        AlternativesJson = FactoryJson.Serialize(assessment.Alternatives),
        EvidenceJson = FactoryJson.Serialize(assessment.Evidence),
        CandidatePackId = assessment.CandidatePackId,
        CandidatePackVersion = assessment.CandidatePackVersion,
        PackMaturity = assessment.PackMaturity,
        SlicesJson = FactoryJson.Serialize(assessment.Slices),
        PackAvailability = assessment.PackAvailability,
        DiscoveryStatus = assessment.DiscoveryStatus,
        ConfirmationStatus = ConfirmationStatus.Pending,
        Reason = assessment.Reason,
        RankingExplanation = assessment.RankingExplanation,
        AssessmentFingerprint = fingerprint,
        Current = true,
        CreatedAt = DateTimeOffset.UtcNow
    };

    private static DomainDiscoveryView View(DomainDiscoveryRecord record, IReadOnlyList<DomainDiscoveryRecord> rows, bool preserved, string? notice)
    {
        var previous = rows
            .Where(row => row.Id != record.Id && row.ConfirmationStatus is ConfirmationStatus.Confirmed or ConfirmationStatus.Rejected or ConfirmationStatus.ReassessmentRequested)
            .OrderByDescending(row => row.Sequence)
            .FirstOrDefault();
        var confirmed = record.ConfirmationStatus == ConfirmationStatus.Confirmed;
        return new DomainDiscoveryView
        {
            Id = record.Id,
            ProjectId = record.ProjectId,
            Sequence = record.Sequence,
            DetectedDomainId = record.DetectedDomainId,
            DetectedSubdomain = record.DetectedSubdomain,
            Confidence = record.Confidence,
            Alternatives = FactoryJson.Deserialize<List<DomainCandidateScore>>(record.AlternativesJson),
            Evidence = FactoryJson.Deserialize<List<DomainEvidenceMatch>>(record.EvidenceJson),
            CandidatePackId = confirmed ? record.ConfirmedPackId : record.CandidatePackId,
            CandidatePackVersion = confirmed ? record.ConfirmedPackVersion : record.CandidatePackVersion,
            PackMaturity = confirmed ? record.ConfirmedPackMaturity : record.PackMaturity,
            Slices = FactoryJson.Deserialize<List<PackSliceReport>>(confirmed ? record.ConfirmedSlicesJson : record.SlicesJson),
            PackAvailability = record.PackAvailability,
            DiscoveryStatus = record.DiscoveryStatus,
            ConfirmationStatus = record.ConfirmationStatus,
            ConfirmationActor = record.ConfirmationActor,
            ConfirmedAt = record.ConfirmedAt,
            ConfirmationNote = record.ConfirmationNote,
            ConfirmedDomainId = record.ConfirmedDomainId,
            ConfirmedPackId = record.ConfirmedPackId,
            ConfirmedPackVersion = record.ConfirmedPackVersion,
            IdentityVerified = false,
            Generation = GenerationStatement,
            Reason = record.Reason,
            RankingExplanation = record.RankingExplanation,
            HumanDecisionPreserved = preserved,
            Notice = notice,
            PreviousDiscoveryId = previous?.Id,
            PreviousConfirmationStatus = previous is null ? null : ConfirmationStatusParser.Format(previous.ConfirmationStatus),
            PreviousActor = previous?.ConfirmationActor,
            PreviousConfirmedAt = previous?.ConfirmedAt,
            CreatedAt = record.CreatedAt
        };
    }

    private async Task AuditAsync(Guid projectId, string action, string detail, CancellationToken cancellationToken) =>
        await _store.AddAuditAsync(new AuditEntry
        {
            Id = Guid.NewGuid(),
            Actor = "domain-discovery",
            Action = action,
            Detail = projectId + " " + detail,
            At = DateTimeOffset.UtcNow
        }, cancellationToken);

    private static string Actor(string? actor)
    {
        var name = (actor ?? "").Trim();
        if (name.Length == 0 || name.Length > 200)
        {
            throw new ArgumentException("Actor is required. The supplied name is stored and is not a verified identity.");
        }

        return name;
    }

    private static string? CleanNote(string? note)
    {
        var value = (note ?? "").Trim();
        if (value.Length == 0)
        {
            return null;
        }

        return value.Length <= 1000 ? value : value[..1000];
    }

    private static string Fingerprint(IReadOnlyList<DomainEvidenceText> evidence)
    {
        var text = string.Join('\n', evidence.Select(item => item.DocumentName + "|" + item.Locator + "|" + item.Kind + "|" + item.Text));
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
    }
}
