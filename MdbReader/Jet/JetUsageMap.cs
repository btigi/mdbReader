namespace MdbReader.Jet;

internal static class JetUsageMap
{
    public static int FindNextAllocatedPage(JetDatabase database, ReadOnlySpan<byte> map, int startPage)
    {
        if (map.IsEmpty)
        {
            return 0;
        }

        return map[0] switch
        {
            0 => FindNextInInlineMap(map, startPage),
            1 => FindNextInIndirectMap(database, map, startPage),
            _ => -1,
        };
    }

    private static int FindNextInInlineMap(ReadOnlySpan<byte> map, int startPage)
    {
        if (map.Length < 5)
        {
            return 0;
        }

        var basePage = JetBinary.GetInt32(map, 1);
        var bitmap = map.Slice(5);
        var bitCount = bitmap.Length * 8;
        var startIndex = startPage >= basePage ? startPage - basePage + 1 : 0;

        for (var bitIndex = startIndex; bitIndex < bitCount; bitIndex++)
        {
            if ((bitmap[bitIndex / 8] & (1 << (bitIndex % 8))) != 0)
            {
                return (int)(basePage + bitIndex);
            }
        }

        return 0;
    }

    private static int FindNextInIndirectMap(JetDatabase database, ReadOnlySpan<byte> map, int startPage)
    {
        var bitsPerMapPage = (database.Format.PageSize - 4) * 8;
        var mapEntryCount = (map.Length - 1) / 4;
        var mapIndex = (startPage + 1) / bitsPerMapPage;
        var bitOffset = (startPage + 1) % bitsPerMapPage;

        for (var entryIndex = mapIndex; entryIndex < mapEntryCount; entryIndex++)
        {
            var mapPageNumber = JetBinary.GetInt32(map, entryIndex * 4 + 1);
            if (mapPageNumber == 0)
            {
                continue;
            }

            var mapPage = database.ReadPage(mapPageNumber);
            var bitmap = mapPage.Slice(4);
            for (var bitIndex = bitOffset; bitIndex < bitsPerMapPage; bitIndex++)
            {
                if ((bitmap[bitIndex / 8] & (1 << (bitIndex % 8))) != 0)
                {
                    return entryIndex * bitsPerMapPage + bitIndex;
                }
            }

            bitOffset = 0;
        }

        return 0;
    }
}