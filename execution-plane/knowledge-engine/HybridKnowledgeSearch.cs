using System.Text.Json;
using EodbFactory.Domain;

namespace EodbFactory.Knowledge;

public sealed class HybridKnowledgeSearch : IKnowledgeSearch
{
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
        var chunks = await _store.ListChunksAsync(query.ProjectKey, cancellationToken);
        var hits = new List<SearchHit>();
        foreach (var chunk in chunks)
        {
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
                ProjectKey = chunk.ProjectKey,
                Path = chunk.RelativePath,
                Symbol = chunk.Symbol,
                StartLine = chunk.StartLine,
                EndLine = chunk.EndLine,
                GitCommit = chunk.GitCommit,
                Snippet = chunk.Text.Length > 700 ? chunk.Text[..700] : chunk.Text,
                Score = Math.Round(score, 4)
            });
        }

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
                    ProjectKey = source.ProjectKey,
                    Path = source.Path,
                    Symbol = source.Symbol,
                    Snippet = source.Note,
                    Score = Math.Round(match.Score * 0.55, 4)
                });
            }
        }

        return hits
            .OrderByDescending(hit => hit.Score)
            .ThenBy(hit => hit.Origin)
            .Take(query.Limit <= 0 ? 20 : query.Limit)
            .ToList();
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
