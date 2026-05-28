namespace MdbReader.Jet;

public sealed class JetDatabase : IDisposable
{
    private readonly FileStream _stream;
    private readonly byte[] _pageBuffer;
    private readonly byte[] _alternatePageBuffer;
    private int _currentPageNumber = -1;

    public JetFormat Format { get; private set; } = JetFormat.Jet3;
    public byte JetVersion { get; private set; }
    public int CodePage { get; private set; }
    public uint DatabaseKey { get; private set; }

    private JetDatabase(string path)
    {
        _stream = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        var fileLength = _stream.Length;
        if (fileLength % JetConstants.PageSizeJet3 != 0 && fileLength % JetConstants.PageSizeJet4 != 0)
        {
            throw new InvalidDataException("File size is not a multiple of a Jet page size.");
        }

        _pageBuffer = new byte[JetConstants.PageSizeJet4];
        _alternatePageBuffer = new byte[JetConstants.PageSizeJet4];
        Initialize();
    }

    public static JetDatabase Open(string path) => new(path);

    private void Initialize()
    {
        var headerPage = ReadPage(0);
        if (headerPage[0] != JetConstants.PageDatabase)
        {
            throw new InvalidDataException("Not a Jet database file (missing database definition page).");
        }

        JetVersion = JetBinary.GetByte(headerPage, 0x14);
        Format = JetFormat.ForVersion(JetVersion);

        Span<byte> headerKey = stackalloc byte[4] { 0xC7, 0xDA, 0x39, 0x6B };
        var encryptedLength = JetVersion == JetConstants.VerJet3 ? 126 : 128;
        Span<byte> encryptedRegion = stackalloc byte[encryptedLength];
        headerPage.Slice(0x18, encryptedLength).CopyTo(encryptedRegion);
        Rc4.TransformInPlace(headerKey, encryptedRegion);
        encryptedRegion.CopyTo(_pageBuffer.AsSpan(0x18));

        CodePage = JetBinary.GetUInt16(headerPage, 0x3C);
        DatabaseKey = (uint)JetBinary.GetInt32(headerPage, 0x3E);

        if (_stream.Length % Format.PageSize != 0)
        {
            throw new InvalidDataException($"File size is not a multiple of {Format.PageSize} bytes.");
        }
    }

    public IReadOnlyList<JetCatalogEntry> ReadCatalog()
    {
        var systemObjects = new JetTable(
            this,
            new JetCatalogEntry
            {
                Name = "MSysObjects",
                ObjectType = JetObjectType.Table,
                TablePage = JetConstants.CatalogObjectPage,
                Flags = JetConstants.SystemTableFlags,
            },
            JetConstants.CatalogObjectPage);

        systemObjects.LoadDefinition();

        var idColumn = RequireColumn(systemObjects, "Id");
        var nameColumn = RequireColumn(systemObjects, "Name");
        var typeColumn = RequireColumn(systemObjects, "Type");
        var flagsColumn = RequireColumn(systemObjects, "Flags");

        var entries = new List<JetCatalogEntry>();
        foreach (var row in systemObjects.ReadRows())
        {
            if (!row.TryGetValue(typeColumn.Name, out var typeText) || !int.TryParse(typeText, out var typeValue))
            {
                continue;
            }

            if (!row.TryGetValue(nameColumn.Name, out var name) || string.IsNullOrWhiteSpace(name))
            {
                continue;
            }

            if (!row.TryGetValue(idColumn.Name, out var idText) || !long.TryParse(idText, out var idValue))
            {
                continue;
            }

            var flags = 0u;
            if (row.TryGetValue(flagsColumn.Name, out var flagsText))
            {
                _ = uint.TryParse(flagsText, out flags);
            }

            entries.Add(new JetCatalogEntry
            {
                Name = name,
                ObjectType = (JetObjectType)(typeValue & 0x7F),
                TablePage = (uint)(idValue & 0x00FFFFFF),
                Flags = flags,
            });
        }

        return entries;
    }

    public JetTable OpenTable(string tableName)
    {
        var entry = FindCatalogEntry(tableName, userTablesOnly: true) ?? throw new InvalidOperationException($"User table '{tableName}' was not found.");

        var table = new JetTable(this, entry, entry.TablePage);
        table.LoadDefinition();
        return table;
    }

    public IReadOnlyList<JetTable> OpenUserTables()
    {
        var tables = new List<JetTable>();
        foreach (var entry in ReadCatalog()
                     .Where(static entry => entry.IsUserTable
                         && !entry.Name.StartsWith("MSys", StringComparison.OrdinalIgnoreCase))
                     .OrderBy(static entry => entry.Name))
        {
            var table = new JetTable(this, entry, entry.TablePage);
            table.LoadDefinition();
            tables.Add(table);
        }

        return tables;
    }

    private JetCatalogEntry? FindCatalogEntry(string name, bool userTablesOnly)
    {
        foreach (var entry in ReadCatalog())
        {
            if (userTablesOnly && !entry.IsUserTable)
            {
                continue;
            }

            if (string.Equals(entry.Name, name, StringComparison.OrdinalIgnoreCase))
            {
                return entry;
            }
        }

        return null;
    }

    private static JetColumn RequireColumn(JetTable table, string name) =>
        table.Columns.FirstOrDefault(column => string.Equals(column.Name, name, StringComparison.OrdinalIgnoreCase))
        ?? throw new InvalidDataException($"Column '{name}' was not found on MSysObjects.");

