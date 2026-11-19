using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Security;
using System.Text;
using eFootballProgressionPlanner.Models;
using eFootballProgressionPlanner.Services;
using Xunit;

namespace eFootballProgressionPlanner.Tests;

/// <summary>
/// CSV / XLS / XLSX / ODS import: every format loads the same players as the equivalent CSV
/// (incl. a 15-digit player_id stored as a number cell and one stored as text), the newest file
/// of the ticked types is picked, lock/temp files are ignored, and bad files give a clear error.
/// XLSX/ODS fixtures are built here; players_sample.xls is made by Tools/make_test_xls.py from the first
/// 7 cards of the invented squad players_invented.csv (player_id as numbers, card 2's as text, plus a 2nd sheet).
/// </summary>
[Collection("EngineGlobals")] // CsvPlayerLoader.ImportFileTypes is static
public class PlayerFileImportTests : IDisposable
{
    const int SampleRows = 7;   // players in players_sample.xls
    const int TextIdRow = 2;    // 1-based data row whose player_id is stored as text (Kian Varga)

    readonly string _dir = Path.Combine(Path.GetTempPath(), "efp_import_" + Guid.NewGuid().ToString("N"));
    readonly IReadOnlyList<string> _prevTypes = CsvPlayerLoader.ImportFileTypes;

