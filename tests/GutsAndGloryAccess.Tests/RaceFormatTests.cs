using GutsAndGloryAccess;
using Xunit;

public class RaceFormatTests
{
    [Theory]
    [InlineData(0, "ahead")]
    [InlineData(22, "ahead")]
    [InlineData(23, "ahead right")]
    [InlineData(90, "right")]
    [InlineData(135, "behind right")]
    [InlineData(180, "behind")]
    [InlineData(-180, "behind")]
    [InlineData(-90, "left")]
    [InlineData(-30, "ahead left")]
    [InlineData(330, "ahead left")]
    [InlineData(-150, "behind left")]
    public void Directions(double deg, string expected)
    {
        Assert.Equal(expected, RaceFormat.Direction(deg));
    }

    [Fact]
    public void WhereWithHeight()
    {
        Assert.Equal("45 metres ahead left, 6 metres below", RaceFormat.Where(44.6, -40, -6.2));
        Assert.Equal("1 metre right", RaceFormat.Where(1.2, 90, 1.0));
        Assert.Equal("close, 3 metres above", RaceFormat.Where(0.5, 0, 3));
        Assert.Equal("12 metres behind", RaceFormat.Where(12, 179, -1.4));
    }

    [Fact]
    public void CheckpointNames()
    {
        Assert.Equal("checkpoint 3 of 12", RaceFormat.Checkpoint(3, 12, false));
        Assert.Equal("finish line", RaceFormat.Checkpoint(12, 12, true));
    }

    [Fact]
    public void SpeedAndBoost()
    {
        Assert.Equal("34 miles per hour", RaceFormat.Speed("34 MPH"));
        Assert.Equal("55 kilometres per hour", RaceFormat.Speed("55 KPH"));
        Assert.Equal("", RaceFormat.Speed(""));
        Assert.Equal("boost 80 percent", RaceFormat.Percent(0.8f));
        Assert.Equal("boost 100 percent", RaceFormat.Percent(1.3f));
    }

    [Fact]
    public void Attitude()
    {
        Assert.Equal("on the ground, level", RaceFormat.Attitude(true, false, 3, -4));
        Assert.Equal("in the air, nose up 30 degrees, rolled left 15 degrees", RaceFormat.Attitude(false, false, 30, -15));
        Assert.Equal("in the air, upside down, nose down 12 degrees", RaceFormat.Attitude(false, true, -12, 2));
    }

    [Theory]
    [InlineData(2.4, "2.5")]
    [InlineData(1.1, "1")]
    [InlineData(0.6, "0.5")]
    [InlineData(12.6, "13")]
    public void Metres(double m, string said)
    {
        Assert.Equal(said, RaceFormat.Metres(m));
    }

    [Theory]
    [InlineData("Jump: 0 m", false)]
    [InlineData("Jump: 2 m", false)]
    [InlineData("Jump: 6 m", true)]
    [InlineData("Jump: 0 m + Front Flip", true)]
    [InlineData("Drift: 1 mJump: 1 m", false)]
    [InlineData("Drift: 25 m", true)]
    [InlineData("", false)]
    public void Stunts(string stunt, bool say)
    {
        Assert.Equal(say, RaceFormat.StuntWorthSaying(stunt));
    }
}
