using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Xml;
using ExcelDataReader;

namespace eFootballProgressionPlanner.Services;

/// <summary>
/// Reads the first worksheet of an .xls / .xlsx / .ods player file into rows of text fields
/// (row 0 = headers), formatted so the CSV mapping path sees the same text a CSV would hold:
/// whole numbers without scientific notation or separators (92000000003039), other numbers in
/// invariant culture (172.5), booleans as TRUE/FALSE, dates as yyyy-MM-dd, empty cells as "".
/// Fully empty trailing rows and columns are dropped; other sheets are ignored.
/// </summary>
public static class SpreadsheetReader
{
    /// <summary>Safety caps against "repeat this empty row a million times" in ODS / huge used ranges.</summary>
    const int MaxRows = 200_000;
    const int MaxColumns = 1_000;

    static SpreadsheetReader()
    {
        // .xls (BIFF) needs the legacy Windows code pages, which .NET Core doesn't load by default
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
    }

    public static bool IsSpreadsheet(string path) =>
        Path.GetExtension(path).ToLowerInvariant() is ".xls" or ".xlsx" or ".ods";

    /// <summary>First sheet as rows of fields. Throws IOException / InvalidDataException on bad files.</summary>
    public static List<string[]> ReadFirstSheet(string path)
    {
        using var stream = OpenShared(path);
        var rows = Path.GetExtension(path).ToLowerInvariant() == ".ods"
            ? ReadOds(stream)
            : ReadExcel(stream);
        return Trim(rows);
    }

    /// <summary>Text for a cell value, matching what a CSV export would contain.</summary>
    public static string FormatCell(object? value) => value switch
    {
        null => "",
        DBNull => "",
        string s => s,
        bool b => b ? "TRUE" : "FALSE",
        DateTime dt => dt.TimeOfDay == TimeSpan.Zero
            ? dt.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
            : dt.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
        TimeSpan ts => ts.ToString("c", CultureInfo.InvariantCulture),
        double d => FormatNumber(d),
        float f => FormatNumber(f),
        decimal m => m == decimal.Truncate(m)
            ? m.ToString("0", CultureInfo.InvariantCulture)
            : m.ToString(CultureInfo.InvariantCulture),
        IFormattable fm => fm.ToString(null, CultureInfo.InvariantCulture),
        _ => value.ToString() ?? "",
    };

    /// <summary>Whole numbers as plain digits (never 5.50714E+13); others as their shortest round-trip form.</summary>
    public static string FormatNumber(double d)
    {
        if (double.IsNaN(d) || double.IsInfinity(d)) return "";
        if (d == Math.Floor(d) && Math.Abs(d) < 1e17)
            return d.ToString("0", CultureInfo.InvariantCulture);
        return d.ToString("R", CultureInfo.InvariantCulture);
    }

    // ---------------- .xls / .xlsx (ExcelDataReader) ----------------

    static List<string[]> ReadExcel(Stream stream)
    {
        var rows = new List<string[]>();
        using var reader = ExcelReaderFactory.CreateReader(stream);
        // First sheet only: the reader starts on it; never call NextResult()
        while (reader.Read() && rows.Count < MaxRows)
        {
            int n = Math.Min(reader.FieldCount, MaxColumns);
            var row = new string[n];
            for (int i = 0; i < n; i++)
                row[i] = FormatCell(reader.GetValue(i));
            rows.Add(row);
        }
        return rows;
    }

    // ---------------- .ods (content.xml) ----------------

    const string TableNs = "urn:oasis:names:tc:opendocument:xmlns:table:1.0";
    const string OfficeNs = "urn:oasis:names:tc:opendocument:xmlns:office:1.0";
    const string TextNs = "urn:oasis:names:tc:opendocument:xmlns:text:1.0";

    static List<string[]> ReadOds(Stream stream)
    {
        using var zip = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: true);
        var entry = zip.GetEntry("content.xml")
            ?? throw new InvalidDataException("Not a valid .ods file (content.xml missing).");
        using var xml = XmlReader.Create(entry.Open(), new XmlReaderSettings
        {
            IgnoreWhitespace = false,
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
        });

        var rows = new List<string[]>();
        // Move to the first table
        while (xml.Read())
        {
            if (xml.NodeType == XmlNodeType.Element && xml.LocalName == "table" && xml.NamespaceURI == TableNs)
                break;
        }
        if (xml.EOF) return rows;
        if (xml.IsEmptyElement) return rows;
        int tableDepth = xml.Depth;
        long pendingEmptyRows = 0;

