namespace EodbFactory.Api;

public static class FactoryPaths
{
    public static string Root { get; private set; } = "";

    public static void Initialize(IConfiguration configuration, string contentRoot)
    {
        var configured = configuration["Factory:Root"];
        Root = string.IsNullOrWhiteSpace(configured) ? Find(contentRoot) : Path.GetFullPath(configured);
    }

    public static string Combine(string? relativeOrAbsolute, string fallback)
    {
        var value = string.IsNullOrWhiteSpace(relativeOrAbsolute) ? fallback : relativeOrAbsolute;
        if (Path.IsPathRooted(value))
        {
            return Path.GetFullPath(value);
        }

        return Path.GetFullPath(Path.Combine(Root, value));
    }

    private static string Find(string start)
    {
        var dir = new DirectoryInfo(start);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "AGENTS.md")) &&
                Directory.Exists(Path.Combine(dir.FullName, "execution-plane")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        throw new InvalidOperationException("Could not find the factory root. Set Factory:Root.");
    }
}