    public PlayerFileImportTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        CsvPlayerLoader.ImportFileTypes = _prevTypes;
        try { Directory.Delete(_dir, recursive: true); } catch { }
    }

    // ---------- same players from every format ----------

    [Fact]
    public void Xls_Loads_Same_Players_As_Csv() =>
        AssertSamePlayers(Path.Combine(FixturesDir(), "players_sample.xls"));

    [Fact]
    public void Xlsx_Loads_Same_Players_As_Csv()
    {
        var path = Path.Combine(_dir, "players.xlsx");
        WriteXlsx(path, SampleTable());
        AssertSamePlayers(path);
    }

    [Fact]
    public void Ods_Loads_Same_Players_As_Csv()
    {
        var path = Path.Combine(_dir, "players.ods");
        WriteOds(path, SampleTable());
        AssertSamePlayers(path);
    }

    [Fact]
    public void Long_Ids_Never_Become_Scientific_Notation()
    {
        var xlsx = Path.Combine(_dir, "p.xlsx");
        var ods = Path.Combine(_dir, "p.ods");
        WriteXlsx(xlsx, SampleTable());
        WriteOds(ods, SampleTable());
        foreach (var path in new[] { xlsx, ods, Path.Combine(FixturesDir(), "players_sample.xls") })
        {
            var players = new CsvPlayerLoader().Load(path);
            var first = players.Single(p => p.Name == "Basil Elstrom");       // 15 digits, number cell
            Assert.Equal("192000000000017", first.PlayerId);
            var second = players.Single(p => p.Name == "Kian Varga");         // text cell
            Assert.Equal("92000000002026", second.PlayerId);
            Assert.All(players, p => Assert.DoesNotContain("E", p.PlayerId, StringComparison.OrdinalIgnoreCase));
        }
    }

    [Theory]
    [InlineData(92000000003039d, "92000000003039")]
    [InlineData(192000000000017d, "192000000000017")]
    [InlineData(172d, "172")]
    [InlineData(172.5d, "172.5")]
    [InlineData(-3d, "-3")]
    [InlineData(0.1d, "0.1")]
    public void FormatNumber_Is_Plain_And_Invariant(double value, string expected) =>
        Assert.Equal(expected, SpreadsheetReader.FormatNumber(value));

    [Fact]
    public void Ods_Handles_Repeats_Spaces_Paragraphs_And_Ignores_Other_Sheets()
    {
        var path = Path.Combine(_dir, "edge.ods");
        var content = $@"<?xml version=""1.0"" encoding=""UTF-8""?>
<office:document-content {OdsNs}>
 <office:body><office:spreadsheet>
  <table:table table:name=""Players"">
   <table:table-row>
    <table:table-cell office:value-type=""string""><text:p>name</text:p></table:table-cell>
    <table:table-cell office:value-type=""string""><text:p>player_id</text:p></table:table-cell>
    <table:table-cell office:value-type=""string""><text:p>speed</text:p></table:table-cell>
    <table:table-cell office:value-type=""string""><text:p>dribbling</text:p></table:table-cell>
    <table:table-cell table:number-columns-repeated=""16000""/>
   </table:table-row>
   <table:table-row>
    <table:table-cell office:value-type=""string""><text:p>Ann<text:s/>Lee<text:s text:c=""2""/>B</text:p></table:table-cell>
    <table:table-cell office:value-type=""float"" office:value=""192000000000017""><text:p>1.92E+14</text:p></table:table-cell>
    <table:table-cell table:number-columns-repeated=""2"" office:value-type=""float"" office:value=""88""><text:p>88</text:p></table:table-cell>
    <table:table-cell table:number-columns-repeated=""16000""/>
   </table:table-row>
   <table:table-row table:number-rows-repeated=""2""><table:table-cell table:number-columns-repeated=""4""/></table:table-row>
   <table:table-row>
    <table:table-cell office:value-type=""string""><text:p>Two</text:p><text:p>Lines</text:p></table:table-cell>
    <table:covered-table-cell/>
    <table:table-cell/>
    <table:table-cell office:value-type=""percentage"" office:value=""0.5""><text:p>50%</text:p></table:table-cell>
   </table:table-row>
   <table:table-row table:number-rows-repeated=""1048570""><table:table-cell table:number-columns-repeated=""16384""/></table:table-row>
  </table:table>
  <table:table table:name=""Other""><table:table-row><table:table-cell office:value-type=""string""><text:p>Should Not Load</text:p></table:table-cell></table:table-row></table:table>
 </office:spreadsheet></office:body>
</office:document-content>";
        WriteOdsRaw(path, content);

        var rows = SpreadsheetReader.ReadFirstSheet(path);
        Assert.Equal(5, rows.Count);                                    // 2 blank rows kept mid-sheet, empty tail dropped
        Assert.All(rows, r => Assert.Equal(4, r.Length));               // trailing columns dropped
        Assert.All(rows[2], f => Assert.Equal("", f));
        Assert.Equal("Ann Lee  B", rows[1][0]);                         // <text:s/> spaces
        Assert.Equal("192000000000017", rows[1][1]);                    // office:value, not the display text
        Assert.Equal(new[] { "88", "88" }, rows[1][2..4]);              // repeated columns
        Assert.Equal("Two\nLines", rows[4][0]);                         // multiple paragraphs
        Assert.Equal("", rows[4][1]);                                   // covered cell
        Assert.Equal("", rows[4][2]);                                   // blank cell mid-row keeps its column
        Assert.Equal("0.5", rows[4][3]);

        var players = new CsvPlayerLoader().Load(path);
        Assert.Equal(new[] { "Ann Lee  B", "Two\nLines" }, players.Select(p => p.Name));
        Assert.DoesNotContain(players, p => p.Name == "Should Not Load");
        Assert.Equal(88, players[0].Attributes["speed"]);
    }

    // ---------- newest file / types / lock files ----------

    [Fact]
    public void Newest_File_Respects_Ticked_Types_And_Modified_Time()
    {
        var t0 = DateTime.UtcNow.AddHours(-5);
        string make(string name, int minutes)
        {
            var p = Path.Combine(_dir, name);
            File.WriteAllText(p, "name\nX\n");
            File.SetLastWriteTimeUtc(p, t0.AddMinutes(minutes));
            return p;
        }
        var csv = make("a.csv", 10);
        var xls = make("b.xls", 20);
        var xlsx = make("c.xlsx", 30);
        var ods = make("d.ods", 40);
        make("notes.txt", 50);                               // not a player file

        Assert.Equal(ods, CsvPlayerLoader.FindNewestPlayerFile(_dir, CsvPlayerLoader.SupportedExtensions));
        Assert.Equal(xlsx, CsvPlayerLoader.FindNewestPlayerFile(_dir, new[] { ".csv", ".xlsx" }));
        Assert.Equal(csv, CsvPlayerLoader.FindNewestCsv(_dir));

        // Default = the types ticked in Settings
        CsvPlayerLoader.ImportFileTypes = CsvPlayerLoader.NormalizeFileTypes(new[] { "xls", ".CSV" });
        Assert.Equal(xls, CsvPlayerLoader.FindNewestPlayerFile(_dir));
        CsvPlayerLoader.ImportFileTypes = CsvPlayerLoader.SupportedExtensions;
        Assert.Equal(ods, CsvPlayerLoader.FindNewestPlayerFile(_dir));
    }

    [Fact]
    public void Lock_And_Temp_Files_Are_Ignored()
    {
        var real = Path.Combine(_dir, "players.xlsx");
        File.WriteAllText(real, "x");
        File.SetLastWriteTimeUtc(real, DateTime.UtcNow.AddHours(-1));
        File.WriteAllText(Path.Combine(_dir, "~$players.xlsx"), "lock");          // Excel owner file
        File.WriteAllText(Path.Combine(_dir, ".~lock.players.ods#"), "lock");     // LibreOffice lock
        File.WriteAllText(Path.Combine(_dir, "~$old.csv"), "lock");

        Assert.Equal(real, CsvPlayerLoader.FindNewestPlayerFile(_dir, CsvPlayerLoader.SupportedExtensions));
        Assert.True(CsvPlayerLoader.IsTempOrLockFile("~$players.xlsx"));
        Assert.True(CsvPlayerLoader.IsTempOrLockFile(".~lock.players.ods#"));
        Assert.False(CsvPlayerLoader.IsTempOrLockFile("players.xlsx"));
    }

    [Theory]
    [InlineData(null, ".csv,.xls,.xlsx,.ods")]
    [InlineData("", ".csv,.xls,.xlsx,.ods")]
    [InlineData("xlsx", ".xlsx")]
    [InlineData(".ODS,csv", ".csv,.ods")]
    [InlineData("*.xls,.txt", ".xls")]
    [InlineData(".txt", ".csv,.xls,.xlsx,.ods")]   // nothing valid → all types
    public void NormalizeFileTypes_Keeps_Supported_Types(string? raw, string expected)
    {
        var input = raw == null ? null : raw.Split(',', StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(expected, string.Join(",", CsvPlayerLoader.NormalizeFileTypes(input)));
    }

    // ---------- settings ----------

    [Fact]
    public void Settings_Round_Trip_And_Old_Json_Means_All_Types()
    {
        var prev = AppSettings.PathOverride;
        AppSettings.PathOverride = Path.Combine(_dir, "settings.json");
        try
        {
            File.WriteAllText(AppSettings.PathOverride, "{\"ManagerBoost\":3}");   // written before this setting existed
            var old = AppSettings.Load();
            Assert.Equal(CsvPlayerLoader.SupportedExtensions, CsvPlayerLoader.NormalizeFileTypes(old.ImportFileTypes));

            old.ImportFileTypes = new List<string> { ".xlsx", ".ods" };
            old.Save();
            Assert.Equal(new[] { ".xlsx", ".ods" }, AppSettings.Load().ImportFileTypes);
        }
        finally
        {
            AppSettings.PathOverride = prev;
        }
    }

    // ---------- bad files ----------

    [Theory]
    [InlineData("broken.xlsx", "XLSX")]
    [InlineData("broken.xls", "XLS")]
    [InlineData("broken.ods", "ODS")]
    public void Damaged_File_Gives_Clear_Error(string name, string kind)
    {
        var path = Path.Combine(_dir, name);
        File.WriteAllText(path, "this is not a spreadsheet");
        var ex = Assert.Throws<InvalidDataException>(() => new CsvPlayerLoader().Load(path));
        Assert.Contains(name, ex.Message);
        Assert.Contains($"as a {kind} file", ex.Message);
    }

    [Fact]
    public void Missing_File_Gives_Clear_Error()
    {
        var path = Path.Combine(_dir, "gone.xlsx");
        var ex = Assert.Throws<FileNotFoundException>(() => new CsvPlayerLoader().Load(path));
        Assert.Contains("gone.xlsx", ex.Message);
    }

    // ---------- helpers ----------

    /// <summary>Header + first players of the invented squad (players_invented.csv) as text fields.</summary>
    internal static List<string[]> SampleTable()
    {
        using var reader = new StreamReader(Path.Combine(FixturesDir(), "players_invented.csv"));
        using var csv = new CsvHelper.CsvReader(reader, CultureInfo.InvariantCulture);
        var rows = new List<string[]>();
        while (csv.Read() && rows.Count <= SampleRows)
            rows.Add(Enumerable.Range(0, csv.Parser.Count).Select(i => csv.GetField(i) ?? "").ToArray());
        return rows;
    }

    /// <summary>Numbers go in number cells (as Excel/LibreOffice store them), except the text-id cell.</summary>
    static bool AsNumber(List<string[]> rows, int r, int c, out double d)
    {
        d = 0;
        bool textId = r == TextIdRow && rows[0][c] == "player_id";
        return r > 0 && !textId && rows[r][c].Trim().Length > 0
            && double.TryParse(rows[r][c], NumberStyles.Float, CultureInfo.InvariantCulture, out d);
    }

    void AssertSamePlayers(string path)
    {
        var csvPath = Path.Combine(_dir, "expected.csv");
        var table = SampleTable();
        File.WriteAllLines(csvPath, table.Select(r => string.Join(",", r.Select(f => "\"" + f.Replace("\"", "\"\"") + "\""))));
        var expected = new CsvPlayerLoader().Load(csvPath);
        var actual = new CsvPlayerLoader().Load(path);

        Assert.Equal(SampleRows, expected.Count);
        Assert.Equal(expected.Count, actual.Count);
        for (int i = 0; i < expected.Count; i++)
            AssertSame(expected[i], actual[i]);
    }

    static void AssertSame(Player e, Player a)
    {
        Assert.Equal(e.Name, a.Name);
        Assert.Equal(e.PlayerId, a.PlayerId);
        Assert.Equal(e.Position, a.Position);
        Assert.Equal(e.Playstyle, a.Playstyle);
        Assert.Equal(e.Team, a.Team);
        Assert.Equal(e.Height, a.Height);
        Assert.Equal(e.Age, a.Age);
        Assert.Equal(e.ProgressionPoints, a.ProgressionPoints);
        Assert.Equal(e.Overall, a.Overall);
        Assert.Equal(e.LegCoverageRadius, a.LegCoverageRadius);
        Assert.Equal(e.ArmLength, a.ArmLength);
        Assert.Equal(e.Attributes.OrderBy(kv => kv.Key), a.Attributes.OrderBy(kv => kv.Key));
        Assert.Equal(e.Affinities.OrderBy(kv => kv.Key), a.Affinities.OrderBy(kv => kv.Key));
        Assert.Equal(e.Skills, a.Skills);
    }

    /// <summary>Minimal valid .xlsx: one data sheet (inline strings + numbers) plus a second sheet.</summary>
    internal static void WriteXlsx(string path, List<string[]> rows)
    {
        static string Col(int c) { var s = ""; for (c++; c > 0; c = (c - 1) / 26) s = (char)('A' + (c - 1) % 26) + s; return s; }
        var sheet = new StringBuilder("<?xml version=\"1.0\" encoding=\"UTF-8\"?><worksheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\"><sheetData>");
        for (int r = 0; r < rows.Count; r++)
        {
            sheet.Append($"<row r=\"{r + 1}\">");
            for (int c = 0; c < rows[r].Length; c++)
            {
                var refName = Col(c) + (r + 1);
                if (AsNumber(rows, r, c, out var d))
                    sheet.Append($"<c r=\"{refName}\"><v>{d.ToString("R", CultureInfo.InvariantCulture)}</v></c>");
                else if (rows[r][c].Length > 0)
                    sheet.Append($"<c r=\"{refName}\" t=\"inlineStr\"><is><t xml:space=\"preserve\">{SecurityElement.Escape(rows[r][c])}</t></is></c>");
            }
            sheet.Append("</row>");
        }
        sheet.Append("</sheetData></worksheet>");
        const string notes = "<?xml version=\"1.0\" encoding=\"UTF-8\"?><worksheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\"><sheetData><row r=\"1\"><c r=\"A1\" t=\"inlineStr\"><is><t>name</t></is></c></row><row r=\"2\"><c r=\"A2\" t=\"inlineStr\"><is><t>Should Not Load</t></is></c></row></sheetData></worksheet>";

        using var zip = ZipFile.Open(path, ZipArchiveMode.Create);
        void add(string name, string text) { using var w = new StreamWriter(zip.CreateEntry(name).Open()); w.Write(text); }
        add("[Content_Types].xml", "<?xml version=\"1.0\" encoding=\"UTF-8\"?><Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\"><Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/><Default Extension=\"xml\" ContentType=\"application/xml\"/><Override PartName=\"/xl/workbook.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml\"/><Override PartName=\"/xl/worksheets/sheet1.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/><Override PartName=\"/xl/worksheets/sheet2.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/></Types>");
        add("_rels/.rels", "<?xml version=\"1.0\" encoding=\"UTF-8\"?><Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"xl/workbook.xml\"/></Relationships>");
        add("xl/workbook.xml", "<?xml version=\"1.0\" encoding=\"UTF-8\"?><workbook xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\" xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\"><sheets><sheet name=\"Players\" sheetId=\"1\" r:id=\"rId1\"/><sheet name=\"Notes\" sheetId=\"2\" r:id=\"rId2\"/></sheets></workbook>");
        add("xl/_rels/workbook.xml.rels", "<?xml version=\"1.0\" encoding=\"UTF-8\"?><Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet\" Target=\"worksheets/sheet1.xml\"/><Relationship Id=\"rId2\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet\" Target=\"worksheets/sheet2.xml\"/></Relationships>");
        add("xl/worksheets/sheet1.xml", sheet.ToString());
        add("xl/worksheets/sheet2.xml", notes);
    }

    const string OdsNs =
        "xmlns:office=\"urn:oasis:names:tc:opendocument:xmlns:office:1.0\" " +
        "xmlns:table=\"urn:oasis:names:tc:opendocument:xmlns:table:1.0\" " +
        "xmlns:text=\"urn:oasis:names:tc:opendocument:xmlns:text:1.0\" office:version=\"1.2\"";

    /// <summary>Minimal .ods: number cells for numbers (display text deliberately in E notation), a second table.</summary>
    internal static void WriteOds(string path, List<string[]> rows)
    {
        var xml = new StringBuilder($"<?xml version=\"1.0\" encoding=\"UTF-8\"?><office:document-content {OdsNs}><office:body><office:spreadsheet><table:table table:name=\"Players\">");
        for (int r = 0; r < rows.Count; r++)
        {
            xml.Append("<table:table-row>");
            for (int c = 0; c < rows[r].Length; c++)
            {
                if (AsNumber(rows, r, c, out var d))
                    xml.Append($"<table:table-cell office:value-type=\"float\" office:value=\"{d.ToString("R", CultureInfo.InvariantCulture)}\"><text:p>{d.ToString("0.#####E+0", CultureInfo.InvariantCulture)}</text:p></table:table-cell>");
                else if (rows[r][c].Length > 0)
                    xml.Append($"<table:table-cell office:value-type=\"string\"><text:p>{SecurityElement.Escape(rows[r][c])}</text:p></table:table-cell>");
                else
                    xml.Append("<table:table-cell/>");
            }
            xml.Append("</table:table-row>");
        }
        xml.Append("</table:table><table:table table:name=\"Notes\"><table:table-row><table:table-cell office:value-type=\"string\"><text:p>name</text:p></table:table-cell></table:table-row><table:table-row><table:table-cell office:value-type=\"string\"><text:p>Should Not Load</text:p></table:table-cell></table:table-row></table:table>");
        xml.Append("</office:spreadsheet></office:body></office:document-content>");
        WriteOdsRaw(path, xml.ToString());
    }

    static void WriteOdsRaw(string path, string contentXml)
    {
        using var zip = ZipFile.Open(path, ZipArchiveMode.Create);
        using (var w = new StreamWriter(zip.CreateEntry("mimetype", CompressionLevel.NoCompression).Open()))
            w.Write("application/vnd.oasis.opendocument.spreadsheet");
        using (var w = new StreamWriter(zip.CreateEntry("content.xml").Open()))
            w.Write(contentXml);
    }

    static string FixturesDir([CallerFilePath] string thisFile = "") =>
        Path.Combine(Path.GetDirectoryName(thisFile)!, "Fixtures");
}
