using System;
using GutsAndGloryAccess;
using Xunit;

public class TextCleanTests
{
    [Theory]
    [InlineData("QUALITY PRESETS", "quality presets")]
    [InlineData("Frames per Second (FPS)", "Frames per Second (FPS)")]
    [InlineData("<b>START & FINISH POINT</b>\nfor this track!", "START & FINISH POINT for this track!")]
    [InlineData("OFF", "off")]
    [InlineData("4X", "4X")]
    [InlineData("Jedediah \"HakJak\" Steen\r", "Jedediah \"HakJak\" Steen")]
    [InlineData(null, "")]
    public void Clean(string input, string expected) => Assert.Equal(expected, TextClean.Clean(input));

    [Theory]
    [InlineData("RewardBtn_forward", "reward btn forward")]
    [InlineData("Back to Main Menu Btn (1)", "back to main menu btn")]
    [InlineData("HoverBoard", "hover board")]
    [InlineData("ATV", "atv")]
    public void FromObjectName(string input, string expected) => Assert.Equal(expected, TextClean.FromObjectName(input));

    [Theory]
    [InlineData("00:00.000", true)]
    [InlineData("00:00:000", true)]
    [InlineData("00:12.340", false)]
    [InlineData("", false)]
    public void IsZeroTime(string input, bool expected) => Assert.Equal(expected, TextClean.IsZeroTime(input));

    [Theory]
    [InlineData("00:09.120", "9.12 seconds")]
    [InlineData("01:23.456", "1 minute 23.456 seconds")]
    [InlineData("02:00.000", "2 minutes 0 seconds")]
    [InlineData("00:01.000", "1 second")]
    [InlineData("0 MPH", "0 MPH")]
    public void SpeakTime(string input, string expected) => Assert.Equal(expected, TextClean.SpeakTime(input));

    [Fact]
    public void JoinSkipsBlanksAndRepeats() =>
        Assert.Equal("Junior, Complete 20 Tracks to Unlock", TextClean.Join(new[] { "Junior", "", "  ", "Junior", "Complete 20 Tracks to Unlock" }));
}

public class MenuFormatTests
{
    [Fact]
    public void FullItem() =>
        Assert.Equal("Master Volume, slider, 80%, 2 of 3",
            MenuFormat.Item(new MenuItem { Label = "Master Volume", Role = "slider", Value = "80%", Position = 2, Count = 3 }));

    [Fact]
    public void SingleItemHasNoPosition() =>
        Assert.Equal("Go!", MenuFormat.Item(new MenuItem { Label = "Go!", Position = 1, Count = 1 }));

    [Fact]
    public void ValueEqualToLabelIsNotRepeated() =>
        Assert.Equal("English, combo box", MenuFormat.Item(new MenuItem { Label = "English", Role = "combo box", Value = "English" }));

    [Fact]
    public void Context() => Assert.Equal("Paused. Resume, 1 of 7", MenuFormat.WithContext("Paused", "Resume, 1 of 7"));

    [Fact]
    public void EmptyContext() => Assert.Equal("Resume", MenuFormat.WithContext("", "Resume"));
}

public class RepeatFilterTests
{
    [Fact]
    public void DropsQuickRepeatOnly()
    {
        var f = new RepeatFilter(TimeSpan.FromMilliseconds(400));
        var t = new DateTime(2026, 1, 1);
        Assert.True(f.Allow("a", t));
        Assert.False(f.Allow("a", t.AddMilliseconds(100)));
        Assert.True(f.Allow("b", t.AddMilliseconds(150)));
        Assert.True(f.Allow("b", t.AddMilliseconds(600)));
        f.Reset();
        Assert.True(f.Allow("b", t.AddMilliseconds(610)));
    }
}
