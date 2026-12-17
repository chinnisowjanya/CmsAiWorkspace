using System.Text.RegularExpressions;
using EodbFactory.Domain;

namespace EodbFactory.DocumentIntelligence;

public sealed partial class RequirementTextExtractor : IRequirementExtractor
{
    [GeneratedRegex(@"^(?:(?<marker>FR|BR|NFR|REQ)[- ]?)?\d+[.\):\-]\s*(?<body>.+)$", RegexOptions.IgnoreCase)]
    private static partial Regex Numbered();

    [GeneratedRegex(@"\b(shall|must|should|will)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Normative();

    [GeneratedRegex(@"\b(recommend(?:ed|ation)?s?|suggestions?|suggested|consider)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Recommendation();

    [GeneratedRegex(@"\b(etc\.?|tbd|as applicable|reasonable|and so on|to be decided)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Vague();

    public IReadOnlyList<DraftRequirement> Extract(ExtractedDocument document)
    {
        var drafts = new List<DraftRequirement>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var segment in document.Segments)
        {
            foreach (var rawLine in segment.Text.Replace("\r\n", "\n").Split('\n'))
            {
                var line = rawLine.Trim();
                if (line.Length < 20)
                {
                    continue;
                }

                var numbered = Numbered().Match(line);
                var normative = Normative().IsMatch(line);
                var recommendation = Recommendation().IsMatch(line);
                if (!numbered.Success && !normative && !recommendation)
                {
                    continue;
                }

                var text = numbered.Success ? numbered.Groups["body"].Value.Trim() : line;
                if (text.Length < 20 || !seen.Add(text))
                {
                    continue;
                }

                var ambiguous = Vague().IsMatch(text) ||
                    (text.Contains("should", StringComparison.OrdinalIgnoreCase) &&
                     !text.Contains("shall", StringComparison.OrdinalIgnoreCase) &&
                     !text.Contains("must", StringComparison.OrdinalIgnoreCase));
                var confidence = numbered.Success && text.Contains("shall", StringComparison.OrdinalIgnoreCase)
                    ? 0.86
                    : numbered.Success
                        ? 0.78
                        : text.Contains("must", StringComparison.OrdinalIgnoreCase) || text.Contains("shall", StringComparison.OrdinalIgnoreCase)
                            ? 0.7
                            : 0.42;
                if (ambiguous)
                {
                    confidence = Math.Min(confidence, 0.5);
                }

                drafts.Add(new DraftRequirement
                {
                    Text = text,
                    Confidence = confidence,
                    Ambiguous = ambiguous,
                    Locator = segment.Locator,
                    DocumentName = document.FileName,
                    LineMarker = numbered.Success && numbered.Groups["marker"].Success
                        ? numbered.Groups["marker"].Value.ToUpperInvariant()
                        : null
                });
            }
        }

        return drafts;
    }
}
