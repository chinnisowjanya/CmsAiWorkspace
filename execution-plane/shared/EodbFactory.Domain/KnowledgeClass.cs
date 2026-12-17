namespace EodbFactory.Domain;

public enum KnowledgeClass
{
    Document = 1,
    Domain = 2,
    Implementation = 3,
    Technology = 4
}

public static class KnowledgeClassParser
{
    public static string Format(KnowledgeClass value) => value switch
    {
        KnowledgeClass.Document => nameof(KnowledgeClass.Document),
        KnowledgeClass.Domain => nameof(KnowledgeClass.Domain),
        KnowledgeClass.Implementation => nameof(KnowledgeClass.Implementation),
        KnowledgeClass.Technology => nameof(KnowledgeClass.Technology),
        _ => throw new ArgumentException("Knowledge class is not supported.")
    };

    public static KnowledgeClass Parse(string? text) => text switch
    {
        "Document" => KnowledgeClass.Document,
        "Domain" => KnowledgeClass.Domain,
        "Implementation" => KnowledgeClass.Implementation,
        "Technology" => KnowledgeClass.Technology,
        _ => throw new ArgumentException("Knowledge class is not supported.")
    };

    public static KnowledgeClass? ParseStored(string? text) =>
        string.IsNullOrWhiteSpace(text) ? null : Parse(text);

    /// <summary>
    /// Rows stored before a class existed are implementation fragments. A null class is not Document, Domain, or Technology.
    /// </summary>
    public static KnowledgeClass Effective(KnowledgeClass? stored) =>
        stored ?? KnowledgeClass.Implementation;
}
