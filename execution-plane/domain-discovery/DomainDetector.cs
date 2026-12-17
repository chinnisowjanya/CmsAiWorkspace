using System.Globalization;
using System.Text.RegularExpressions;
using EodbFactory.Domain;
using EodbFactory.DomainPacks;

namespace EodbFactory.DomainDiscovery;

public sealed class DomainDetector : IDomainDetector
{
    private readonly IDomainPackRegistry _registry;
    private readonly DomainDiscoveryOptions _options;

    public DomainDetector(IDomainPackRegistry registry, DomainDiscoveryOptions options)
    {
        _registry = registry;
        _options = options;
    }

    public DomainAssessment Assess(IReadOnlyList<DomainEvidenceText> evidence)
    {
        _options.EnsureValid();
        var items = (evidence ?? []).Where(item => !string.IsNullOrWhiteSpace(item.Text)).Take(500).ToList();
        if (items.Count == 0)
        {
            return Empty("No documents or requirement evidence were supplied.");
        }

        var scored = new List<ScoredDomain>();
        foreach (var profile in DomainSignalCatalog.Profiles)
        {
            var matches = Match(profile, items);
            if (matches.Count == 0)
            {
                continue;
            }

            var strong = matches.Select(match => match.Term).Where(term => matches.Any(item => item.Term == term && item.Strength == "Strong")).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            var weak = matches.Where(match => match.Strength == "Weak").Select(match => match.Term).Distinct(StringComparer.OrdinalIgnoreCase)
                .Where(term => !strong.Any(phrase => phrase.Contains(term, StringComparison.OrdinalIgnoreCase)))
                .ToList();
            var score = Math.Min(1d, Math.Round(strong.Count * DomainSignalCatalog.StrongWeight + weak.Count * DomainSignalCatalog.WeakWeight, 2, MidpointRounding.AwayFromZero));
            var domainIdentified = strong.Count >= 1;
            var pack = _registry.Find(profile.DomainId, null);
            scored.Add(new ScoredDomain(profile, score, strong, weak, domainIdentified, matches, pack));
        }

        if (scored.Count == 0)
        {
            return Empty("No domain signal matched. Generic words were not treated as a domain.");
        }

        var ranked = scored
            .OrderByDescending(item => item.Score)
            .ThenByDescending(item => item.Strong.Count)
            .ThenBy(item => item.Profile.DomainId, StringComparer.Ordinal)
            .ToList();
        var top = ranked[0];
        var second = ranked.Count > 1 ? ranked[1] : null;
        var margin = second is null ? 1d : Math.Round(top.Score - second.Score, 2, MidpointRounding.AwayFromZero);
        var identified = ranked.Where(item => item.Identified).ToList();
        var topIdentified = identified.FirstOrDefault();
        var nextIdentified = identified.Skip(1).FirstOrDefault();
        var identifiedMargin = nextIdentified is null || topIdentified is null
            ? 1d
            : Math.Round(topIdentified.Score - nextIdentified.Score, 2, MidpointRounding.AwayFromZero);

        DiscoveryStatus status;
        ScoredDomain? selected = null;
        string reason;
        if (topIdentified is null)
        {
            status = DiscoveryStatus.Inconclusive;
            reason = "Only weak terms matched. One weak term is not enough to identify a domain.";
        }
        else if (nextIdentified is not null && identifiedMargin < _options.AlternativeMargin)
        {
            status = DiscoveryStatus.Ambiguous;
            reason = "More than one domain has a strong signal, and the score margin is below DomainDiscovery:AlternativeMargin. No domain was selected.";
        }
        else if (topIdentified.Score < _options.ConfirmationThreshold || topIdentified.Strong.Count + topIdentified.Weak.Count < 2)
        {
            status = DiscoveryStatus.LowConfidence;
            selected = topIdentified;
            reason = topIdentified.Strong.Count + topIdentified.Weak.Count < 2
                ? "A single strong phrase identifies a candidate, and that is below the evidence required for a high-confidence result."
                : "The leading domain is below DomainDiscovery:ConfirmationThreshold.";
        }
        else
        {
            status = DiscoveryStatus.HighConfidence;
            selected = topIdentified;
            reason = "The leading domain meets DomainDiscovery:ConfirmationThreshold and DomainDiscovery:AlternativeMargin. A person must still confirm it before it is bound to the project.";
        }

        var packAvailability = PackAvailability.NotApplicable;
        string? packId = null;
        string? packVersion = null;
        string? maturity = null;
        IReadOnlyList<PackSliceReport> slices = [];
        if (selected is not null)
        {
            if (selected.Pack is null)
            {
                packAvailability = PackAvailability.Unavailable;
                reason += $" No domain pack is registered for '{selected.Profile.DomainId}'. The EODB pack was not substituted. Generation is not available.";
            }
            else
            {
                packAvailability = PackAvailability.Available;
                packId = selected.Pack.Manifest.DomainId;
                packVersion = selected.Pack.Manifest.Version;
                maturity = selected.Pack.Manifest.Maturity.ToString();
                slices = SlicesOf(selected.Pack);
                reason += $" Registered pack {packId}@{packVersion} is available. Discovery does not authorize generation.";
            }
        }

        var ranking = string.Create(CultureInfo.InvariantCulture, $"Leading score {top.Score:0.00}. Configured threshold {_options.ConfirmationThreshold:0.00}. Configured margin {_options.AlternativeMargin:0.00}. Observed margin {margin:0.00}.");
        if (second is not null)
        {
            ranking += string.Create(CultureInfo.InvariantCulture, $" Next domain {second.Profile.DomainId} scored {second.Score:0.00}.");
        }

        return new DomainAssessment
        {
            DetectedDomainId = selected?.Profile.DomainId,
            DetectedSubdomain = selected is null ? null : Subdomain(selected),
            Confidence = selected?.Score ?? top.Score,
            DiscoveryStatus = status,
            PackAvailability = packAvailability,
            CandidatePackId = packId,
            CandidatePackVersion = packVersion,
            PackMaturity = maturity,
            Slices = slices,
            Alternatives = ranked.Select(ToCandidate).ToList(),
            Evidence = ranked.SelectMany(item => item.Matches).Take(40).ToList(),
            Reason = reason,
            RankingExplanation = ranking
        };
    }

