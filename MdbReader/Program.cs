using System.Globalization;
using System.Text;
using MdbReader.Jet;

if (args.Length == 0)
{
    PrintUsage();
    return 1;
}

var path = ResolvePath(args[0]);
if (!File.Exists(path))
{
    Console.Error.WriteLine($"File not found: {path}");
    return 1;
}

var command = args.Length > 1 ? args[1].ToLowerInvariant() : "info";
var commandArgs = args.Skip(2).ToArray();

try
{
    using var database = JetDatabase.Open(path);
    return command switch
    {
        "info" => PrintInfo(database, path),
        "tables" => PrintTables(database),
        "schema" => PrintSchema(database, commandArgs),
        "rows" => PrintRows(database, commandArgs),
        "export" => ExportCsv(database, commandArgs),
        _ => UnknownCommand(command),
    };
}
catch (Exception ex)
{
    Console.Error.WriteLine($"Error: {ex.Message}");
    if (Environment.GetEnvironmentVariable("MDB_DEBUG") == "1")
    {
        Console.Error.WriteLine(ex.ToString());
    }

    return 1;
}

static int PrintInfo(JetDatabase database, string path)
{
    var fileInfo = new FileInfo(path);
    Console.WriteLine($"File: {fileInfo.FullName}");
    Console.WriteLine($"Size: {fileInfo.Length:N0} bytes ({fileInfo.Length / database.Format.PageSize} pages)");
    Console.WriteLine($"Jet version: {database.JetVersion} ({(database.Format.IsJet3 ? "Jet 3 / Access 95-97" : "Jet 4+")})");
    Console.WriteLine($"Page size: {database.Format.PageSize}");
    Console.WriteLine($"Code page: {database.CodePage}");
    Console.WriteLine($"Encrypted pages: {(database.DatabaseKey != 0 ? "yes (key present)" : "no")}");
    return 0;
}

static int PrintTables(JetDatabase database)
{
    foreach (var entry in database.ReadCatalog()
                 .Where(static entry => entry.IsUserTable
                     && !entry.Name.StartsWith("MSys", StringComparison.OrdinalIgnoreCase))
                 .OrderBy(static entry => entry.Name))
    {
        var table = database.OpenTable(entry.Name);
        Console.WriteLine($"{entry.Name,-40} rows~{table.RowCount,8}  page={entry.TablePage}");
    }

    return 0;
}

static int PrintSchema(JetDatabase database, string[] args)
{
    if (args.Length == 0)
    {
        Console.Error.WriteLine("Usage: mdbreader <file.mdb> schema <TableName>");
        return 1;
    }

    var table = database.OpenTable(args[0]);
    Console.WriteLine($"Table: {table.Name}");
    Console.WriteLine($"Rows (header): {table.RowCount}");
    Console.WriteLine($"Columns: {table.Columns.Count}");
    Console.WriteLine();
    Console.WriteLine($"{"Name",-30} {"Type",-12} {"Fixed",6} {"Size",6} {"Col#",5}");
    foreach (var column in table.Columns)
    {
        Console.WriteLine(
            $"{column.Name,-30} {column.Type,-12} {(column.IsFixed ? "yes" : "no"),6} {column.Size,6} {column.ColumnNumber,5}");
    }

    return 0;
}

static int PrintRows(JetDatabase database, string[] args)
{
    if (args.Length == 0)
    {
        Console.Error.WriteLine("Usage: mdbreader <file.mdb> rows <TableName> [maxRows]");
        return 1;
    }

    var maxRows = 20;
    if (args.Length > 1
        && !int.TryParse(args[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out maxRows))
    {
        maxRows = 20;
    }

    var table = database.OpenTable(args[0]);
    var shown = 0;
    foreach (var row in table.ReadRows())
    {
        Console.WriteLine($"--- row {shown + 1} ---");
        foreach (var column in table.Columns)
        {
            row.TryGetValue(column.Name, out var value);
            Console.WriteLine($"  {column.Name}: {value ?? "<null>"}");
        }

        shown++;
        if (shown >= maxRows)
        {
            break;
        }
    }

    Console.WriteLine($"Shown {shown} row(s).");
    return 0;
}

static int ExportCsv(JetDatabase database, string[] args)
{
    if (args.Length == 0)
    {
        Console.Error.WriteLine("Usage: mdbreader <file.mdb> export <TableName> [output.csv]");
        return 1;
    }

    var tableName = args[0];
    var outputPath = args.Length > 1 ? args[1] : $"{Path.GetFileNameWithoutExtension(tableName)}.csv";
    var table = database.OpenTable(tableName);

    using var writer = new StreamWriter(outputPath, false, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
    var headers = table.Columns.Select(static column => column.Name).ToArray();
    writer.WriteLine(string.Join(",", headers.Select(CsvEscape)));

    var exported = 0;
    foreach (var row in table.ReadRows())
    {
        var cells = headers.Select(header =>
        {
            row.TryGetValue(header, out var value);
            return CsvEscape(value ?? string.Empty);
        });
        writer.WriteLine(string.Join(",", cells));
        exported++;
    }

    Console.WriteLine($"Exported {exported} rows to {outputPath}");
    return 0;
}

static string CsvEscape(string value)
{
    if (value.Contains('"', StringComparison.Ordinal)
        || value.Contains(',', StringComparison.Ordinal)
        || value.Contains('\n', StringComparison.Ordinal)
        || value.Contains('\r', StringComparison.Ordinal))
    {
        return '"' + value.Replace("\"", "\"\"", StringComparison.Ordinal) + '"';
    }

    return value;
}

static string ResolvePath(string path) =>
    Path.IsPathRooted(path) ? path : Path.GetFullPath(path);

static int UnknownCommand(string command)
{
    Console.Error.WriteLine($"Unknown command: {command}");
    PrintUsage();
    return 1;
}

static void PrintUsage()
{
    Console.WriteLine("""
        Usage:
          mdbreader <file.mdb> [command] [args...]

        Commands:
          info                      File format summary (default)
          tables                    List user tables
          schema <Table>            Column definitions
          rows <Table> [max]        Print sample rows (default 20)
          export <Table> [csv]      Export table to UTF-8 CSV

        Example:
          mdbreader DOM.MDB tables
          mdbreader DOM.MDB export MyTable output.csv
        """);
}
