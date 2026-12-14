using System.Text.RegularExpressions;
using System.Xml.Linq;
using EodbFactory.Domain;

namespace EodbFactory.SourceIntelligence;

public static class SecretRedactor
{
    private static readonly Regex SecretLine = new(
        @"(?i)(password|pwd|secret|api[_-]?key|connectionstring|accountkey|clientsecret|jwtsecret)\s*[=:]",
        RegexOptions.Compiled);

    public static string Redact(string text)
    {
        var lines = text.Replace("\r\n", "\n").Split('\n');
        for (var i = 0; i < lines.Length; i++)
        {
            if (SecretLine.IsMatch(lines[i]))
            {
                lines[i] = "[REDACTED]";
            }
        }

        return string.Join('\n', lines);
    }

    public static bool ContainsSecretMarker(string text) => SecretLine.IsMatch(text);
}

public static class SqlObjectScanner
{
    private static readonly Regex Create = new(
        @"CREATE\s+(?:OR\s+ALTER\s+)?(?<kind>PROC(?:EDURE)?|TABLE|VIEW|FUNCTION)\s+(?:\[?\w+\]?\.)?\[?(?<name>\w+)\]?",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public static IReadOnlyList<ParsedSymbol> Parse(string source)
    {
        var list = new List<ParsedSymbol>();
        foreach (Match match in Create.Matches(source))
        {
            var line = source[..match.Index].Count(c => c == '\n') + 1;
            var snippet = source.Substring(match.Index, Math.Min(1500, source.Length - match.Index));
            list.Add(new ParsedSymbol
            {
                Kind = "Sql" + match.Groups["kind"].Value.ToUpperInvariant(),
                Name = match.Groups["name"].Value,
                StartLine = line,
                EndLine = line,
                Text = SecretRedactor.Redact(snippet)
            });
        }

        return list;
    }
}

public static class WebFormsScanner
{
    private static readonly Regex Inherits = new(@"Inherits\s*=\s*""([^""]+)""", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex CodeBehind = new(@"CodeBehind\s*=\s*""([^""]+)""", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public static IReadOnlyList<ParsedSymbol> Parse(string source, string fileName)
    {
        var list = new List<ParsedSymbol>();
        var inherits = Inherits.Match(source);
        var codeBehind = CodeBehind.Match(source);
        if (inherits.Success || codeBehind.Success)
        {
            list.Add(new ParsedSymbol
            {
                Kind = "WebForm",
                Name = inherits.Success ? inherits.Groups[1].Value : fileName,
                StartLine = 1,
                EndLine = 1,
                Text = SecretRedactor.Redact($"Page {fileName}; Inherits={inherits.Groups[1].Value}; CodeBehind={codeBehind.Groups[1].Value}")
            });
        }

        return list;
    }
}

public static class ProjectFileScanner
{
    public static IReadOnlyList<ParsedSymbol> Parse(string source)
    {
        var list = new List<ParsedSymbol>();
        try
        {
            var doc = XDocument.Parse(source);
            foreach (var element in doc.Descendants())
            {
                if (element.Name.LocalName is "TargetFramework" or "TargetFrameworkVersion")
                {
                    list.Add(new ParsedSymbol
                    {
                        Kind = "TargetFramework",
                        Name = element.Value.Trim(),
                        StartLine = 1,
                        EndLine = 1,
                        Text = element.Value.Trim()
                    });
                }

                if (element.Name.LocalName == "ProjectReference")
                {
                    var include = element.Attribute("Include")?.Value ?? "";
                    list.Add(new ParsedSymbol
                    {
                        Kind = "ProjectReference",
                        Name = include,
                        StartLine = 1,
                        EndLine = 1,
                        Text = include
                    });
                }
            }
        }
        catch (System.Xml.XmlException)
        {
            list.Add(new ParsedSymbol { Kind = "ProjectFile", Name = "unreadable", Text = "Project file could not be parsed as XML." });
        }

        return list;
    }
}

public static class PathGuard
{
    public static string EnsureInside(string root, string candidate)
    {
        var fullRoot = Path.GetFullPath(root);
        var full = Path.GetFullPath(candidate);
        var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        var rootWithSlash = fullRoot.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        if (!full.Equals(fullRoot, comparison) && !full.StartsWith(rootWithSlash, comparison))
        {
            throw new InvalidOperationException("Path escapes the allowed root.");
        }

        return full;
    }
}
