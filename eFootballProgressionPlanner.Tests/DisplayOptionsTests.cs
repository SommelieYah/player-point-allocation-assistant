using eFootballProgressionPlanner.Services;

namespace eFootballProgressionPlanner.Tests;

/// <summary>Settings → Display…: the presets are combinations of text size and row height.</summary>
public class DisplayOptionsTests
{
    [Fact]
    public void Presets_Are_Text_Size_And_Row_Height()
    {
        Assert.Equal((12.0, 30.0), DisplayOptions.PresetValues("Compact"));
        Assert.Equal((13.0, 36.0), DisplayOptions.PresetValues("Comfortable"));
        Assert.Equal((12.0, 20.0), DisplayOptions.PresetValues("Dense"));
        Assert.Equal("Dense", DisplayOptions.PresetOf(12, 20));
        Assert.Equal("Custom", DisplayOptions.PresetOf(14, 33));
    }

    [Fact]
    public void Rows_Never_Go_Below_What_The_Text_Needs()
    {
        Assert.Equal(20, DisplayOptions.MinRowHeight(12));
        Assert.Equal(23, DisplayOptions.MinRowHeight(14));
        Assert.Equal(23, DisplayOptions.ClampRow(10, 14));
        Assert.Equal(60, DisplayOptions.ClampRow(90, 12));
        Assert.Equal(18, DisplayOptions.ClampText(40));
        Assert.Equal("Normal", DisplayOptions.RowChoiceOf(33, 14));
        Assert.Equal("", DisplayOptions.RowChoiceOf(31, 14));
        Assert.True(DisplayOptions.IsTight(20, 12));
        Assert.False(DisplayOptions.IsTight(30, 12));
    }
}
