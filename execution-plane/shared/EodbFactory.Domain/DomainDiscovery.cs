using System.Text.Json;
using System.Text.Json.Serialization;

namespace EodbFactory.Domain;

public enum DiscoveryStatus
{
    HighConfidence = 1,
    Ambiguous = 2,
    LowConfidence = 3,
    Inconclusive = 4
}

public enum PackAvailability
{
    Available = 1,
    Unavailable = 2,
    NotApplicable = 3
}

public enum ConfirmationStatus
{
    Pending = 1,
    Confirmed = 2,
    Rejected = 3,
    ReassessmentRequested = 4
}

public enum EvidenceStrength
{
    Strong = 1,
    Weak = 2
}

public static class DiscoveryStatusParser
{
    public static string Format(DiscoveryStatus status) => status switch
    {
        DiscoveryStatus.HighConfidence => nameof(DiscoveryStatus.HighConfidence),
        DiscoveryStatus.Ambiguous => nameof(DiscoveryStatus.Ambiguous),
        DiscoveryStatus.LowConfidence => nameof(DiscoveryStatus.LowConfidence),
        DiscoveryStatus.Inconclusive => nameof(DiscoveryStatus.Inconclusive),
        _ => throw new InvalidOperationException($"Discovery status '{status}' is invalid.")
    };

    public static DiscoveryStatus Parse(string? text) => text switch
    {
        "HighConfidence" => DiscoveryStatus.HighConfidence,
        "Ambiguous" => DiscoveryStatus.Ambiguous,
        "LowConfidence" => DiscoveryStatus.LowConfidence,
        "Inconclusive" => DiscoveryStatus.Inconclusive,
        _ => throw new InvalidOperationException($"Discovery status '{text}' is invalid.")
    };
}

public static class PackAvailabilityParser
{
    public static string Format(PackAvailability availability) => availability switch
    {
        PackAvailability.Available => nameof(PackAvailability.Available),
        PackAvailability.Unavailable => nameof(PackAvailability.Unavailable),
        PackAvailability.NotApplicable => nameof(PackAvailability.NotApplicable),
        _ => throw new InvalidOperationException($"Pack availability '{availability}' is invalid.")
    };

    public static PackAvailability Parse(string? text) => text switch
    {
        "Available" => PackAvailability.Available,
        "Unavailable" => PackAvailability.Unavailable,
        "NotApplicable" => PackAvailability.NotApplicable,
        _ => throw new InvalidOperationException($"Pack availability '{text}' is invalid.")
    };
}

public static class ConfirmationStatusParser
{
    public static string Format(ConfirmationStatus status) => status switch
    {
        ConfirmationStatus.Pending => nameof(ConfirmationStatus.Pending),
        ConfirmationStatus.Confirmed => nameof(ConfirmationStatus.Confirmed),
        ConfirmationStatus.Rejected => nameof(ConfirmationStatus.Rejected),
        ConfirmationStatus.ReassessmentRequested => nameof(ConfirmationStatus.ReassessmentRequested),
        _ => throw new InvalidOperationException($"Confirmation status '{status}' is invalid.")
    };

    public static ConfirmationStatus Parse(string? text) => text switch
    {
        "Pending" => ConfirmationStatus.Pending,
        "Confirmed" => ConfirmationStatus.Confirmed,
        "Rejected" => ConfirmationStatus.Rejected,
        "ReassessmentRequested" => ConfirmationStatus.ReassessmentRequested,
        _ => throw new InvalidOperationException($"Confirmation status '{text}' is invalid.")
    };
}

public static class EvidenceStrengthParser
{
    public static string Format(EvidenceStrength strength) => strength switch
    {
        EvidenceStrength.Strong => nameof(EvidenceStrength.Strong),
        EvidenceStrength.Weak => nameof(EvidenceStrength.Weak),
        _ => throw new InvalidOperationException($"Evidence strength '{strength}' is invalid.")
    };

