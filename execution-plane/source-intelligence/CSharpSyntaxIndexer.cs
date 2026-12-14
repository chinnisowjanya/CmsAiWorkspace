using System.Text.RegularExpressions;
using EodbFactory.Domain;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace EodbFactory.SourceIntelligence;

public sealed class CSharpSyntaxIndexer : ICSharpParser
{
    private static readonly Regex MethodSignature = new(
        @"^\s*(public|private|protected|internal)[^\r\n]{0,240}\s+(?<name>[A-Za-z_][A-Za-z0-9_]*)\s*\(",
        RegexOptions.Multiline | RegexOptions.Compiled);

    public IReadOnlyList<ParsedSymbol> Parse(string source, bool signaturesOnly)
    {
        if (signaturesOnly || source.Length > 1_000_000)
        {
            return ParseSignatures(source);
        }

        var tree = CSharpSyntaxTree.ParseText(source);
        var root = tree.GetCompilationUnitRoot();
        var list = new List<ParsedSymbol>();
        foreach (var type in root.DescendantNodes().OfType<BaseTypeDeclarationSyntax>())
        {
            var span = tree.GetLineSpan(type.Span);
            var ns = type.Ancestors().OfType<BaseNamespaceDeclarationSyntax>().FirstOrDefault()?.Name.ToString();
            list.Add(new ParsedSymbol
            {
                Kind = type switch
                {
                    InterfaceDeclarationSyntax => "Interface",
                    RecordDeclarationSyntax => "Record",
                    EnumDeclarationSyntax => "Enum",
                    _ => "Class"
                },
                Name = type.Identifier.Text,
                NamespaceName = ns,
                StartLine = span.StartLinePosition.Line + 1,
                EndLine = span.EndLinePosition.Line + 1,
                Text = type.Identifier.Text
            });
        }

        foreach (var method in root.DescendantNodes().OfType<MethodDeclarationSyntax>())
        {
            var span = tree.GetLineSpan(method.Span);
            var ns = method.Ancestors().OfType<BaseNamespaceDeclarationSyntax>().FirstOrDefault()?.Name.ToString();
            var text = method.ToString();
            if (text.Length > 2500)
            {
                text = text[..2500] + "\n/* truncated for the knowledge index */";
            }

            list.Add(new ParsedSymbol
            {
                Kind = "Method",
                Name = method.Identifier.Text,
                NamespaceName = ns,
                StartLine = span.StartLinePosition.Line + 1,
                EndLine = span.EndLinePosition.Line + 1,
                Text = SecretRedactor.Redact(text)
            });
        }

        return list;
    }

    private static IReadOnlyList<ParsedSymbol> ParseSignatures(string source)
    {
        var list = new List<ParsedSymbol>();
        foreach (Match match in MethodSignature.Matches(source))
        {
            var line = source[..match.Index].Count(c => c == '\n') + 1;
            list.Add(new ParsedSymbol
            {
                Kind = "MethodSignature",
                Name = match.Groups["name"].Value,
                StartLine = line,
                EndLine = line,
                Text = SecretRedactor.Redact(match.Value.Trim())
            });
            if (list.Count >= 5000)
            {
                break;
            }
        }

        return list;
    }
}
