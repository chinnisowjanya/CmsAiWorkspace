using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace EodbFactory.Domain;

public enum UniversalKind
{
    NonFunctional = 1,
    Integration = 2,
    Security = 3,
    Data = 4,
    Workflow = 5,
    BusinessRule = 6,
    Functional = 7,
    Unknown = 8
}

public static class UniversalKindParser
{
    public static string Format(UniversalKind kind) => kind switch
    {
        UniversalKind.NonFunctional => nameof(UniversalKind.NonFunctional),
        UniversalKind.Integration => nameof(UniversalKind.Integration),
        UniversalKind.Security => nameof(UniversalKind.Security),
        UniversalKind.Data => nameof(UniversalKind.Data),
        UniversalKind.Workflow => nameof(UniversalKind.Workflow),
        UniversalKind.BusinessRule => nameof(UniversalKind.BusinessRule),
        UniversalKind.Functional => nameof(UniversalKind.Functional),
        UniversalKind.Unknown => nameof(UniversalKind.Unknown),
        _ => throw new InvalidOperationException($"Universal kind '{kind}' is invalid.")
    };

    public static UniversalKind Parse(string? text) => text switch
    {
        "NonFunctional" => UniversalKind.NonFunctional,
        "Integration" => UniversalKind.Integration,
        "Security" => UniversalKind.Security,
        "Data" => UniversalKind.Data,
        "Workflow" => UniversalKind.Workflow,
        "BusinessRule" => UniversalKind.BusinessRule,
        "Functional" => UniversalKind.Functional,
        "Unknown" => UniversalKind.Unknown,
        _ => throw new InvalidOperationException($"Universal kind '{text}' is invalid. Use NonFunctional, Integration, Security, Data, Workflow, BusinessRule, Functional, or Unknown.")
    };

    public static UniversalKind? ParseStored(string? text) =>
        string.IsNullOrWhiteSpace(text) ? null : Parse(text);
}

public sealed class UniversalKindJsonConverter : JsonConverter<UniversalKind?>
{
    public override UniversalKind? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.Null)
        {
            return null;
        }

        if (reader.TokenType != JsonTokenType.String)
        {
            throw new JsonException("Universal kind must be one of the named requirement kinds.");
        }

        return UniversalKindParser.Parse(reader.GetString());
    }

    public override void Write(Utf8JsonWriter writer, UniversalKind? value, JsonSerializerOptions options)
    {
        if (value is null)
        {
            writer.WriteNullValue();
            return;
        }

        writer.WriteStringValue(UniversalKindParser.Format(value.Value));
    }
}

public static class UniversalKindAssessor
{
    private static readonly Regex Security = new(
        @"\b(authentication|authorization|audit|encryption|personally identifiable)\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private static readonly Regex DataWord = new(
        @"\b(fields?|records?|reports?)\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private static readonly Regex WorkflowWord = new(
        @"\b(approval|routing)\b|\bstatus change\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private static readonly Regex Obligation = new(
        @"\b(shall|must)\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

    public static UniversalKind Assess(string? text, string? lineMarker = null)
    {
        var value = text ?? "";
        var lower = value.ToLowerInvariant();
        if (string.Equals(lineMarker, "NFR", StringComparison.OrdinalIgnoreCase) ||
            lower.Contains("non-functional", StringComparison.Ordinal) ||
            lower.Contains("response time", StringComparison.Ordinal) ||
            lower.Contains("availability", StringComparison.Ordinal) ||
            lower.StartsWith("nfr", StringComparison.Ordinal) ||
            (lower.Contains("respond", StringComparison.Ordinal) && lower.Contains("second", StringComparison.Ordinal)))
        {
            return UniversalKind.NonFunctional;
        }

        if (lower.Contains("integrat", StringComparison.Ordinal) || lower.Contains("external system", StringComparison.Ordinal))
        {
            return UniversalKind.Integration;
        }

        if (Security.IsMatch(value))
        {
            return UniversalKind.Security;
        }

        if (DataWord.IsMatch(value))
        {
            return UniversalKind.Data;
        }

        if (WorkflowWord.IsMatch(value))
        {
            return UniversalKind.Workflow;
        }

        if (string.Equals(lineMarker, "BR", StringComparison.OrdinalIgnoreCase) || lower.Contains("business rule", StringComparison.Ordinal))
        {
            return UniversalKind.BusinessRule;
        }

        if (Obligation.IsMatch(value))
        {
            return UniversalKind.Functional;
        }

        return UniversalKind.Unknown;
    }
}