    public static EvidenceStrength Parse(string? text) => text switch
    {
        "Strong" => EvidenceStrength.Strong,
        "Weak" => EvidenceStrength.Weak,
        _ => throw new InvalidOperationException($"Evidence strength '{text}' is invalid.")
    };
}

public sealed class DiscoveryStatusJsonConverter : JsonConverter<DiscoveryStatus>
{
    public override DiscoveryStatus Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        reader.TokenType == JsonTokenType.String
            ? DiscoveryStatusParser.Parse(reader.GetString())
            : throw new JsonException("Discovery status must be a named value.");

    public override void Write(Utf8JsonWriter writer, DiscoveryStatus value, JsonSerializerOptions options) =>
        writer.WriteStringValue(DiscoveryStatusParser.Format(value));
}

public sealed class PackAvailabilityJsonConverter : JsonConverter<PackAvailability>
{
    public override PackAvailability Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        reader.TokenType == JsonTokenType.String
            ? PackAvailabilityParser.Parse(reader.GetString())
            : throw new JsonException("Pack availability must be a named value.");

    public override void Write(Utf8JsonWriter writer, PackAvailability value, JsonSerializerOptions options) =>
        writer.WriteStringValue(PackAvailabilityParser.Format(value));
}

public sealed class ConfirmationStatusJsonConverter : JsonConverter<ConfirmationStatus>
{
    public override ConfirmationStatus Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        reader.TokenType == JsonTokenType.String
            ? ConfirmationStatusParser.Parse(reader.GetString())
            : throw new JsonException("Confirmation status must be a named value.");

    public override void Write(Utf8JsonWriter writer, ConfirmationStatus value, JsonSerializerOptions options) =>
        writer.WriteStringValue(ConfirmationStatusParser.Format(value));
}

public sealed class DomainEvidenceText
{
    public string DocumentName { get; init; } = "";
    public string Locator { get; init; } = "";
    public string Text { get; init; } = "";
    public string Kind { get; init; } = "document";
}

public sealed class DomainEvidenceMatch
{
    public string DomainId { get; set; } = "";
    public string Term { get; set; } = "";
    public string Strength { get; set; } = "";
    public string DocumentName { get; set; } = "";
    public string Locator { get; set; } = "";
    public string Kind { get; set; } = "";
}

