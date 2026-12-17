using EodbFactory.Domain;

namespace EodbFactory.Context;

public sealed class KnowledgeIngestionService : IKnowledgeIngestion
{
    private readonly IFactoryStore _store;
    private readonly IDocumentIntelligence _documents;
    private readonly IDomainPackRegistry _packs;
    private readonly ITechnologyPackRegistry _technologies;

    public KnowledgeIngestionService(
        IFactoryStore store,
        IDocumentIntelligence documents,
        IDomainPackRegistry packs,
        ITechnologyPackRegistry technologies)
    {
        _store = store;
        _documents = documents;
        _packs = packs;
        _technologies = technologies;
    }

    public async Task<KnowledgeRegistration> RegisterAsync(KnowledgeRegistrationRequest request, CancellationToken cancellationToken)
    {
        if (request.KnowledgeClass == KnowledgeClass.Implementation)
        {
            throw new ArgumentException("Implementation knowledge is indexed from configured source roots.");
        }

        if (string.IsNullOrWhiteSpace(request.Text))
        {
            throw new ArgumentException("Knowledge text is required.");
        }

        if (KnowledgeText.ContainsSecret(request.Text) || KnowledgeText.ContainsSecret(request.Sensitivity))
        {
            throw new ArgumentException("Knowledge text contains a secret marker and was not stored.");
        }

        var text = KnowledgeText.Bound(request.Text.Trim());
        var locator = Clean(request.Locator);
        if (locator is { Length: > 200 })
        {
            throw new ArgumentException("Locator is longer than 200 characters.");
        }

        string? documentName = null;
        string? domainPackId = null;
        string? domainPackVersion = null;
        string? technologyId = null;
        string? technologyVersion = null;
        string? factoryProjectId = null;
        var sourceType = Clean(request.SourceType);
        if (request.KnowledgeClass == KnowledgeClass.Document)
        {
            if (request.FactoryProjectId is not Guid projectId || projectId == Guid.Empty)
            {
                throw new ArgumentException("Document knowledge requires a project id.");
            }

            _ = await _store.GetProjectAsync(projectId, cancellationToken) ?? throw new InvalidOperationException("Project was not found.");
            documentName = RequireFileName(request.DocumentName);
            factoryProjectId = projectId.ToString("D");
            sourceType ??= "document";
        }
        else if (request.KnowledgeClass == KnowledgeClass.Domain)
        {
            domainPackId = Clean(request.DomainPackId) ?? throw new ArgumentException("Domain knowledge requires a domain pack id.");
            domainPackVersion = Clean(request.DomainPackVersion) ?? throw new ArgumentException("Domain knowledge requires a domain pack version.");
            var pack = _packs.Find(domainPackId, domainPackVersion) ?? throw new ArgumentException("That domain pack is not registered.");
            domainPackId = pack.Manifest.DomainId;
            domainPackVersion = pack.Manifest.Version;
            sourceType ??= "domain-pack";
        }
        else
        {
            technologyId = RequireTechnologyId(request.TechnologyId);
            technologyVersion = Clean(request.TechnologyVersion) ?? throw new ArgumentException("Technology knowledge requires a technology pack version.");
            var technology = _technologies.Find(technologyId, technologyVersion)
                ?? throw new ArgumentException("That technology pack is not registered.");
            technologyId = technology.Manifest.TechnologyId;
            technologyVersion = technology.Manifest.Version;
            sourceType ??= "technology";
        }

        var hash = KnowledgeText.Sha256(text);
        var symbol = Clean(request.Symbol);
        var existing = await _store.ListChunksAsync(null, cancellationToken);
        var current = existing.FirstOrDefault(chunk =>
            !string.Equals(chunk.RecordState, "superseded", StringComparison.OrdinalIgnoreCase) &&
            SameItem(chunk, request.KnowledgeClass, factoryProjectId, documentName, locator, domainPackId, domainPackVersion, technologyId, technologyVersion, symbol));
        if (current is not null && string.Equals(current.ContentHash, hash, StringComparison.OrdinalIgnoreCase))
        {
            return new KnowledgeRegistration
            {
                Id = current.Id,
                Action = "unchanged",
                ContentHash = current.ContentHash ?? hash,
                KnowledgeClass = KnowledgeClassParser.Format(request.KnowledgeClass)
            };
        }

        if (current is not null)
        {
            current.RecordState = "superseded";
            await _store.SaveKnowledgeChunkAsync(current, cancellationToken);
        }

        var chunk = new KnowledgeChunk
        {
            Id = Guid.NewGuid(),
            ProjectKey = "",
            RelativePath = documentName ?? technologyId ?? domainPackId ?? "",
            Symbol = symbol,
            Kind = request.KnowledgeClass.ToString().ToLowerInvariant(),
            StartLine = request.StartLine,
            EndLine = request.EndLine,
            Text = text,
            EmbeddingJson = FactoryJson.Serialize(DeterministicEmbedding.Embed(text)),
            KnowledgeClass = request.KnowledgeClass,
            FactoryProjectId = factoryProjectId,
            DomainPackId = domainPackId,
            DomainPackVersion = domainPackVersion,
            TechnologyId = technologyId,
            TechnologyVersion = technologyVersion,
            SourceType = sourceType,
            DocumentName = documentName,
            Locator = locator,
            ContentHash = hash,
            IndexedAt = DateTimeOffset.UtcNow.ToString("O"),
            RecordState = "active",
            Sensitivity = Clean(request.Sensitivity),
            RequirementKey = Clean(request.RequirementKey)
        };
        await _store.SaveKnowledgeChunkAsync(chunk, cancellationToken);
        await _store.AddAuditAsync(new AuditEntry
        {
            Id = Guid.NewGuid(),
            Actor = "knowledge-ingestion",
            Action = current is null ? "register" : "supersede",
            Detail = KnowledgeClassParser.Format(request.KnowledgeClass) + " " + chunk.Id.ToString("D"),
            At = DateTimeOffset.UtcNow
        }, cancellationToken);
        return new KnowledgeRegistration
        {
            Id = chunk.Id,
            Action = current is null ? "created" : "superseded",
            ContentHash = hash,
            KnowledgeClass = KnowledgeClassParser.Format(request.KnowledgeClass)
        };
    }

