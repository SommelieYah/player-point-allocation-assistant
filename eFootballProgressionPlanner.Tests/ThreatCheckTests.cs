using eFootballProgressionPlanner.Services;
using static eFootballProgressionPlanner.Services.ThreatCheck;

namespace eFootballProgressionPlanner.Tests;

/// <summary>Defensive threat check duel rules (ThreatCheck; sources in Docs/SOURCES_LEDGER.md).</summary>
public class ThreatCheckTests
{
    static Card C(string n, int h = 185, int jump = 80, int pc = 85, int acc = 85, int spd = 85) =>
        new(n, "CB", h, jump, pc, acc, spd);

    [Fact]
    public void Aerial_Reach_Is_Height_Plus_Jump()
    {
        Assert.Equal(190 + 0.74 * 80, Reach(C("x", h: 190, jump: 80)), 6);
        // 10 Jump points ≈ 7.4 cm: a 185 cm CB with Jump 90 out-reaches a 190 cm striker with Jump 80
        Assert.False(Aerial(C("cb", h: 185, jump: 90), C("st", h: 190, jump: 80)).Lost);
        Assert.True(Aerial(C("cb", h: 180, jump: 80), C("st", h: 190, jump: 80)).Lost);
    }

    [Theory]
    [InlineData(90, 99, false)]   // "90 is enough against a 99"
    [InlineData(89, 99, true)]
    [InlineData(80, 88, false)]
    public void Physical_Contact_Within_9_Holds(int def, int att, bool lost) =>
        Assert.Equal(lost, Physical(C("d", pc: def), C("a", pc: att)).Lost);

    [Theory]
    [InlineData(90, 92, false)]   // above 90 each point is worth ~40%: a 2-point gap barely matters
    [InlineData(88, 90, false)]
    [InlineData(85, 92, true)]
    public void Pace_Uses_The_60_90_Curve(int def, int att, bool lost) =>
        Assert.Equal(lost, Pace(C("d", acc: def), C("a", acc: att)).Lost);

    [Fact]
    public void Report_Lists_Duels_And_Biggest_Losses()
    {
        var defs = new[] { C("Short CB", h: 178, jump: 70, pc: 80, acc: 80) };
        var big = new[] { C("Tall ST", h: 195, jump: 85, pc: 95, acc: 92) };
        var r = Evaluate(defs, big, big, big);
        Assert.Equal(3, r.Duels.Count);
        Assert.All(r.Duels, d => Assert.True(d.Lost));
        var md = ToMarkdown(r, "Test XI", 3, new DateTime(2026, 11, 7));
        Assert.Contains("# Defensive threat check", md);
        Assert.Contains("| Short CB | CB |", md);
        Assert.Contains("## Biggest lost duels", md);
        Assert.Contains("judgement threshold", md);
    }
}
