namespace MdbReader.Jet;

internal static class JetConstants
{
    public const int PageSizeJet3 = 2048;
    public const int PageSizeJet4 = 4096;
    public const int MemoOverhead = 12;
    public const int OffsetMask = 0x1FFF;

    public const byte PageDatabase = 0x00;
    public const byte PageData = 0x01;
    public const byte PageTable = 0x02;

    public const int CatalogObjectPage = 2;
    public const uint SystemTableFlags = 0x80000002;

    public const byte VerJet3 = 0;
    public const byte VerJet4 = 1;
}

public enum JetObjectType
{
    Form = 0,
    Table = 1,
    Macro = 2,
    SystemTable = 3,
    Report = 4,
    Query = 5,
}

public enum JetColumnType : byte
{
    Bool = 0x01,
    Byte = 0x02,
    Int = 0x03,
    Long = 0x04,
    Money = 0x05,
    Float = 0x06,
    Double = 0x07,
    DateTime = 0x08,
    Binary = 0x09,
    Text = 0x0A,
    Ole = 0x0B,
    Memo = 0x0C,
    RepId = 0x0F,
    Numeric = 0x10,
}