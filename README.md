Jet MDB Reader
===============

mdbReader is a standalone tool for reading Microsoft Access _Jet 3 / Jet 4_ `.mdb` files without ODBC, ACE, or other third-party libraries. The tool was specifically written to inspect `DOM.MDB` from the 1997 RTS Final Conflict, developed by R. I. Soft Systems.


## Usage

```bash
Usage:
  mdbreader <file.mdb> [command] [args...]

Commands:
  info                      File format summary (default)
  tables                    List user tables
  schema <Table>            Column definitions
  rows <Table> [max]        Print sample rows (default 20)
  export <Table> [csv]      Export table to UTF-8 CSV

```


## Download

Compiled downloads are not available.


## Compiling

To clone and run this application, you'll need [Git](https://git-scm.com) and [.NET](https://dotnet.microsoft.com/) installed on your computer. From your command line:

```
# Clone this repository
$ git clone https://github.com/btigi/mdbReader

# Go into the repository
$ cd src

# Build  the app
$ dotnet build
```


## References

- [The unofficial MDB Guide (archived)](https://web.archive.org/web/20201024193315/http://jabakobob.net/mdb/)
- [FDD000462 — Microsoft Access MDB](https://www.loc.gov/preservation/digital/formats/fdd/fdd000462.shtml)
- [archiveteam.org](http://fileformats.archiveteam.org/wiki/Access)
- [mdb2sqlite](https://github.com/arturasn/mdb2sqlite)
- [mdb-reader](https://github.com/andipaetzold/mdb-reader)