    internal ReadOnlySpan<byte> ReadPage(int pageNumber)
    {
        if (pageNumber != _currentPageNumber)
        {
            _stream.Seek((long)pageNumber * Format.PageSize, SeekOrigin.Begin);
            var bytesRead = _stream.Read(_pageBuffer, 0, Format.PageSize);
            if (bytesRead < Format.PageSize)
            {
                _pageBuffer.AsSpan(bytesRead).Clear();
            }

            if (pageNumber != 0 && DatabaseKey != 0)
            {
                Span<byte> key = stackalloc byte[4];
                var keyValue = DatabaseKey ^ (uint)pageNumber;
                BitConverter.TryWriteBytes(key, keyValue);
                Rc4.TransformInPlace(key, _pageBuffer.AsSpan(0, Format.PageSize));
            }

            _currentPageNumber = pageNumber;
        }

        return _pageBuffer.AsSpan(0, Format.PageSize);
    }

    internal byte[] ReadEmbeddedRow(int pageRowReference)
    {
        var pageNumber = pageRowReference >> 8;
        var rowIndex = pageRowReference & 0xFF;
        var page = ReadPage(pageNumber);

        page.CopyTo(_alternatePageBuffer);

        if (!TryGetRowBounds(_alternatePageBuffer, rowIndex, out var rowStart, out var rowLength))
        {
            throw new InvalidDataException(
                $"Could not locate embedded row 0x{pageRowReference:X} (page {pageNumber}, row {rowIndex}).");
        }

        rowStart &= JetConstants.OffsetMask;
        return _alternatePageBuffer.AsSpan(rowStart, rowLength).ToArray();
    }

    internal bool TryGetRowBounds(ReadOnlySpan<byte> page, int rowIndex, out int rowStart, out int rowLength)
    {
        var rowDirectoryOffset = Format.RowCountOffset;
        if (rowIndex > 1000)
        {
            rowStart = 0;
            rowLength = 0;
            return false;
        }

        rowStart = JetBinary.GetUInt16(page, rowDirectoryOffset + 2 + rowIndex * 2);
        var nextRowStart = rowIndex == 0
            ? Format.PageSize
            : JetBinary.GetUInt16(page, rowDirectoryOffset + rowIndex * 2) & JetConstants.OffsetMask;
        rowStart &= JetConstants.OffsetMask;
        rowLength = nextRowStart - rowStart;

        if (rowStart >= Format.PageSize || rowStart > nextRowStart || nextRowStart > Format.PageSize)
        {
            rowStart = 0;
            rowLength = 0;
            return false;
        }

        return rowLength > 0;
    }

    public string DecodeText(ReadOnlySpan<byte> buffer) => JetEncoding.Decode(buffer);

    public string DecodeText(ReadOnlySpan<byte> buffer, int start, int length) => JetEncoding.Decode(buffer, start, length);

    public string? ReadMemo(ReadOnlySpan<byte> page, int start, int size)
    {
        if (size < JetConstants.MemoOverhead)
        {
            return null;
        }

        var memoLength = JetBinary.GetInt32(page, start);
        if ((memoLength & 0x80000000) != 0)
        {
            var inlineLength = size - JetConstants.MemoOverhead;
            return DecodeText(page, start + JetConstants.MemoOverhead, inlineLength);
        }

        if ((memoLength & 0x40000000) != 0)
        {
            var pageRowReference = JetBinary.GetInt32(page, start + 4);
            return ReadMemoFromPageRow(pageRowReference);
        }

        if ((memoLength & 0xFF000000) == 0)
        {
            var pageRowReference = JetBinary.GetInt32(page, start + 4);
            return ReadMultiPageMemo(pageRowReference, memoLength & 0x00FFFFFF);
        }

        return $"<memo flags 0x{memoLength >> 24:X2}>";
    }

    public string? ReadLongBinary(ReadOnlySpan<byte> page, int start, int size) => ReadMemo(page, start, size);

    private string? ReadMemoFromPageRow(int pageRowReference)
    {
        var pageNumber = pageRowReference >> 8;
        var rowIndex = pageRowReference & 0xFF;
        var page = ReadPage(pageNumber);

        _alternatePageBuffer.AsSpan(0, Format.PageSize).Clear();
        page.CopyTo(_alternatePageBuffer);

        if (!TryGetRowBounds(_alternatePageBuffer, rowIndex, out var rowStart, out var rowLength))
        {
            return null;
        }

        rowStart &= JetConstants.OffsetMask;
        return DecodeText(_alternatePageBuffer, rowStart, rowLength);
    }

    private string? ReadMultiPageMemo(int firstPageRowReference, int totalLength)
    {
        using var stream = new MemoryStream(Math.Max(totalLength, 256));
        var pageRowReference = firstPageRowReference;

        while (true)
        {
            var pageNumber = pageRowReference >> 8;
            if (pageNumber == 0)
            {
                break;
            }

            var rowIndex = pageRowReference & 0xFF;
            var page = ReadPage(pageNumber);

            _alternatePageBuffer.AsSpan(0, Format.PageSize).Clear();
            page.CopyTo(_alternatePageBuffer);

            if (!TryGetRowBounds(_alternatePageBuffer, rowIndex, out var rowStart, out var rowLength)
                || rowLength < 4)
            {
                break;
            }

            rowStart &= JetConstants.OffsetMask;
            stream.Write(_alternatePageBuffer, rowStart + 4, rowLength - 4);
            pageRowReference = JetBinary.GetInt32(_alternatePageBuffer, rowStart);
        }

        return DecodeText(stream.ToArray());
    }

    public void Dispose() => _stream.Dispose();
}