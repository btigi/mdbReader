namespace MdbReader.Jet;

internal sealed class JetField
{
    public int ColumnIndex { get; set; }
    public bool IsFixed { get; set; }
    public bool IsNull { get; set; }
    public int Start { get; set; }
    public int Size { get; set; }
}