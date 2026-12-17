using System.Text.RegularExpressions;

namespace EodbFactory.Domain;

public sealed record StatementAssessment(
    StatementStatus Status,
    string RuleId,
    string Basis,
    string? Evidence,
    string? Clarification);

public static class StatementAssessor
{
    private static readonly Regex Obligation = new(
        @"\b(shall|must)\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private static readonly Regex Recommendation = new(
        @"\b(recommend(?:ed|ation)?s?|suggestions?|suggested|consider)\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private static readonly Regex Actor = new(
        @"\bthe ([A-Za-z]{2,40}) (shall|must)\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private static readonly Regex Number = new(@"\d+", RegexOptions.CultureInvariant | RegexOptions.Compiled);

    public static StatementAssessment Assess(DraftRequirement draft)
    {
        var text = draft.Text ?? "";
        var hasProvenance = !string.IsNullOrWhiteSpace(draft.DocumentName) && !string.IsNullOrWhiteSpace(draft.Locator);
        if (!hasProvenance)
        {
            return new StatementAssessment(
                StatementStatus.Unresolved,
                "missing-provenance",
                "The source document or location was not recorded. No page or line number was invented.",
                null,
                "Provide the document name and the location of this sentence.");
        }

        if (draft.Ambiguous)
        {
            return new StatementAssessment(
                StatementStatus.Unresolved,
                "ambiguous-wording",
                "The sentence contains vague wording or uses should or will without shall or must. No fee, stage, department, or payment rule was inferred.",
                text,
                "Ask the business stakeholder to replace this wording with an obligatory statement, or to confirm that no requirement is intended.");
        }

        if (Obligation.IsMatch(text))
        {
            return Explicit(text);
        }

        if (Recommendation.IsMatch(text))
        {
            return new StatementAssessment(
                StatementStatus.Suggested,
                "recommendation-sentence",
                "The sentence is a recommendation. It is not an accepted business requirement until a person accepts it.",
                text,
                null);
        }

        if (text.Length >= 20)
        {
            return Explicit(text);
        }

        return new StatementAssessment(
            StatementStatus.Unresolved,
            "insufficient-support",
            "The sentence does not establish a requirement.",
            string.IsNullOrWhiteSpace(text) ? null : text,
            "Ask the business stakeholder what outcome is required.");
    }

    public static StatementAssessment FromModelClaim(string? claimedStatus, string? evidenceQuote, string? basis, string? documentText, string? locator)
    {
        var status = StatementStatusParser.Parse(claimedStatus);
        var quote = evidenceQuote?.Trim() ?? "";
        var located = !string.IsNullOrWhiteSpace(locator);
        var quoteInDocument = quote.Length > 0 && (documentText?.Contains(quote, StringComparison.Ordinal) ?? false);
        if (status == StatementStatus.Explicit)
        {
            if (!located || !quoteInDocument)
            {
                return RejectedClaim(
                    "A model claimed Explicit without a quote that appears in the document at a recorded location. The claim was not accepted.",
                    "Cite the document sentence and its location, or leave the statement unresolved.");
            }

            return Explicit(quote);
        }

        if (status == StatementStatus.Inferred)
        {
            if (!located || !quoteInDocument || string.IsNullOrWhiteSpace(basis) || IntroducesNumber(basis, quote))
            {
                return RejectedClaim(
                    "A model claimed Inferred without the quoted sentence, its location, and a reason that stays inside that sentence. The claim was not accepted.",
                    "Provide the supporting sentence, its location, and the reason for the inference.");
            }

            return new StatementAssessment(
                StatementStatus.Inferred,
                "model-inference",
                basis.Trim(),
                quote,
                null);
        }

        if (status == StatementStatus.Suggested)
        {
            return new StatementAssessment(
                StatementStatus.Suggested,
                "model-recommendation",
                "Model recommendation. " + (string.IsNullOrWhiteSpace(basis) ? "No supporting reason was provided." : basis.Trim()),
                quote.Length == 0 ? null : quote,
                null);
        }

        return new StatementAssessment(
            StatementStatus.Unresolved,
            "model-unresolved",
            string.IsNullOrWhiteSpace(basis) ? "The model left the statement unresolved." : basis.Trim(),
            quote.Length == 0 ? null : quote,
            "Ask the business stakeholder for the missing information.");
    }

    public static IReadOnlyList<RequirementRecord> InferActors(IReadOnlyList<RequirementRecord> records)
    {
        var inferred = new List<RequirementRecord>();
        foreach (var source in records)
        {
            if (source.StatementStatus != StatementStatus.Explicit || string.IsNullOrWhiteSpace(source.Text))
            {
                continue;
            }

            var match = Actor.Match(source.Text);
            if (!match.Success)
            {
                continue;
            }

            var role = match.Groups[1].Value;
            inferred.Add(new RequirementRecord
            {
                Id = Guid.NewGuid(),
                ProjectId = source.ProjectId,
                Text = $"The document names the actor \"{role}\" for {source.RequirementKey}.",
                Classification = "",
                ModuleKey = null,
                Confidence = 0,
                Ambiguous = false,
                SourceDocument = source.SourceDocument,
                SourceLocator = source.SourceLocator,
                GapReason = null,
                StatementStatus = StatementStatus.Inferred,
                StatementRuleId = "actor-named-in-statement",
                StatementBasis = $"The word \"{role}\" is the actor in that sentence. This record adds no duty, charge, or approval step.",
                StatementEvidence = source.Text,
                ClarificationNeeded = null,
                EvidenceRequirementKey = source.RequirementKey,
                StatementReview = null
            });
        }

        return inferred;
    }

    public static void ApplyReview(RequirementRecord record, string? decision, string? note)
    {
        if (record.StatementStatus is not (StatementStatus.Suggested or StatementStatus.Inferred))
        {
            throw new InvalidOperationException("Only a suggested or inferred statement can be accepted or rejected. This does not change an explicit or unresolved statement.");
        }

        record.StatementReview = StatementReviewParser.ParseDecision(decision);
        record.StatementReviewNote = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
    }

    public static void CarryForwardReview(IReadOnlyList<RequirementRecord> prior, IEnumerable<RequirementRecord> incoming)
    {
        foreach (var record in incoming)
        {
            if (record.StatementReview is not null ||
                record.StatementStatus is not (StatementStatus.Suggested or StatementStatus.Inferred))
            {
                continue;
            }

            var match = prior.FirstOrDefault(old =>
                old.StatementStatus == record.StatementStatus &&
                old.StatementReview is not null &&
                string.Equals(old.Text, record.Text, StringComparison.Ordinal) &&
                string.Equals(old.SourceDocument, record.SourceDocument, StringComparison.Ordinal) &&
                string.Equals(old.SourceLocator, record.SourceLocator, StringComparison.Ordinal) &&
                string.Equals(old.EvidenceRequirementKey, record.EvidenceRequirementKey, StringComparison.Ordinal));
            if (match is null)
            {
                continue;
            }

            record.StatementReview = match.StatementReview;
            record.StatementReviewNote = match.StatementReviewNote;
        }
    }

    public static bool IsGenerationInput(RequirementRecord record)
    {
        if (record.StatementStatus is null or StatementStatus.Explicit or StatementStatus.Unresolved)
        {
            return true;
        }

        return record.StatementReview == StatementReviewState.Accepted;
    }

    private static StatementAssessment Explicit(string text) => new(
        StatementStatus.Explicit,
        "document-statement",
        "The sentence is present in the uploaded document at the recorded location.",
        text,
        null);

    private static StatementAssessment RejectedClaim(string basis, string clarification) => new(
        StatementStatus.Unresolved,
        "rejected-model-claim",
        basis,
        null,
        clarification);

    private static bool IntroducesNumber(string basis, string quote)
    {
        foreach (Match match in Number.Matches(basis))
        {
            if (!quote.Contains(match.Value, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }
}