    private static DomainAssessment Empty(string reason) => new()
    {
        DiscoveryStatus = DiscoveryStatus.Inconclusive,
        PackAvailability = PackAvailability.NotApplicable,
        Confidence = 0,
        Reason = reason,
        RankingExplanation = "No candidate was scored."
    };

    private static List<DomainEvidenceMatch> Match(DomainSignalProfile profile, IReadOnlyList<DomainEvidenceText> items)
    {
        var matches = new List<DomainEvidenceMatch>();
        foreach (var item in items)
        {
            var text = Normalize(item.Text);
            var spans = new List<(int Start, int Length, DomainSignal Signal)>();
            foreach (var signal in profile.Signals.Where(signal => signal.Strong))
            {
                var index = 0;
                while (index < text.Length)
                {
                    var found = text.IndexOf(signal.Phrase, index, StringComparison.OrdinalIgnoreCase);
                    if (found < 0)
                    {
                        break;
                    }

                    spans.Add((found, signal.Phrase.Length, signal));
                    index = found + signal.Phrase.Length;
                }
            }

            var accepted = new List<(int Start, int Length, DomainSignal Signal)>();
            foreach (var span in spans.OrderByDescending(span => span.Length).ThenBy(span => span.Start))
            {
                if (accepted.Any(other => span.Start < other.Start + other.Length && other.Start < span.Start + span.Length))
                {
                    continue;
                }

                accepted.Add(span);
            }

            foreach (var span in accepted)
            {
                matches.Add(new DomainEvidenceMatch
                {
                    DomainId = profile.DomainId,
                    Term = span.Signal.Phrase,
                    Strength = EvidenceStrengthParser.Format(EvidenceStrength.Strong),
                    DocumentName = item.DocumentName,
                    Locator = item.Locator,
                    Kind = item.Kind
                });
            }

            foreach (var signal in profile.Signals.Where(signal => !signal.Strong))
            {
                if (!Regex.IsMatch(text, $@"\b{Regex.Escape(signal.Phrase)}\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
                {
                    continue;
                }

                if (accepted.Any(span => span.Signal.Phrase.Contains(signal.Phrase, StringComparison.OrdinalIgnoreCase)))
                {
                    continue;
                }

                matches.Add(new DomainEvidenceMatch
                {
                    DomainId = profile.DomainId,
                    Term = signal.Phrase,
                    Strength = EvidenceStrengthParser.Format(EvidenceStrength.Weak),
                    DocumentName = item.DocumentName,
                    Locator = item.Locator,
                    Kind = item.Kind
                });
            }
        }

        return matches;
    }

    private static string? Subdomain(ScoredDomain selected)
    {
        var phrase = selected.Strong
            .Select(term => selected.Profile.Signals.FirstOrDefault(signal => signal.Phrase.Equals(term, StringComparison.OrdinalIgnoreCase)))
            .FirstOrDefault(signal => !string.IsNullOrWhiteSpace(signal?.Subdomain));
        return phrase?.Subdomain;
    }

    private static DomainCandidateScore ToCandidate(ScoredDomain scored) => new()
    {
        DomainId = scored.Profile.DomainId,
        DisplayName = scored.Profile.DisplayName,
        Score = scored.Score,
        StrongSignals = scored.Strong.Count,
        WeakSignals = scored.Weak.Count,
        Identified = scored.Identified,
        PackAvailability = PackAvailabilityParser.Format(scored.Pack is null ? PackAvailability.Unavailable : PackAvailability.Available),
        PackId = scored.Pack?.Manifest.DomainId,
        PackVersion = scored.Pack?.Manifest.Version,
        PackMaturity = scored.Pack?.Manifest.Maturity.ToString(),
        Reason = scored.Identified
            ? $"{scored.Strong.Count} strong and {scored.Weak.Count} weak signals."
            : "Weak terms only. The domain was not identified."
    };

    private static IReadOnlyList<PackSliceReport> SlicesOf(IDomainPack pack) =>
        pack.Manifest.Slices.Select(slice => new PackSliceReport
        {
            Id = slice.Id,
            Status = slice.Status.ToString()
        }).ToList();

    private static string Normalize(string text)
    {
        var value = text.Trim();
        if (value.StartsWith('#'))
        {
            value = value.TrimStart('#').Trim();
        }

        return value.Length <= 4000 ? value : value[..4000];
    }

    private sealed record ScoredDomain(
        DomainSignalProfile Profile,
        double Score,
        IReadOnlyList<string> Strong,
        IReadOnlyList<string> Weak,
        bool Identified,
        IReadOnlyList<DomainEvidenceMatch> Matches,
        IDomainPack? Pack);
}
