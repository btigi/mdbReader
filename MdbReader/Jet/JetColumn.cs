namespace MdbReader.Jet;

public sealed class JetColumn
{
    public string Name { get; set; } = "";
    public JetColumnType Type { get; init; }
    public int ColumnNumber { get; init; }
    public int RowColumnNumber { get; init; }
    public int VariableColumnIndex { get; init; }
    public bool IsFixed { get; init; }
    public int Size { get; init; }
    public int FixedOffset { get; init; }
    public int Scale { get; init; }
    public int Precision { get; init; }
}