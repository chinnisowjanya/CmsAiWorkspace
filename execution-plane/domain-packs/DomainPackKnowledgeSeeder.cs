using EodbFactory.Domain;

namespace EodbFactory.DomainPacks;

/// <summary>
/// Indexes curated pack glossaries and catalogues as Domain knowledge chunks.
/// Content remains curated/illustrative; it is not marked verified.
/// </summary>
public static class DomainPackKnowledgeSeeder
{
    public static async Task SeedAsync(
        IKnowledgeIngestion ingestion,
        IDomainPackRegistry packs,
        string factoryRoot,
        CancellationToken cancellationToken)
    {
        foreach (var manifest in packs.List())
        {
            if (manifest.DomainId.Equals(EodbDomainPack.DomainId, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var pack = packs.Require(manifest.DomainId, manifest.Version);
            foreach (var source in pack.KnowledgeSources)
            {
                if (source.Kind is not ("glossary" or "process-catalogue" or "entity-catalogue" or "rule-catalogue"
                    or "capability-catalogue" or "classification-guidance"))
                {
                    continue;
                }

                var full = Path.GetFullPath(Path.Combine(factoryRoot, source.RelativePath));
                if (!File.Exists(full))
                {
                    continue;
                }

                var text = await File.ReadAllTextAsync(full, cancellationToken);
                if (string.IsNullOrWhiteSpace(text))
                {
                    continue;
                }

                await ingestion.RegisterAsync(new KnowledgeRegistrationRequest
                {
                    KnowledgeClass = KnowledgeClass.Domain,
                    Text = text.Length > 3500 ? text[..3500] : text,
                    DocumentName = Path.GetFileName(source.RelativePath),
                    Locator = source.Kind,
                    DomainPackId = manifest.DomainId,
                    DomainPackVersion = manifest.Version,
                    Symbol = $"{manifest.DomainId}:{source.Kind}",
                    SourceType = "domain-pack",
                    Sensitivity = "public"
                }, cancellationToken);
            }
        }
    }
}
