using EodbFactory.Domain;

namespace EodbFactory.SourceIntelligence;

public sealed class SourceCorpusIndexer : ISourceIndexer
{
    private static readonly HashSet<string> SkipDirectories = new(StringComparer.OrdinalIgnoreCase)
    {
        "bin", "obj", "packages", "node_modules", ".git", ".vs", ".github",
        "ErrorLog", "IncentivesAttachmentsNew", "GoCOIIncentiveAttachments",
        "App_Data", "Claude outputs", "_devtools", "Uploaded"
    };

    private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".cs", ".cshtml", ".aspx", ".sql", ".csproj"
    };

    private readonly ICSharpParser _parser;
    private readonly IFactoryStore _store;
    private readonly ISourceManifest _manifest;

    public SourceCorpusIndexer(ICSharpParser parser, IFactoryStore store, ISourceManifest manifest)
    {
        _parser = parser;
        _store = store;
        _manifest = manifest;
    }

    public async Task<IndexResult> IndexAsync(IndexRequest request, CancellationToken cancellationToken)
    {
        var project = _manifest.Find(request.ProjectKey)
            ?? throw new InvalidOperationException($"Source project '{request.ProjectKey}' is not in the manifest.");
        if (!Directory.Exists(project.RootPath))
        {
            throw new InvalidOperationException($"Source root does not exist for {project.Key}: {project.RootPath}");
        }

        var files = ResolveFiles(project.RootPath, request);
        var chunks = new List<KnowledgeChunk>();
        var symbols = new List<CodeSymbolRecord>();
        var skipped = new List<string>();
        foreach (var file in files)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var info = new FileInfo(file);
            if (info.Length > 8_000_000)
            {
                skipped.Add(Relative(project.RootPath, file) + " (larger than 8 MB)");
                continue;
            }

            var source = await File.ReadAllTextAsync(file, cancellationToken);
            var relative = Relative(project.RootPath, file);
            var signaturesOnly = info.Length > 1_000_000;
            var parsed = ParseFile(file, source, signaturesOnly);
            if (parsed.Count == 0)
            {
                skipped.Add(relative + " (no symbols)");
                continue;
            }

            foreach (var symbol in parsed)
            {
                symbols.Add(new CodeSymbolRecord
                {
                    Id = Guid.NewGuid(),
                    ProjectKey = project.Key,
                    RelativePath = relative,
                    Kind = symbol.Kind,
                    Name = symbol.Name,
                    NamespaceName = symbol.NamespaceName,
                    StartLine = symbol.StartLine,
                    EndLine = symbol.EndLine,
                    GitCommit = project.GitCommit
                });
                var text = $"{symbol.Kind} {symbol.Name}\n{symbol.Text}";
                var stored = text.Length > 4000 ? text[..4000] : text;
                chunks.Add(new KnowledgeChunk
                {
                    Id = Guid.NewGuid(),
                    ProjectKey = project.Key,
                    RelativePath = relative,
                    Symbol = symbol.Name,
                    Kind = symbol.Kind,
                    StartLine = symbol.StartLine,
                    EndLine = symbol.EndLine,
                    GitCommit = project.GitCommit,
                    Text = stored,
                    EmbeddingJson = FactoryJson.Serialize(EodbFactory.Domain.DeterministicEmbedding.Embed(text)),
                    KnowledgeClass = KnowledgeClass.Implementation,
                    SourceType = "repository",
                    RecordState = "active",
                    ContentHash = KnowledgeText.Sha256(stored),
                    IndexedAt = DateTimeOffset.UtcNow.ToString("O")
                });
            }
        }

        var exact = request.RelativeFiles.Count > 0
            ? request.RelativeFiles.Select(path => path.Replace('/', Path.DirectorySeparatorChar)).ToArray()
            : null;
        var prefix = string.IsNullOrWhiteSpace(request.RelativeSubpath)
            ? null
            : request.RelativeSubpath.Replace('/', Path.DirectorySeparatorChar).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        await _store.ReplaceIndexedAsync(project.Key, exact, exact is null ? prefix : null, chunks, symbols, cancellationToken);
        await _store.AddAuditAsync(new AuditEntry
        {
            Id = Guid.NewGuid(),
            Actor = "source-indexer",
            Action = "index",
            Detail = $"{project.Key}: {files.Count} files, {symbols.Count} symbols",
            At = DateTimeOffset.UtcNow
        }, cancellationToken);

        return new IndexResult
        {
            FilesRead = files.Count,
            Symbols = symbols.Count,
            Chunks = chunks.Count,
            Skipped = skipped
        };
    }

    private List<string> ResolveFiles(string root, IndexRequest request)
    {
        if (request.RelativeFiles.Count > 0)
        {
            return request.RelativeFiles.Select(relative =>
            {
                var full = PathGuard.EnsureInside(root, Path.Combine(root, relative));
                if (!File.Exists(full))
                {
                    throw new FileNotFoundException("Source file was not found.", full);
                }

                return full;
            }).ToList();
        }

        var start = root;
        if (!string.IsNullOrWhiteSpace(request.RelativeSubpath))
        {
            start = PathGuard.EnsureInside(root, Path.Combine(root, request.RelativeSubpath));
        }

        var cap = request.MaxFiles <= 0 ? 200 : request.MaxFiles;
        return Directory.EnumerateFiles(start, "*", SearchOption.AllDirectories)
            .Where(path => AllowedExtensions.Contains(Path.GetExtension(path)))
            .Where(path => !path.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).Any(SkipDirectories.Contains))
            .Take(cap)
            .ToList();
    }

    private IReadOnlyList<ParsedSymbol> ParseFile(string path, string source, bool signaturesOnly)
    {
        var extension = Path.GetExtension(path);
        if (extension.Equals(".cs", StringComparison.OrdinalIgnoreCase))
        {
            return _parser.Parse(source, signaturesOnly);
        }

        if (extension.Equals(".sql", StringComparison.OrdinalIgnoreCase))
        {
            return SqlObjectScanner.Parse(source);
        }

        if (extension.Equals(".aspx", StringComparison.OrdinalIgnoreCase) || extension.Equals(".cshtml", StringComparison.OrdinalIgnoreCase))
        {
            return WebFormsScanner.Parse(source, Path.GetFileName(path));
        }

        if (extension.Equals(".csproj", StringComparison.OrdinalIgnoreCase))
        {
            return ProjectFileScanner.Parse(source);
        }

        return [];
    }

    private static string Relative(string root, string full) =>
        Path.GetRelativePath(root, full);
}
