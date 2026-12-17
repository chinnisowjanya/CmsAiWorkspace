using System.Text.Json;
using EodbFactory.Domain;

namespace EodbFactory.Knowledge;

public sealed class HybridKnowledgeSearch : IKnowledgeSearch
{
    public const string IndexReason = "Keyword overlap and a local 64-dimension embedding. The score is not a verified fact.";
    public const string CatalogReason = "EODB catalogue note. This is not an indexed source fragment. The score is not a verified fact.";

    private readonly IFactoryStore _store;
    private readonly IModuleCatalog _catalog;

    public HybridKnowledgeSearch(IFactoryStore store, IModuleCatalog catalog)
    {
        _store = store;
        _catalog = catalog;
    }

    public async Task<IReadOnlyList<SearchHit>> SearchAsync(KnowledgeQuery query, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(query.Text))
        {
            return [];
        }

        var tokens = DeterministicEmbedding.Tokenize(query.Text);
        var queryVector = DeterministicEmbedding.Embed(query.Text);
        var loadKey = KnowledgeScope.UsesIsolation(query) ? null : query.ProjectKey;
        var chunks = await _store.ListChunksAsync(loadKey, cancellationToken);
        var hits = new List<SearchHit>();
        foreach (var chunk in chunks)
        {
            if (!KnowledgeScope.AcceptChunk(chunk, query))
            {
                continue;
            }

            var haystack = (chunk.Symbol + " " + chunk.Text).ToLowerInvariant();
            var keyword = tokens.Count == 0
                ? 0
                : tokens.Count(token => haystack.Contains(token, StringComparison.Ordinal)) / (double)tokens.Count;
            var embedding = Parse(chunk.EmbeddingJson);
            var cosine = Math.Max(0, DeterministicEmbedding.Cosine(queryVector, embedding));
            var score = (0.6 * keyword) + (0.4 * cosine);
            if (!string.IsNullOrWhiteSpace(chunk.Symbol) &&
                query.Text.Contains(chunk.Symbol, StringComparison.OrdinalIgnoreCase))
            {
                score += 0.35;
            }

            if (score < 0.15)
            {
                continue;
            }

            hits.Add(new SearchHit
            {
                Origin = "index",
                ChunkId = chunk.Id,
                KnowledgeClass = KnowledgeClassParser.Format(KnowledgeClassParser.Effective(chunk.KnowledgeClass)),
                RetrievalMethod = MethodOf(keyword, cosine),
                ProjectKey = chunk.ProjectKey,
                Path = KnowledgeText.PublicReference(chunk.RelativePath),
                Symbol = chunk.Symbol,
                StartLine = chunk.StartLine,
                EndLine = chunk.EndLine,
                GitCommit = chunk.GitCommit,
                Snippet = chunk.Text.Length > 700 ? chunk.Text[..700] : chunk.Text,
                Score = Math.Round(score, 4),
                DomainPackId = chunk.DomainPackId,
                DomainPackVersion = chunk.DomainPackVersion,
                TechnologyId = chunk.TechnologyId,
                TechnologyVersion = chunk.TechnologyVersion,
                FactoryProjectId = chunk.FactoryProjectId,
                SourceType = chunk.SourceType,
                DocumentName = KnowledgeText.PublicReference(chunk.DocumentName),
                Locator = chunk.Locator,
                ContentHash = chunk.ContentHash,
                Reason = IndexReason
            });
        }

        if (KnowledgeScope.IncludeCatalog(query))
        {
            foreach (var match in _catalog.Match(query.Text, 5))
            {
                foreach (var source in match.Module.Sources)
                {
                    if (!string.IsNullOrWhiteSpace(query.ProjectKey) &&
                        !source.ProjectKey.Equals(query.ProjectKey, StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    hits.Add(new SearchHit
                    {
                        Origin = "catalog",
                        KnowledgeClass = KnowledgeClassParser.Format(KnowledgeClass.Domain),
                        RetrievalMethod = "catalog",
                        ProjectKey = source.ProjectKey,
                        Path = KnowledgeText.PublicReference(source.Path),
                        Symbol = source.Symbol,
                        Snippet = source.Note,
                        Score = Math.Round(match.Score * 0.55, 4),
                        DomainPackId = KnowledgeScope.EodbPackId,
                        DomainPackVersion = KnowledgeScope.EodbPackVersion,
                        SourceType = "catalog",
                        Reason = CatalogReason
                    });
                }
            }
        }

        return hits
            .OrderByDescending(hit => hit.Score)
            .ThenBy(hit => hit.Origin, StringComparer.Ordinal)
            .ThenBy(hit => hit.Path, StringComparer.Ordinal)
            .GroupBy(hit => hit.Origin + "|" + hit.Path + "|" + (hit.Symbol ?? "") + "|" + (hit.ContentHash ?? "") + "|" + hit.Snippet)
            .Select(group => group.First())
            .Take(query.Limit <= 0 ? 20 : query.Limit)
            .ToList();
    }

    private static string MethodOf(double keyword, double cosine)
    {
        if (keyword > 0 && cosine > 0)
        {
            return "hybrid";
        }

        if (cosine > 0)
        {
            return "embedding";
        }

        return "keyword";
    }

    private static float[] Parse(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<float[]>(json) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }
}