    public async Task<KnowledgeIngestReport> IngestProjectDocumentsAsync(Guid projectId, CancellationToken cancellationToken)
    {
        _ = await _store.GetProjectAsync(projectId, cancellationToken) ?? throw new InvalidOperationException("Project was not found.");
        var report = new KnowledgeIngestReport();
        foreach (var document in await _store.ListDocumentsAsync(projectId, cancellationToken))
        {
            var safeName = SafeFileName(document.FileName);
            if (safeName is null)
            {
                report.Failures.Add("A document name was not a file name and was skipped.");
                continue;
            }

            ExtractedDocument extracted;
            try
            {
                extracted = await _documents.ExtractAsync(document.StoredPath, cancellationToken);
            }
            catch (Exception)
            {
                report.Failures.Add(safeName + " could not be read.");
                continue;
            }

            foreach (var segment in extracted.Segments)
            {
                if (string.IsNullOrWhiteSpace(segment.Text))
                {
                    continue;
                }

                if (KnowledgeText.ContainsSecret(segment.Text))
                {
                    report.SkippedSecrets++;
                    continue;
                }

                try
                {
                    var registration = await RegisterAsync(new KnowledgeRegistrationRequest
                    {
                        KnowledgeClass = KnowledgeClass.Document,
                        FactoryProjectId = projectId,
                        Text = segment.Text,
                        DocumentName = safeName,
                        Locator = segment.Locator,
                        SourceType = "document"
                    }, cancellationToken);
                    switch (registration.Action)
                    {
                        case "created":
                            report.Created++;
                            break;
                        case "unchanged":
                            report.Unchanged++;
                            break;
                        default:
                            report.Superseded++;
                            break;
                    }
                }
                catch (Exception)
                {
                    report.Failures.Add(safeName + " could not be indexed.");
                }
            }
        }

        return report;
    }

    private static bool SameItem(
        KnowledgeChunk chunk,
        KnowledgeClass knowledgeClass,
        string? factoryProjectId,
        string? documentName,
        string? locator,
        string? domainPackId,
        string? domainPackVersion,
        string? technologyId,
        string? technologyVersion,
        string? symbol)
    {
        if (chunk.KnowledgeClass != knowledgeClass || !string.Equals(chunk.Locator ?? "", locator ?? "", StringComparison.Ordinal))
        {
            return false;
        }

        return knowledgeClass switch
        {
            KnowledgeClass.Document => string.Equals(chunk.FactoryProjectId, factoryProjectId, StringComparison.OrdinalIgnoreCase) &&
                                       string.Equals(chunk.DocumentName, documentName, StringComparison.OrdinalIgnoreCase),
            KnowledgeClass.Domain => string.Equals(chunk.DomainPackId, domainPackId, StringComparison.OrdinalIgnoreCase) &&
                                     string.Equals(chunk.DomainPackVersion, domainPackVersion, StringComparison.OrdinalIgnoreCase) &&
                                     string.Equals(chunk.Symbol, symbol, StringComparison.Ordinal),
            KnowledgeClass.Technology => string.Equals(chunk.TechnologyId, technologyId, StringComparison.OrdinalIgnoreCase) &&
                                         string.Equals(chunk.TechnologyVersion, technologyVersion, StringComparison.OrdinalIgnoreCase) &&
                                         string.Equals(chunk.Symbol, symbol, StringComparison.Ordinal),
            _ => false
        };
    }

    private static string RequireFileName(string? name)
    {
        var safe = SafeFileName(name);
        if (safe is null)
        {
            throw new ArgumentException("Document name must be a file name, not a path.");
        }

        return safe;
    }

    private static string? SafeFileName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Contains("..", StringComparison.Ordinal) || Path.IsPathRooted(name))
        {
            return null;
        }

        var file = Path.GetFileName(name.Trim());
        return string.IsNullOrWhiteSpace(file) ? null : file;
    }

    private static string RequireTechnologyId(string? value)
    {
        var id = Clean(value) ?? throw new ArgumentException("Technology knowledge requires a technology id.");
        if (id.Length > 40 || !char.IsLetter(id[0]) || id.Any(character => !char.IsLetterOrDigit(character) && character is not '.' and not '_' and not '-'))
        {
            throw new ArgumentException("Technology id must start with a letter and contain only letters, digits, dots, underscores, or hyphens.");
        }

        return id;
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
