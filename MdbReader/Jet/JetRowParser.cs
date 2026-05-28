namespace MdbReader.Jet;

internal static class JetRowParser
{
    public static int ParseRow(
        JetFormat format,
        ReadOnlySpan<byte> page,
        IReadOnlyList<JetColumn> columns,
        int rowStart,
        int rowSize,
        JetField[] fields)
    {
        var rowEnd = rowStart + rowSize - 1;
        int columnCount;
        int columnCountSize;
        if (format.IsJet3)
        {
            columnCount = JetBinary.GetByte(page, rowStart);
            columnCountSize = 1;
        }
        else
        {
            columnCount = JetBinary.GetUInt16(page, rowStart);
            columnCountSize = 2;
        }

        var nullMaskSize = (columnCount + 7) / 8;
        if (nullMaskSize + (format.IsJet3 ? 0 : 1) >= rowEnd)
        {
            return -1;
        }

        var nullMaskOffset = rowEnd - nullMaskSize + 1;
        var variableColumnCount = columns.Count(static column => !column.IsFixed);
        int[]? variableOffsets = null;
        var presentVariableColumns = 0;

        if (variableColumnCount > 0)
        {
            presentVariableColumns = format.IsJet3
                ? JetBinary.GetByte(page, rowEnd - nullMaskSize)
                : JetBinary.GetUInt16(page, rowEnd - nullMaskSize - 1);

            variableOffsets = new int[presentVariableColumns + 1];
            var parsed = format.IsJet3
                ? TryParseJet3VariableOffsets(page, rowStart, rowEnd, nullMaskSize, presentVariableColumns, variableOffsets)
                : TryParseJet4VariableOffsets(page, rowEnd, nullMaskSize, presentVariableColumns, variableOffsets);

            if (!parsed)
            {
                return -1;
            }
        }

        var fixedColumnsFound = 0;
        var presentFixedColumns = columnCount - presentVariableColumns;

        for (var columnIndex = 0; columnIndex < columns.Count; columnIndex++)
        {
            var column = columns[columnIndex];
            var field = fields[columnIndex];
            field.ColumnIndex = columnIndex;
            field.IsFixed = column.IsFixed;

            var byteIndex = column.ColumnNumber / 8;
            var bitIndex = column.ColumnNumber % 8;
            field.IsNull = (page[nullMaskOffset + byteIndex] & (1 << bitIndex)) == 0;

            if (column.IsFixed && fixedColumnsFound < presentFixedColumns)
            {
                var dataOffset = column.FixedOffset + columnCountSize;
                field.Start = rowStart + dataOffset;
                field.Size = column.Size;
                fixedColumnsFound++;
            }
            else if (!column.IsFixed && column.VariableColumnIndex < presentVariableColumns)
            {
                var dataOffset = variableOffsets![column.VariableColumnIndex];
                field.Start = rowStart + dataOffset;
                field.Size = variableOffsets[column.VariableColumnIndex + 1] - dataOffset;
            }
            else
            {
                field.Start = 0;
                field.Size = 0;
                field.IsNull = true;
            }

            if (field.Start + field.Size > rowStart + rowSize)
            {
                return -1;
            }
        }

        return columnCount;
    }

    private static bool TryParseJet4VariableOffsets(
        ReadOnlySpan<byte> page,
        int rowEnd,
        int nullMaskSize,
        int variableColumnCount,
        int[] variableOffsets)
    {
        if (nullMaskSize + 3 + variableColumnCount * 2 + 2 > rowEnd)
        {
            return false;
        }

        for (var index = 0; index < variableColumnCount + 1; index++)
        {
            variableOffsets[index] = JetBinary.GetUInt16(page, rowEnd - nullMaskSize - 3 - index * 2);
        }

        return true;
    }

    private static bool TryParseJet3VariableOffsets(
        ReadOnlySpan<byte> page,
        int rowStart,
        int rowEnd,
        int nullMaskSize,
        int variableColumnCount,
        int[] variableOffsets)
    {
        var rowLength = rowEnd - rowStart + 1;
        var jumpCount = (rowLength - 1) / 256;
        var columnPointer = rowEnd - nullMaskSize - jumpCount - 1;

        if ((columnPointer - rowStart - variableColumnCount) / 256 < jumpCount)
        {
            jumpCount--;
        }

        if (nullMaskSize + jumpCount + 1 > rowEnd)
        {
            return false;
        }

        if (columnPointer >= JetConstants.PageSizeJet3 || columnPointer < variableColumnCount)
        {
            return false;
        }

        var jumpsUsed = 0;
        for (var index = 0; index < variableColumnCount + 1; index++)
        {
            while (jumpsUsed < jumpCount
                && index == page[rowEnd - nullMaskSize - jumpsUsed - 1])
            {
                jumpsUsed++;
            }

            variableOffsets[index] = page[columnPointer - index] + jumpsUsed * 256;
        }

        return true;
    }
}