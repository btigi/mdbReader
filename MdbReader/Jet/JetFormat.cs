namespace MdbReader.Jet;

public sealed class JetFormat
{
    public int PageSize { get; init; }
    public int RowCountOffset { get; init; }
    public int TabNumRowsOffset { get; init; }
    public int TabNumColsOffset { get; init; }
    public int TabNumIdxsOffset { get; init; }
    public int TabNumRIdxsOffset { get; init; }
    public int TabUsageMapOffset { get; init; }
    public int TabFreeMapOffset { get; init; }
    public int TabColsStartOffset { get; init; }
    public int TabRIdxEntrySize { get; init; }
    public int ColScaleOffset { get; init; }
    public int ColPrecOffset { get; init; }
    public int ColFlagsOffset { get; init; }
    public int ColSizeOffset { get; init; }
    public int ColNumOffset { get; init; }
    public int TabColEntrySize { get; init; }
    public int TabColOffsetVar { get; init; }
    public int TabColOffsetFixed { get; init; }
    public int TabRowColNumOffset { get; init; }
    public bool IsJet3 { get; init; }

    public static JetFormat Jet3 { get; } = CreateJet3();

    public static JetFormat Jet4 { get; } = CreateJet4();

    private static JetFormat CreateJet3() => new()
    {
        PageSize = JetConstants.PageSizeJet3,
        RowCountOffset = 0x08,
        TabNumRowsOffset = 12,
        TabNumColsOffset = 25,
        TabNumIdxsOffset = 27,
        TabNumRIdxsOffset = 31,
        TabUsageMapOffset = 35,
        TabFreeMapOffset = 39,
        TabColsStartOffset = 43,
        TabRIdxEntrySize = 8,
        ColScaleOffset = 9,
        ColPrecOffset = 10,
        ColFlagsOffset = 13,
        ColSizeOffset = 16,
        ColNumOffset = 1,
        TabColEntrySize = 18,
        TabColOffsetVar = 3,
        TabColOffsetFixed = 14,
        TabRowColNumOffset = 5,
        IsJet3 = true,
    };

    private static JetFormat CreateJet4() => new()
    {
        PageSize = JetConstants.PageSizeJet4,
        RowCountOffset = 0x0C,
        TabNumRowsOffset = 16,
        TabNumColsOffset = 45,
        TabNumIdxsOffset = 47,
        TabNumRIdxsOffset = 51,
        TabUsageMapOffset = 55,
        TabFreeMapOffset = 59,
        TabColsStartOffset = 63,
        TabRIdxEntrySize = 12,
        ColScaleOffset = 11,
        ColPrecOffset = 12,
        ColFlagsOffset = 15,
        ColSizeOffset = 23,
        ColNumOffset = 5,
        TabColEntrySize = 25,
        TabColOffsetVar = 7,
        TabColOffsetFixed = 21,
        TabRowColNumOffset = 9,
        IsJet3 = false,
    };

    public static JetFormat ForVersion(byte jetVersion) =>
        jetVersion == JetConstants.VerJet3 ? Jet3 : Jet4;
}