using System.Collections.Generic;
using GutsAndGloryAccess;
using Xunit;

public class RouteTests
{
    [Fact]
    public void StraightRouteHasNoCorners()
    {
        var r = new Route(new List<P2> { new P2(0, 0), new P2(200, 0) });
        Assert.Empty(r.Corners);
        Assert.InRange(r.Length, 198f, 201f);
    }

    [Fact]
    public void EastThenNorthIsOneLeftCorner()
    {
        var r = new Route(new List<P2> { new P2(0, 0), new P2(100, 0), new P2(100, 100) });
        var c = Assert.Single(r.Corners);
        Assert.InRange(c.Angle, -100f, -75f);
        Assert.InRange(c.S, 80f, 100f);
    }

    [Fact]
    public void GentleWobbleIsNotACorner()
    {
        var pts = new List<P2>();
        for (var k = 0; k <= 50; k++) pts.Add(new P2(k * 4f, (k % 2) * 2f));
        Assert.Empty(new Route(pts).Corners);
    }

    [Fact]
    public void PlannerFollowsTheRoadAroundACorner()
    {
        // An L of road: along z = 0 from x 0 to 200, then up x = 200 to z 200. Straight across is
        // 283 m of off-road; the road is 400 m and wins.
        var g = new RoadGrid(-20, -20, 2, 130, 130);
        for (var x = 0f; x <= 200f; x += 1f) for (var w = -4f; w <= 4f; w += 1f) g.Mark(x, w);
        for (var z = 0f; z <= 200f; z += 1f) for (var w = -4f; w <= 4f; w += 1f) g.Mark(200 + w, z);
        var r = new RoutePlanner(g).Find(new P2(0, 0), new P2(200, 200));
        Assert.NotNull(r);
        Assert.True(r.OnRoad > 0.95f, "on road " + r.OnRoad);
        Assert.InRange(r.Length, 380f, 420f);
        var c = Assert.Single(r.Corners);
        Assert.True(c.Angle < -60f, "angle " + c.Angle);
        var mid = r.At(100f);
        Assert.InRange(mid.Z, -5f, 5f);
    }

    [Fact]
    public void NearestAndAt()
    {
        var r = new Route(new List<P2> { new P2(0, 0), new P2(100, 0) });
        var k = r.Nearest(new P2(50, 6), -1, out var d);
        Assert.InRange(r.S[k], 46f, 54f);
        Assert.InRange(d, 5.5f, 8f);
        Assert.InRange(r.At(30f).X, 29.5f, 30.5f);
    }

    [Theory]
    [InlineData(-90, 42, "left, 40 metres")]
    [InlineData(120, 7, "sharp right, 5 metres")]
    [InlineData(40, 63, "easy right, 60 metres")]
    [InlineData(-170, 100, "hairpin left, 100 metres")]
    public void CornerWording(double angle, double metres, string expected)
    {
        Assert.Equal(expected, RaceFormat.Corner(angle, metres));
    }
}
