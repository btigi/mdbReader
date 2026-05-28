namespace MdbReader.Jet;

public sealed class JetTable
{
    private readonly JetDatabase _database;
    private readonly uint _definitionPageNumber;

    internal JetTable(JetDatabase database, JetCatalogEntry entry, uint definitionPageNumber)
    {
        _database = database;
        Entry = entry;
        _definitionPageNumber = definitionPageNumber;
        Name = entry.Name;
    }

    public string Name { get; }
    public JetCatalogEntry Entry { get; }
    public IReadOnlyList<JetColumn> Columns => _columns;
    public int RowCount => _rowCount;

    private readonly List<JetColumn> _columns = [];
    private byte[] _usageMap = [];
    private int _rowCount;

    internal void LoadDefinition()
    {
        var definitionPage = _database.ReadPage((int)_definitionPageNumber).ToArray();
        if (definitionPage[0] != JetConstants.PageTable)
        {
            throw new InvalidDataException(
                $"Page {_definitionPageNumber} is not a table definition (type 0x{definitionPage[0]:X2}).");
        }

        var format = _database.Format;
        _rowCount = JetBinary.GetInt32(definitionPage, format.TabNumRowsOffset);
        var columnCount = JetBinary.GetUInt16(definitionPage, format.TabNumColsOffset);
        var physicalIndexCount = JetBinary.GetInt32(definitionPage, format.TabNumRIdxsOffset);

        var usageMapLocation = JetBinary.GetInt32(definitionPage, format.TabUsageMapOffset);
        _usageMap = _database.ReadEmbeddedRow(usageMapLocation);

        _columns.Clear();
        var position = format.TabColsStartOffset + physicalIndexCount * format.TabRIdxEntrySize;
        Span<byte> columnDescriptor = stackalloc byte[format.TabColEntrySize];

        for (var columnIndex = 0; columnIndex < columnCount; columnIndex++)
        {
            definitionPage.AsSpan(position, format.TabColEntrySize).CopyTo(columnDescriptor);
            position += format.TabColEntrySize;

            var columnType = (JetColumnType)columnDescriptor[0];
            var columnNumber = JetBinary.GetUInt16(columnDescriptor, format.ColNumOffset);
            var variableColumnIndex = JetBinary.GetUInt16(columnDescriptor, format.TabColOffsetVar);
            var rowColumnNumber = JetBinary.GetUInt16(columnDescriptor, format.TabRowColNumOffset);
            var isFixed = (columnDescriptor[format.ColFlagsOffset] & 0x01) != 0;
            var fixedOffset = JetBinary.GetUInt16(columnDescriptor, format.TabColOffsetFixed);
            var columnSize = columnType == JetColumnType.Bool
                ? 0
                : JetBinary.GetUInt16(columnDescriptor, format.ColSizeOffset);

            _columns.Add(new JetColumn
            {
                Name = string.Empty,
                Type = columnType,
                ColumnNumber = columnNumber,
                RowColumnNumber = rowColumnNumber,
                VariableColumnIndex = variableColumnIndex,
                IsFixed = isFixed,
                Size = columnSize,
                FixedOffset = fixedOffset,
                Scale = columnDescriptor[format.ColScaleOffset],
                Precision = columnDescriptor[format.ColPrecOffset],
            });
        }

        for (var columnIndex = 0; columnIndex < columnCount; columnIndex++)
        {
            int nameLength;
            if (format.IsJet3)
            {
                nameLength = definitionPage[position];
                position++;
            }
            else
            {
                nameLength = JetBinary.GetUInt16(definitionPage, position);
                position += 2;
            }

            _columns[columnIndex].Name = _database.DecodeText(definitionPage, position, nameLength);
            position += nameLength;
        }

        _columns.Sort(static (left, right) => left.ColumnNumber.CompareTo(right.ColumnNumber));
    }

    public IEnumerable<IReadOnlyDictionary<string, string?>> ReadRows()
    {
        var pageBuffer = new byte[_database.Format.PageSize];
        var fields = Enumerable.Range(0, _columns.Count).Select(static _ => new JetField()).ToArray();

        var currentPhysicalPage = 0;
        while (true)
        {
            var nextPage = JetUsageMap.FindNextAllocatedPage(
                _database,
                _usageMap,
                currentPhysicalPage);

            if (nextPage <= 0)
            {
                yield break;
            }

            if (nextPage == currentPhysicalPage)
            {
                yield break;
            }

            currentPhysicalPage = nextPage;
            var page = _database.ReadPage(currentPhysicalPage);

            if (page[0] != JetConstants.PageData)
            {
                continue;
            }

            if (JetBinary.GetInt32(page, 4) != (int)_definitionPageNumber)
            {
                continue;
            }

            page.CopyTo(pageBuffer);
            var rowCount = JetBinary.GetUInt16(pageBuffer, _database.Format.RowCountOffset);

            for (var rowIndex = 0; rowIndex < rowCount; rowIndex++)
            {
                if (!_database.TryGetRowBounds(pageBuffer, rowIndex, out var rowStart, out var rowLength))
                {
                    continue;
                }

                if ((rowStart & 0x4000) != 0)
                {
                    continue;
                }

                rowStart &= JetConstants.OffsetMask;
                if (JetRowParser.ParseRow(_database.Format, pageBuffer, _columns, rowStart, rowLength, fields) < 0)
                {
                    continue;
                }

                var row = new Dictionary<string, string?>(_columns.Count);
                for (var columnIndex = 0; columnIndex < _columns.Count; columnIndex++)
                {
                    var column = _columns[columnIndex];
                    var field = fields[columnIndex];

                    row[column.Name] = column.Type == JetColumnType.Bool && !field.IsNull
                        ? FormatBoolean(pageBuffer, rowStart, rowLength, column)
                        : JetValueFormatter.FormatValue(_database, column, pageBuffer, field);
                }

                yield return row;
            }
        }
    }

    private static string FormatBoolean(
        ReadOnlySpan<byte> page,
        int rowStart,
        int rowLength,
        JetColumn column)
    {
        var rowEnd = rowStart + rowLength - 1;
        var columnCount = JetBinary.GetByte(page, rowStart);
        var nullMaskSize = (columnCount + 7) / 8;
        var nullMaskOffset = rowEnd - nullMaskSize + 1;
        var byteIndex = column.ColumnNumber / 8;
        var bitIndex = column.ColumnNumber % 8;
        var isTrue = (page[nullMaskOffset + byteIndex] & (1 << bitIndex)) != 0;
        return isTrue ? bool.TrueString : bool.FalseString;
    }
}