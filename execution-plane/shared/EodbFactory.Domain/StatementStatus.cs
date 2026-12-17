using System.Text.Json;
using System.Text.Json.Serialization;

namespace EodbFactory.Domain;

public enum StatementStatus
{
    Explicit = 1,
    Inferred = 2,
    Suggested = 3,
    Unresolved = 4
}

public enum StatementReviewState
{
    Accepted = 1,
    Rejected = 2
}

public static class StatementStatusParser
{
    public static string Format(StatementStatus status) => status switch
    {
        StatementStatus.Explicit => nameof(StatementStatus.Explicit),
        StatementStatus.Inferred => nameof(StatementStatus.Inferred),
        StatementStatus.Suggested => nameof(StatementStatus.Suggested),
        StatementStatus.Unresolved => nameof(StatementStatus.Unresolved),
        _ => throw new InvalidOperationException($"Requirement statement status '{status}' is invalid. Use Explicit, Inferred, Suggested, or Unresolved.")
    };

    public static StatementStatus Parse(string? text) => text switch
    {
        "Explicit" => StatementStatus.Explicit,
        "Inferred" => StatementStatus.Inferred,
        "Suggested" => StatementStatus.Suggested,
        "Unresolved" => StatementStatus.Unresolved,
        _ => throw new InvalidOperationException($"Requirement statement status '{text}' is invalid. Use Explicit, Inferred, Suggested, or Unresolved.")
    };

    public static StatementStatus? ParseStored(string? text) =>
        string.IsNullOrWhiteSpace(text) ? null : Parse(text);
}

public static class StatementReviewParser
{
    public static string Format(StatementReviewState review) => review switch
    {
        StatementReviewState.Accepted => nameof(StatementReviewState.Accepted),
        StatementReviewState.Rejected => nameof(StatementReviewState.Rejected),
        _ => throw new InvalidOperationException($"Requirement review '{review}' is invalid. Use Accepted or Rejected.")
    };

    public static StatementReviewState ParseDecision(string? text) => text switch
    {
        "Accepted" => StatementReviewState.Accepted,
        "Rejected" => StatementReviewState.Rejected,
        _ => throw new InvalidOperationException($"Requirement review '{text}' is invalid. Use Accepted or Rejected.")
    };

    public static StatementReviewState? ParseStored(string? text) =>
        string.IsNullOrWhiteSpace(text) ? null : ParseDecision(text);
}

public sealed class StatementStatusJsonConverter : JsonConverter<StatementStatus?>
{
    public override StatementStatus? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.Null)
        {
            return null;
        }

        if (reader.TokenType != JsonTokenType.String)
        {
            throw new JsonException("Requirement statement status must be Explicit, Inferred, Suggested, or Unresolved.");
        }

        return StatementStatusParser.Parse(reader.GetString());
    }

    public override void Write(Utf8JsonWriter writer, StatementStatus? value, JsonSerializerOptions options)
    {
        if (value is null)
        {
            writer.WriteNullValue();
            return;
        }

        writer.WriteStringValue(StatementStatusParser.Format(value.Value));
    }
}

public sealed class StatementReviewJsonConverter : JsonConverter<StatementReviewState?>
{
    public override StatementReviewState? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.Null)
        {
            return null;
        }

        if (reader.TokenType != JsonTokenType.String)
        {
            throw new JsonException("Requirement review must be Accepted or Rejected.");
        }

        return StatementReviewParser.ParseDecision(reader.GetString());
    }

    public override void Write(Utf8JsonWriter writer, StatementReviewState? value, JsonSerializerOptions options)
    {
        if (value is null)
        {
            writer.WriteNullValue();
            return;
        }

        writer.WriteStringValue(StatementReviewParser.Format(value.Value));
    }
}

public sealed class StatementReviewRequest
{
    public string Decision { get; set; } = "";
    public string? Note { get; set; }
}
