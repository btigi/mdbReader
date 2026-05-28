namespace MdbReader.Jet;

public sealed class JetCatalogEntry
{
    public required string Name { get; init; }
    public JetObjectType ObjectType { get; init; }

    public string ObjectTypeName => ObjectType switch
    {
        JetObjectType.Table => "Table",
        JetObjectType.Query => "Query",
        JetObjectType.Form => "Form",
        _ => ObjectType.ToString(),
    };
    public uint TablePage { get; init; }
    public uint Flags { get; init; }

    public bool IsUserTable => ObjectType == JetObjectType.Table && (Flags & JetConstants.SystemTableFlags) == 0;
}