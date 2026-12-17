using EodbFactory.Domain;
using EodbFactory.DomainPacks;
using EodbFactory.Requirements;

namespace EodbFactory.Requirements;

public sealed class RequirementPipeline : IRequirementPipeline
{
    private readonly IFactoryStore _store;
    private readonly IDocumentIntelligence _documents;
    private readonly IRequirementExtractor _extractor;
    private readonly IModuleCatalog _catalog;
    private readonly IDomainPackRegistry _packs;

    public RequirementPipeline(
        IFactoryStore store,
        IDocumentIntelligence documents,
        IRequirementExtractor extractor,
        IModuleCatalog catalog,
        IDomainPackRegistry packs)
    {
        _store = store;
        _documents = documents;
        _extractor = extractor;
        _catalog = catalog;
        _packs = packs;
    }

    public async Task<RequirementAnalysis> AnalyzeProjectAsync(Guid projectId, CancellationToken cancellationToken)
    {
        var project = await _store.GetProjectAsync(projectId, cancellationToken)
            ?? throw new InvalidOperationException("Project was not found.");
        var documents = await _store.ListDocumentsAsync(projectId, cancellationToken);
        if (documents.Count == 0)
        {
            throw new InvalidOperationException("Upload a requirement document before analysis.");
        }

        var drafts = new List<DraftRequirement>();
        foreach (var document in documents)
        {
            var extracted = await _documents.ExtractAsync(document.StoredPath, cancellationToken);
            drafts.AddRange(_extractor.Extract(extracted));
        }

        if (drafts.Count == 0)
        {
            throw new InvalidOperationException("No requirements were found in the uploaded documents. The factory will not invent them.");
        }

        var records = new List<RequirementRecord>();
        var links = new List<TraceLink>();
        var sequence = 1;
        foreach (var draft in drafts)
        {
            var matches = _catalog.Match(draft.Text, 3);
            var best = matches.FirstOrDefault();
            var classification = Classify(draft.Text, best);
            var gap = GapReason(draft, best, classification);
            var pack = _packs.Require(EodbDomainPack.DomainId, EodbDomainPack.Version);
            var domain = pack.Classify(draft.Text);
            var key = $"REQ-{project.StateCode.ToUpperInvariant()}-{sequence:0000}";
            sequence++;
            var record = new RequirementRecord
            {
                Id = Guid.NewGuid(),
                ProjectId = projectId,
                RequirementKey = key,
                Text = draft.Text,
                Classification = classification,
                ModuleKey = best?.Module.Key,
                Confidence = draft.Confidence,
                Ambiguous = draft.Ambiguous || gap is not null && classification == "new-functionality",
                SourceDocument = draft.DocumentName,
                SourceLocator = draft.Locator,
                GapReason = gap,
                UniversalKind = UniversalKindAssessor.Assess(draft.Text, draft.LineMarker),
                DomainPackId = pack.Manifest.DomainId,
                DomainPackVersion = pack.Manifest.Version,
                DomainLabel = domain?.Label
            };
            var assessment = StatementAssessor.Assess(draft);
            record.StatementStatus = assessment.Status;
            record.StatementRuleId = assessment.RuleId;
            record.StatementBasis = assessment.Basis;
            record.StatementEvidence = assessment.Evidence;
            record.ClarificationNeeded = assessment.Clarification;
            records.Add(record);

            string? ruleKey = null;
            if (draft.Text.Contains("shall", StringComparison.OrdinalIgnoreCase) ||
                draft.Text.Contains("must", StringComparison.OrdinalIgnoreCase))
            {
                ruleKey = "BR-" + key;
                links.Add(new TraceLink
                {
                    Id = Guid.NewGuid(),
                    ProjectId = projectId,
                    RequirementKey = key,
                    BusinessRuleKey = ruleKey,
                    ModuleKey = best?.Module.Key,
                    TestCaseKey = "TC-" + key
                });
            }

            if (best is not null)
            {
                foreach (var source in best.Module.Sources)
                {
                    links.Add(new TraceLink
                    {
                        Id = Guid.NewGuid(),
                        ProjectId = projectId,
                        RequirementKey = key,
                        BusinessRuleKey = ruleKey,
                        ModuleKey = best.Module.Key,
                        SourceProject = source.ProjectKey,
                        SourcePath = source.Path,
                        Symbol = source.Symbol,
                        TestCaseKey = "TC-" + key
                    });
                }
            }
        }

        foreach (var inference in StatementAssessor.InferActors(records))
        {
            inference.UniversalKind = UniversalKindAssessor.Assess(inference.Text);
            inference.RequirementKey = $"REQ-{project.StateCode.ToUpperInvariant()}-{sequence:0000}";
            sequence++;
            records.Add(inference);
        }

        await _store.SaveRequirementsAsync(projectId, records, links, cancellationToken);
        return new RequirementAnalysis { Requirements = records, Links = links };
    }

    public static string Classify(string text, ModuleMatch? best)
    {
        var value = text.ToLowerInvariant();
        if (value.Contains("non-functional", StringComparison.Ordinal) ||
            value.Contains("response time", StringComparison.Ordinal) ||
            value.Contains("availability", StringComparison.Ordinal) ||
            value.StartsWith("nfr", StringComparison.Ordinal) ||
            (value.Contains("respond", StringComparison.Ordinal) && value.Contains("second", StringComparison.Ordinal)))
        {
            return "non-functional";
        }

        if (value.Contains("payment gateway", StringComparison.Ordinal) ||
            value.Contains("integrat", StringComparison.Ordinal) ||
            value.Contains("nsws", StringComparison.Ordinal) ||
            value.Contains("digilocker", StringComparison.Ordinal) ||
            value.Contains("sms", StringComparison.Ordinal))
        {
            return "integration";
        }

        if (best is null || best.Score < 0.2)
        {
            return "new-functionality";
        }

        if (best.Module.Commonality.Equals("state-specific", StringComparison.OrdinalIgnoreCase))
        {
            return "state-specific";
        }

        if (value.Contains("department", StringComparison.Ordinal) &&
            best.Module.Key is "department-service-catalogue" or "scrutiny-query")
        {
            return "department-specific";
        }

        return "common-eodb";
    }

    private static string? GapReason(DraftRequirement draft, ModuleMatch? best, string classification)
    {
        if (draft.Ambiguous)
        {
            return "The wording is ambiguous. No fee, stage, or field was inferred beyond the sentence.";
        }

        if (classification == "new-functionality" || best is null)
        {
            return "No loaded state application was matched to this sentence.";
        }

        if (best.Module.Commonality.Equals("state-specific", StringComparison.OrdinalIgnoreCase))
        {
            return "Matched a state-specific implementation. Cite it, and do not copy its procedure or department flow.";
        }

        return null;
    }
}
