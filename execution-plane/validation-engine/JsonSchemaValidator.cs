using System.Text.Json;
using EodbFactory.Domain;

namespace EodbFactory.Validation;

public static class JsonSchemaValidator
{
    public static void Ensure(string json, JsonSchemaDocument schema, string label)
    {
        using var document = JsonDocument.Parse(string.IsNullOrWhiteSpace(json) ? "{}" : json);
        if (document.RootElement.ValueKind != JsonValueKind.Object)
        {
            throw new InvalidOperationException($"{label} must be a JSON object.");
        }

        foreach (var required in schema.Required)
        {
            if (!document.RootElement.TryGetProperty(required, out var property))
            {
                throw new InvalidOperationException($"{label} is missing '{required}'.");
            }

            if (schema.Properties.TryGetValue(required, out var definition))
            {
                EnsureType(property, definition.Type, $"{label}.{required}");
            }
        }
    }

    private static void EnsureType(JsonElement element, string type, string label)
    {
        var ok = type switch
        {
            "string" => element.ValueKind == JsonValueKind.String,
            "number" => element.ValueKind == JsonValueKind.Number,
            "boolean" => element.ValueKind is JsonValueKind.True or JsonValueKind.False,
            "array" => element.ValueKind == JsonValueKind.Array,
            "object" => element.ValueKind == JsonValueKind.Object,
            _ => true
        };
        if (!ok)
        {
            throw new InvalidOperationException($"{label} must be of type {type}.");
        }
    }
}

public static class SqlSafety
{
    public static void EnsureCreateOnly(string sql)
    {
        if (string.IsNullOrWhiteSpace(sql) || !sql.Contains("CREATE TABLE", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Generated SQL must be a CREATE TABLE script.");
        }

        var banned = new[] { "drop ", "alter ", "grant ", "revoke ", "exec ", "execute ", "xp_", "truncate ", "insert ", "update ", "delete " };
        var lower = sql.ToLowerInvariant();
        foreach (var word in banned)
        {
            if (lower.Contains(word, StringComparison.Ordinal))
            {
                throw new InvalidOperationException($"Generated SQL contains a forbidden keyword '{word.Trim()}'.");
            }
        }
    }
}

public static class SecretScan
{
    public static IReadOnlyList<string> ScanText(string text)
    {
        var hits = new List<string>();
        if (string.IsNullOrEmpty(text))
        {
            return hits;
        }

        if (text.Contains("AccountKey", StringComparison.OrdinalIgnoreCase))
        {
            hits.Add("AccountKey");
        }

        if (text.Contains("JwtSecret", StringComparison.OrdinalIgnoreCase))
        {
            hits.Add("JwtSecret");
        }

        if (text.Contains("User ID=", StringComparison.OrdinalIgnoreCase))
        {
            hits.Add("User ID=");
        }

        if (text.Contains("Password=", StringComparison.OrdinalIgnoreCase))
        {
            hits.Add("Password=");
        }

        return hits;
    }

    public static IReadOnlyList<string> ScanDirectory(string root)
    {
        var hits = new List<string>();
        if (!Directory.Exists(root))
        {
            return hits;
        }

        foreach (var file in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories))
        {
            if (file.Contains($"{Path.DirectorySeparatorChar}.git{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase) ||
                file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase) ||
                file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var info = new FileInfo(file);
            if (info.Length > 500_000)
            {
                continue;
            }

            var text = File.ReadAllText(file);
            if (ScanText(text).Count > 0)
            {
                hits.Add(Path.GetRelativePath(root, file));
            }
        }

        return hits;
    }
}

public static class StateIdentifier
{
    public static string From(string stateCode)
    {
        var letters = new string(stateCode.Where(char.IsLetterOrDigit).ToArray());
        if (letters.Length == 0 || !char.IsLetter(letters[0]))
        {
            throw new ArgumentException("State code must start with a letter and contain only letters or digits.");
        }

        return char.ToUpperInvariant(letters[0]) + letters[1..].ToLowerInvariant();
    }

    public static void EnsureSafeName(string stateName)
    {
        if (string.IsNullOrWhiteSpace(stateName) ||
            stateName.Any(character => character is '"' or '\\' or '\n' or '\r' or '<' or '>' or ';'))
        {
            throw new ArgumentException("State name contains characters that cannot be written into generated files.");
        }
    }
}