public sealed class DomainCandidateScore
{
    public string DomainId { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public double Score { get; set; }
    public int StrongSignals { get; set; }
    public int WeakSignals { get; set; }
    public bool Identified { get; set; }
    public string PackAvailability { get; set; } = "";
    public string? PackId { get; set; }
    public string? PackVersion { get; set; }
    public string? PackMaturity { get; set; }
    public string Reason { get; set; } = "";
}

public sealed class PackSliceReport
{
    public string Id { get; set; } = "";
    public string Status { get; set; } = "";
}

public sealed class DomainAssessment
{
    public string? DetectedDomainId { get; init; }
    public string? DetectedSubdomain { get; init; }
    public double Confidence { get; init; }
    public DiscoveryStatus DiscoveryStatus { get; init; }
    public PackAvailability PackAvailability { get; init; }
    public string? CandidatePackId { get; init; }
    public string? CandidatePackVersion { get; init; }
    public string? PackMaturity { get; init; }
    public IReadOnlyList<PackSliceReport> Slices { get; init; } = [];
    public IReadOnlyList<DomainCandidateScore> Alternatives { get; init; } = [];
    public IReadOnlyList<DomainEvidenceMatch> Evidence { get; init; } = [];
    public string Reason { get; init; } = "";
    public string RankingExplanation { get; init; } = "";
}

public interface IDomainDetector
{
    DomainAssessment Assess(IReadOnlyList<DomainEvidenceText> evidence);
}

public sealed class DomainDiscoveryRecord
{
    public Guid Id { get; set; }
    public Guid ProjectId { get; set; }
    public int Sequence { get; set; }
    public string? DetectedDomainId { get; set; }
    public string? DetectedSubdomain { get; set; }
    public double Confidence { get; set; }
    public string AlternativesJson { get; set; } = "[]";
    public string EvidenceJson { get; set; } = "[]";
    public string? CandidatePackId { get; set; }
    public string? CandidatePackVersion { get; set; }
    public string? PackMaturity { get; set; }
    public string SlicesJson { get; set; } = "[]";
    public PackAvailability PackAvailability { get; set; }
    public DiscoveryStatus DiscoveryStatus { get; set; }
    public ConfirmationStatus ConfirmationStatus { get; set; }
    public string? ConfirmationActor { get; set; }
    public DateTimeOffset? ConfirmedAt { get; set; }
    public string? ConfirmationNote { get; set; }
    public string? ConfirmedDomainId { get; set; }
    public string? ConfirmedPackId { get; set; }
    public string? ConfirmedPackVersion { get; set; }
    public string? ConfirmedPackMaturity { get; set; }
    public string ConfirmedSlicesJson { get; set; } = "[]";
    public string Reason { get; set; } = "";
    public string RankingExplanation { get; set; } = "";
    public string AssessmentFingerprint { get; set; } = "";
    public bool Current { get; set; } = true;
    public DateTimeOffset CreatedAt { get; set; }
}

public sealed class DomainDiscoveryView
{
    public Guid Id { get; set; }
    public Guid ProjectId { get; set; }
    public int Sequence { get; set; }
    public string? DetectedDomainId { get; set; }
    public string? DetectedSubdomain { get; set; }
    public double Confidence { get; set; }
    public IReadOnlyList<DomainCandidateScore> Alternatives { get; set; } = [];
    public IReadOnlyList<DomainEvidenceMatch> Evidence { get; set; } = [];
    public string? CandidatePackId { get; set; }
    public string? CandidatePackVersion { get; set; }
    public string? PackMaturity { get; set; }
    public IReadOnlyList<PackSliceReport> Slices { get; set; } = [];
    public PackAvailability PackAvailability { get; set; }
    public DiscoveryStatus DiscoveryStatus { get; set; }
    public ConfirmationStatus ConfirmationStatus { get; set; }
    public string? ConfirmationActor { get; set; }
    public DateTimeOffset? ConfirmedAt { get; set; }
    public string? ConfirmationNote { get; set; }
    public string? ConfirmedDomainId { get; set; }
    public string? ConfirmedPackId { get; set; }
    public string? ConfirmedPackVersion { get; set; }
    public bool IdentityVerified { get; set; }
    public string Generation { get; set; } = "Discovery does not authorize code generation.";
    public string Reason { get; set; } = "";
    public string RankingExplanation { get; set; } = "";
    public bool HumanDecisionPreserved { get; set; }
    public string? Notice { get; set; }
    public Guid? PreviousDiscoveryId { get; set; }
    public string? PreviousConfirmationStatus { get; set; }
    public string? PreviousActor { get; set; }
    public DateTimeOffset? PreviousConfirmedAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

public interface IDomainDiscoveryStore
{
    Task<IReadOnlyList<DomainDiscoveryRecord>> ListAsync(Guid projectId, CancellationToken cancellationToken);
    Task AddAsync(DomainDiscoveryRecord record, CancellationToken cancellationToken);
    Task UpdateAsync(DomainDiscoveryRecord record, CancellationToken cancellationToken);
}

public interface IDomainDiscoveryService
{
    Task<DomainDiscoveryView> StartAsync(Guid projectId, CancellationToken cancellationToken);
    Task<DomainDiscoveryView?> GetCurrentAsync(Guid projectId, CancellationToken cancellationToken);
    Task<DomainDiscoveryView> ConfirmAsync(Guid projectId, Guid discoveryId, string? domainId, string? actor, string? note, CancellationToken cancellationToken);
    Task<DomainDiscoveryView> RejectAsync(Guid projectId, Guid discoveryId, string? actor, string? note, CancellationToken cancellationToken);
    Task<DomainDiscoveryView> ReassessAsync(Guid projectId, Guid discoveryId, string? actor, string? note, CancellationToken cancellationToken);
}