        while (xml.Read() && !(xml.NodeType == XmlNodeType.EndElement && xml.Depth == tableDepth))
        {
            if (xml.NodeType != XmlNodeType.Element || xml.NamespaceURI != TableNs || xml.LocalName != "table-row")
                continue;
            int repeat = ParseRepeat(xml.GetAttribute("number-rows-repeated", TableNs));
            var row = ReadOdsRow(xml);
            if (row.All(string.IsNullOrEmpty))
            {
                // Empty rows only count if real data follows (sheets end with ~1M repeated empty rows)
                pendingEmptyRows += repeat;
                continue;
            }
            for (; pendingEmptyRows > 0 && rows.Count < MaxRows; pendingEmptyRows--)
                rows.Add(Array.Empty<string>());
            pendingEmptyRows = 0;
            for (int r = 0; r < repeat && rows.Count < MaxRows; r++)
                rows.Add(row);
            if (rows.Count >= MaxRows) break;
        }
        return rows;
    }

    static string[] ReadOdsRow(XmlReader xml)
    {
        var cells = new List<string>();
        if (xml.IsEmptyElement) return cells.ToArray();
        int rowDepth = xml.Depth;
        long pendingEmpty = 0;
        while (xml.Read() && !(xml.NodeType == XmlNodeType.EndElement && xml.Depth == rowDepth))
        {
            if (xml.NodeType != XmlNodeType.Element || xml.NamespaceURI != TableNs) continue;
            if (xml.LocalName is not ("table-cell" or "covered-table-cell")) continue;
            int repeat = ParseRepeat(xml.GetAttribute("number-columns-repeated", TableNs));
            var value = ReadOdsCell(xml);
            if (value.Length == 0)
            {
                // Blank cells keep their positions, but only count if a value follows
                // (each row ends with thousands of repeated empty cells)
                pendingEmpty += repeat;
                continue;
            }
            for (; pendingEmpty > 0 && cells.Count < MaxColumns; pendingEmpty--)
                cells.Add("");
            pendingEmpty = 0;
            for (int c = 0; c < repeat && cells.Count < MaxColumns; c++)
                cells.Add(value);
        }
        return cells.ToArray();
    }

    static string ReadOdsCell(XmlReader xml)
    {
        var type = xml.GetAttribute("value-type", OfficeNs);
        string? typed = type switch
        {
            "float" or "percentage" or "currency" => ParseOdsNumber(xml.GetAttribute("value", OfficeNs)),
            "boolean" => xml.GetAttribute("boolean-value", OfficeNs) is "true" ? "TRUE" : "FALSE",
            "date" => xml.GetAttribute("date-value", OfficeNs) is { } dv ? FormatOdsDate(dv) : null,
            "time" => xml.GetAttribute("time-value", OfficeNs),
            _ => null,
        };

        // Always consume the cell's children so the reader stays aligned
        var text = ReadOdsCellText(xml);
        return typed ?? text;
    }

    static string ReadOdsCellText(XmlReader xml)
    {
        if (xml.IsEmptyElement) return "";
        int cellDepth = xml.Depth;
        var paragraphs = new List<string>();
        StringBuilder? current = null;
        while (xml.Read() && !(xml.NodeType == XmlNodeType.EndElement && xml.Depth == cellDepth))
        {
            switch (xml.NodeType)
            {
                case XmlNodeType.Element when xml.NamespaceURI == TextNs && xml.LocalName == "p":
                    current = new StringBuilder();
                    paragraphs.Add("");
                    if (xml.IsEmptyElement) current = null;
                    break;
                case XmlNodeType.EndElement when xml.NamespaceURI == TextNs && xml.LocalName == "p":
                    if (current != null) paragraphs[^1] = current.ToString();
                    current = null;
                    break;
                case XmlNodeType.Element when xml.NamespaceURI == TextNs && xml.LocalName == "s":
                    current?.Append(' ', ParseRepeat(xml.GetAttribute("c", TextNs)));
                    break;
                case XmlNodeType.Element when xml.NamespaceURI == TextNs && xml.LocalName == "tab":
                    current?.Append('\t');
                    break;
                case XmlNodeType.Element when xml.NamespaceURI == TextNs && xml.LocalName == "line-break":
                    current?.Append('\n');
                    break;
                case XmlNodeType.Text or XmlNodeType.SignificantWhitespace or XmlNodeType.Whitespace or XmlNodeType.CDATA:
                    current?.Append(xml.Value);
                    break;
            }
        }
        return string.Join("\n", paragraphs);
    }

    static string? ParseOdsNumber(string? raw)
    {
        if (raw == null) return null;
        return double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out var d)
            ? FormatNumber(d)
            : raw;
    }

    static string FormatOdsDate(string raw) =>
        DateTime.TryParse(raw, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var dt)
            ? FormatCell(dt)
            : raw;

    static int ParseRepeat(string? raw) =>
        int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) && n > 1
            ? Math.Min(n, MaxRows)
            : 1;

    // ---------------- shared ----------------

    /// <summary>Drop fully empty trailing rows and columns; pad rows to the same width.</summary>
    static List<string[]> Trim(List<string[]> rows)
    {
        int last = rows.Count - 1;
        while (last >= 0 && rows[last].All(string.IsNullOrEmpty)) last--;
        rows = rows.Take(last + 1).ToList();
        int width = 0;
        foreach (var r in rows)
        {
            int w = r.Length;
            while (w > 0 && string.IsNullOrEmpty(r[w - 1])) w--;
            width = Math.Max(width, w);
        }
        return rows.Select(r =>
        {
            var row = new string[width];
            for (int i = 0; i < width; i++) row[i] = i < r.Length ? r[i] ?? "" : "";
            return row;
        }).ToList();
    }

    /// <summary>Open read-only while Excel/LibreOffice may hold the file; fall back to a temp copy.</summary>
    static Stream OpenShared(string path)
    {
        try
        {
            return new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        }
        catch (IOException)
        {
            var ms = new MemoryStream();
            using (var src = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                src.CopyTo(ms);
            ms.Position = 0;
            return ms;
        }
    }
}
