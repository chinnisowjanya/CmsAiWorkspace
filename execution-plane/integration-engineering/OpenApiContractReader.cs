using System.Text.Json;

namespace EodbFactory.IntegrationEngineering;

public sealed class OpenApiOperation
{
    public string Method { get; set; } = "GET";
    public string Path { get; set; } = "/";
    public string OperationId { get; set; } = "Operation";
}

public static class OpenApiContractReader
{
    public static IReadOnlyList<OpenApiOperation> ReadOperations(string json)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        if (!root.TryGetProperty("paths", out var paths) || paths.ValueKind != JsonValueKind.Object)
        {
            return [];
        }

        var operations = new List<OpenApiOperation>();
        foreach (var path in paths.EnumerateObject())
        {
            foreach (var method in path.Value.EnumerateObject())
            {
                if (method.Name is not ("get" or "post" or "put" or "patch" or "delete"))
                {
                    continue;
                }

                var operationId = method.Value.TryGetProperty("operationId", out var id)
                    ? id.GetString() ?? method.Name + path.Name
                    : method.Name + path.Name.Replace("/", "", StringComparison.Ordinal);
                operations.Add(new OpenApiOperation
                {
                    Method = method.Name.ToUpperInvariant(),
                    Path = path.Name,
                    OperationId = Sanitize(operationId)
                });
            }
        }

        return operations;
    }

    private static string Sanitize(string value)
    {
        var chars = value.Where(ch => char.IsLetterOrDigit(ch)).ToArray();
        return chars.Length == 0 ? "Operation" : new string(chars);
    }
}
