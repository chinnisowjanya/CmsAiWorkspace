using EodbFactory.Domain;

namespace EodbFactory.DomainPacks;

/// <summary>
/// Non-EODB domain pack backed by its own module catalogue. Classification uses pack classifications
/// and keyword matches; it does not apply EODB label rules.
/// </summary>
public sealed class GenericDomainPack : IDomainPack
{
    private readonly IModuleCatalog _catalog;

    public GenericDomainPack(
        DomainPackManifest manifest,
        IReadOnlyList<DomainKnowledgeSource> knowledgeSources,
        IModuleCatalog catalog)
    {
        Manifest = manifest;
        KnowledgeSources = knowledgeSources;
        _catalog = catalog;
        Modules = catalog.Modules.Select(EodbDomainPack.Map).ToList();
    }

    public DomainPackManifest Manifest { get; }

    public IReadOnlyList<DomainModule> Modules { get; }

    public IReadOnlyList<DomainKnowledgeSource> KnowledgeSources { get; }

    public IReadOnlyList<DomainPackValidationRule> ValidationRules => Manifest.ValidationRules;

    public DomainClassification? Classify(string text, DomainModule? best = null)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        ModuleMatch? chosen;
        if (best is null)
        {
            chosen = _catalog.Match(text, 1).FirstOrDefault();
        }
        else
        {
            var module = _catalog.Find(best.Key);
            chosen = module is null ? null : new ModuleMatch { Module = module, Score = 1 };
        }

        if (chosen is null || chosen.Score < 0.2)
        {
            return null;
        }

        var label = Manifest.Classifications.FirstOrDefault(item =>
                       item.Contains("common", StringComparison.OrdinalIgnoreCase))
                   ?? Manifest.Classifications.FirstOrDefault()
                   ?? "new-functionality";

        return new DomainClassification
        {
            Label = label,
            ModuleKey = chosen.Module.Key,
            Score = chosen.Score
        };
    }
}
