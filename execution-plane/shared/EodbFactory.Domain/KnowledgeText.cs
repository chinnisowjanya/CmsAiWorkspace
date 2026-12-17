using System.Security.Cryptography;
using System.Text;

namespace EodbFactory.Domain;

public static class KnowledgeText
{
    public const int MaxStoredCharacters = 4000;

    public static bool ContainsSecret(string? text) =>
        !string.IsNullOrEmpty(text) &&
        (text.Contains("AccountKey", StringComparison.OrdinalIgnoreCase) ||
         text.Contains("JwtSecret", StringComparison.OrdinalIgnoreCase) ||
         text.Contains("User ID=", StringComparison.OrdinalIgnoreCase) ||
         text.Contains("Password=", StringComparison.OrdinalIgnoreCase));

    public static string Bound(string text) =>
        text.Length > MaxStoredCharacters ? text[..MaxStoredCharacters] : text;

    public static string Sha256(string text)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(text));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    public static string PublicReference(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return "";
        }

        var trimmed = path.Trim();
        return Path.IsPathRooted(trimmed) ? Path.GetFileName(trimmed) : trimmed.Replace('\\', '/');
    }
}
