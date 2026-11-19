using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using ExcelDataReader;
using eFootballProgressionPlanner.Services;
using Xunit;

namespace eFootballProgressionPlanner.Tests;

/// <summary>
/// The shipped blank player file (Templates/Player template.xlsx/.csv): loads correctly, keeps
/// player_id as text, documents every column, ships with the build, and is never auto-loaded.
/// </summary>
public class PlayerFileTemplateTests : IDisposable
{
    readonly string _dir = Path.Combine(Path.GetTempPath(), "efp_tpl_" + Guid.NewGuid().ToString("N"));

    public PlayerFileTemplateTests()
    {
        Directory.CreateDirectory(_dir);
        System.Text.Encoding.RegisterProvider(System.Text.CodePagesEncodingProvider.Instance); // ExcelDataReader
    }

    public void Dispose()
    {
        try { Directory.Delete(_dir, true); } catch { }
    }

    static string TemplatesDir([CallerFilePath] string thisFile = "") =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(thisFile)!, "..", "Templates"));

    static string Xlsx => Path.Combine(TemplatesDir(), "Player template.xlsx");
    static string Csv => Path.Combine(TemplatesDir(), "Player template.csv");

    [Theory]
    [InlineData("xlsx")]
    [InlineData("csv")]
    public void Template_Loads_Sample_Cards(string kind)
    {
        var players = new CsvPlayerLoader().Load(kind == "xlsx" ? Xlsx : Csv);
        Assert.Equal(5, players.Count);
        Assert.All(players, p => Assert.StartsWith("Sample ", p.Name));
        Assert.Equal(new[] { "9000000000001", "9000000000002", "9000000000003", "9000000000004", "9000000000005" },
            players.Select(p => p.PlayerId));
        Assert.All(players, p => Assert.DoesNotContain("E", p.PlayerId, StringComparison.OrdinalIgnoreCase));
        Assert.All(players, p => Assert.True(p.ProgressionPoints > 0));
        Assert.All(players, p => Assert.NotEmpty(p.Affinities));

        var cb = players.Single(p => p.Name == "Sample Centre-Back");
        Assert.Equal("N", cb.Affinities["CB"]);
        Assert.Equal("T", cb.Affinities["DMF"]);
        Assert.Equal(new[] { "Aerial Block" }, cb.Boosters);
        Assert.Contains("Interception", cb.Skills);
        Assert.Equal(83, cb.GetAttr("def_awareness"));
        Assert.Equal(183.5, cb.LegCoverageRadius, 3);
        Assert.Equal("CB", cb.Position);
        Assert.Equal("Unwavering", cb.Form);

        var mid = players.Single(p => p.Name == "Sample Midfielder");
        Assert.Equal(0, mid.LegCoverageRadius);        // body metrics left blank = optional
        Assert.Empty(mid.Boosters);
        Assert.Equal("Right", mid.StrongFoot);
    }

    [Fact]
    public void Xlsx_And_Csv_Templates_Hold_The_Same_Cards()
    {
        var a = new CsvPlayerLoader().Load(Xlsx);
        var b = new CsvPlayerLoader().Load(Csv);
        Assert.Equal(a.Count, b.Count);
        for (int i = 0; i < a.Count; i++)
        {
            Assert.Equal(a[i].Name, b[i].Name);
            Assert.Equal(a[i].PlayerId, b[i].PlayerId);
            Assert.Equal(a[i].Attributes.OrderBy(k => k.Key), b[i].Attributes.OrderBy(k => k.Key));
            Assert.Equal(a[i].Affinities.OrderBy(k => k.Key), b[i].Affinities.OrderBy(k => k.Key));
            Assert.Equal(a[i].Skills, b[i].Skills);
            Assert.Equal(a[i].Boosters, b[i].Boosters);
            Assert.Equal(a[i].Height, b[i].Height);
            Assert.Equal(a[i].TorsoCollision, b[i].TorsoCollision, 3);
        }
    }

    static List<List<string>> Sheet(string name)
    {
        using var stream = File.Open(Xlsx, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var reader = ExcelReaderFactory.CreateReader(stream);
        var ds = new List<List<string>>();
        do
        {
            if (!string.Equals(reader.Name, name, StringComparison.Ordinal)) continue;
            while (reader.Read())
                ds.Add(Enumerable.Range(0, reader.FieldCount).Select(i => reader.GetValue(i)?.ToString() ?? "").ToList());
            return ds;
        } while (reader.NextResult());
        throw new InvalidOperationException($"sheet {name} missing");
    }

    [Fact]
    public void Columns_Sheet_Documents_Every_Template_Column()
    {
        var headers = Sheet("Players")[0].Where(h => h.Length > 0).ToList();
        var documented = Sheet("Columns").Skip(1).Select(r => r[0]).ToHashSet(StringComparer.OrdinalIgnoreCase);
        Assert.All(headers, h => Assert.Contains(h, documented));
        Assert.Contains("booster", headers);
        Assert.Contains("player_id", headers);
        Assert.DoesNotContain("Joined", headers);                 // owner-only helper column not shipped
        // Every attribute / card / body field the planner reads is a template column
        foreach (var f in AttributeRules.FixedFields)
            Assert.Contains(f.Key, headers);
        Assert.NotEmpty(Sheet("Read me"));
    }

    [Fact]
    public void Player_Id_Cells_Are_Text_In_The_Xlsx()
    {
        // Text cells come back as strings; number cells as doubles (which Excel would show as 9E+12)
        using var stream = File.Open(Xlsx, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var reader = ExcelReaderFactory.CreateReader(stream);
        reader.Read();
        int col = Enumerable.Range(0, reader.FieldCount).First(i => reader.GetValue(i)?.ToString() == "player_id");
        int rows = 0;
        while (reader.Read())
        {
            if (reader.GetValue(0) == null) continue;
            Assert.IsType<string>(reader.GetValue(col));
            rows++;
        }
        Assert.Equal(5, rows);
    }

    [Fact]
    public void Templates_Are_Copied_Next_To_The_App()
    {
        var shipped = Path.Combine(AppContext.BaseDirectory, "Templates");
        Assert.True(File.Exists(Path.Combine(shipped, "Player template.xlsx")));
        Assert.True(File.Exists(Path.Combine(shipped, "Player template.csv")));
    }

    [Fact]
    public void Template_Copies_Are_Never_Picked_As_The_Newest_File()
    {
        var real = Path.Combine(_dir, "my cards.csv");
        File.Copy(Csv, real);
        File.SetLastWriteTimeUtc(real, DateTime.UtcNow.AddHours(-2));
        foreach (var name in new[] { "Player template.xlsx", "player TEMPLATE (copy).csv", "Player template.ods" })
            File.Copy(Xlsx, Path.Combine(_dir, name));       // newer than the real file

        Assert.True(CsvPlayerLoader.IsTemplateFile("Player template.xlsx"));
        Assert.True(CsvPlayerLoader.IsTemplateFile("player template (2).csv"));
        Assert.False(CsvPlayerLoader.IsTemplateFile("My players.xlsx"));
        Assert.Equal(real, CsvPlayerLoader.FindNewestPlayerFile(_dir, new[] { ".csv", ".xlsx", ".ods" }));
        Assert.Single(CsvPlayerLoader.EnumeratePlayerFiles(_dir, new[] { ".csv", ".xlsx", ".ods" }));

        File.Delete(real);
        Assert.Null(CsvPlayerLoader.FindNewestPlayerFile(_dir, new[] { ".csv", ".xlsx", ".ods" }));
    }
}
