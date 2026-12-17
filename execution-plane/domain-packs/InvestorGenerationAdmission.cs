using EodbFactory.Domain;

namespace EodbFactory.DomainPacks;

public static class InvestorGenerationAdmission
{
    public const string DotNetPackId = "dotnet";
    public const string InvestorSliceId = "investor-application";

    public static GenerationAdmission Evaluate(string? domainId, string? technologyPackId, string? sliceId)
    {
        var domain = domainId?.Trim() ?? "";
        var technology = technologyPackId?.Trim() ?? "";
        var slice = string.IsNullOrWhiteSpace(sliceId) ? InvestorSliceId : sliceId.Trim();
        if (domain.Equals(EodbDomainPack.DomainId, StringComparison.OrdinalIgnoreCase) &&
            technology.Equals(DotNetPackId, StringComparison.OrdinalIgnoreCase) &&
            slice.Equals(InvestorSliceId, StringComparison.OrdinalIgnoreCase))
        {
            return new GenerationAdmission
            {
                Status = GenerationAdmissionStatus.Admitted,
                DomainId = EodbDomainPack.DomainId,
                TechnologyPackId = DotNetPackId,
                SliceId = InvestorSliceId,
                Reason = "Admitted for the eodb investor-application slice on the dotnet pack."
            };
        }

        return new GenerationAdmission
        {
            Status = GenerationAdmissionStatus.Unimplemented,
            DomainId = domain,
            TechnologyPackId = technology,
            SliceId = slice,
            Reason = $"Generation is Unimplemented for domain '{domain}', technology pack '{technology}', slice '{slice}'. The investor application generator runs only for domain eodb, technology pack dotnet, and slice investor-application."
        };
    }

    public static void EnsureAdmitted(string? domainId, string? technologyPackId, string? sliceId)
    {
        var admission = Evaluate(domainId, technologyPackId, sliceId);
        if (admission.Status != GenerationAdmissionStatus.Admitted)
        {
            throw new InvalidOperationException(admission.Reason);
        }
    }

    public static async Task<GenerationAdmission> WriteIfAdmittedAsync(
        string? domainId,
        string? technologyPackId,
        string? sliceId,
        SolutionBlueprint blueprint,
        IProjectGenerator generator,
        CancellationToken cancellationToken)
    {
        var admission = Evaluate(domainId, technologyPackId, sliceId);
        if (admission.Status != GenerationAdmissionStatus.Admitted)
        {
            return admission;
        }

        var path = await generator.GenerateAsync(blueprint, cancellationToken);
        return new GenerationAdmission
        {
            Status = GenerationAdmissionStatus.Admitted,
            DomainId = admission.DomainId,
            TechnologyPackId = admission.TechnologyPackId,
            SliceId = admission.SliceId,
            Reason = admission.Reason,
            OutputPath = path
        };
    }
}
