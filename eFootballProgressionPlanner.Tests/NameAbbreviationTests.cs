using eFootballProgressionPlanner.ViewModels;
using Xunit;

namespace eFootballProgressionPlanner.Tests;

public class NameAbbreviationTests
{
    [Theory]
    [InlineData("Kofi Adeyemi 2nd", "K Adeyemi 2nd")]
    [InlineData("Davi 1st", "Davi 1st")]
    [InlineData("Davi", "Davi")]
    [InlineData("Bram van Rydberg", "B van Rydberg")]
    [InlineData("Oskar Lindqvist", "O Lindqvist")]
    [InlineData("Arlo Mac Kerrigan 1s", "A Mac Kerrigan 1s")]
    [InlineData("NEWNils Varga", "N Varga")]
    public void Abbreviate(string input, string expected)
    {
        Assert.Equal(expected, PlayerRow.AbbreviatePlayerName(input));
    }
}
