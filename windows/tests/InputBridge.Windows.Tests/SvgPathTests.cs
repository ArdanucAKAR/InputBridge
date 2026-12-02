using System.Drawing;
using Xunit;

namespace InputBridge.Windows.Tests;

public class SvgPathTests
{
    [Fact]
    public void Parse_LinesAndClose()
    {
        var figure = Assert.Single(SvgPath.Parse("M1 2h3v4H1z"));

        Assert.True(figure.Closed);
        Assert.Equal(new PointF(1, 2), figure.Points[0]);
        AssertEnds(figure, (4, 2), (4, 6), (1, 6));
    }

    [Fact]
    public void Parse_LinesBecomeStraightCubics()
    {
        var figure = Assert.Single(SvgPath.Parse("M0 0L3 0"));

        Assert.False(figure.Closed);
        Assert.Equal(4, figure.Points.Length);
        Assert.Equal(new PointF(1, 0), figure.Points[1]);
        Assert.Equal(new PointF(2, 0), figure.Points[2]);
    }

    [Fact]
    public void Parse_ReadsPackedNumbers()
    {
        // Minified paths run numbers together: ".75.75" is two numbers, so is "1-1.5".
        var figure = Assert.Single(SvgPath.Parse("M.5.25l1-1.5L2e1 1"));

        Assert.Equal(new PointF(0.5f, 0.25f), figure.Points[0]);
        AssertEnds(figure, (1.5f, -1.25f), (20, 1));
    }

    [Fact]
    public void Parse_RepeatedCoordinatesAfterMoveAreLines()
    {
        var figure = Assert.Single(SvgPath.Parse("m1 1 2 0 0 2"));

        AssertEnds(figure, (3, 1), (3, 3));
    }

    [Fact]
    public void Parse_RelativeCommandAfterCloseStartsAtTheFigureStart()
    {
        var figures = SvgPath.Parse("M2 2h4v4zm1 1h1");

        Assert.Equal(2, figures.Count);
        Assert.Equal(new PointF(3, 3), figures[1].Points[0]);
        AssertEnds(figures[1], (4, 3));
    }

    [Fact]
    public void Parse_QuarterArc()
    {
        var figure = Assert.Single(SvgPath.Parse("M10 0A10 10 0 0 1 20 10"));

        AssertEnds(figure, (20, 10));
        // A quarter circle around (10, 10) is one cubic whose controls lie on the tangents.
        Assert.Equal(4, figure.Points.Length);
        AssertNear(new PointF(15.523f, 0), figure.Points[1]);
        AssertNear(new PointF(20, 4.477f), figure.Points[2]);
    }

    [Fact]
    public void Parse_HalfArcSweepsTheChosenSide()
    {
        // From (0,5) to (10,5) around (5,5): sweep 1 passes over the top (y = 0), sweep 0 under the bottom.
        var over = Assert.Single(SvgPath.Parse("M0 5a5 5 0 0 1 10 0"));
        var under = Assert.Single(SvgPath.Parse("M0 5a5 5 0 0 0 10 0"));

        AssertEnds(over, (5, 0), (10, 5));
        AssertEnds(under, (5, 10), (10, 5));
    }

    [Fact]
    public void Parse_ArcWithTooSmallRadiusIsScaledUp()
    {
        var figure = Assert.Single(SvgPath.Parse("M0 0A1 1 0 0 1 10 0"));

        AssertEnds(figure, (5, -5), (10, 0));
    }

    [Fact]
    public void Parse_QuadraticAndSmoothCurves()
    {
        var quadratic = Assert.Single(SvgPath.Parse("M0 0Q3 3 6 0T12 0"));
        // Q becomes a cubic with controls two thirds of the way to the quadratic control; T mirrors that control.
        AssertNear(new PointF(2, 2), quadratic.Points[1]);
        AssertNear(new PointF(4, 2), quadratic.Points[2]);
        AssertNear(new PointF(8, -2), quadratic.Points[4]);

        var cubic = Assert.Single(SvgPath.Parse("M0 0C1 1 2 1 3 0S5 -1 6 0"));
        AssertNear(new PointF(4, -1), cubic.Points[4]);
    }

    [Theory]
    [InlineData("")]
    [InlineData("L1 1")]
    [InlineData("M1")]
    [InlineData("M1 1X")]
    public void Parse_RejectsBrokenData(string data) =>
        Assert.Throws<FormatException>(() => SvgPath.Parse(data));

    /// <summary>The end points of the figure's cubics, in order.</summary>
    private static void AssertEnds(SvgFigure figure, params (float X, float Y)[] ends)
    {
        Assert.Equal(1 + 3 * ends.Length, figure.Points.Length);
        for (var i = 0; i < ends.Length; i++) AssertNear(new PointF(ends[i].X, ends[i].Y), figure.Points[3 * (i + 1)]);
    }

    private static void AssertNear(PointF expected, PointF actual)
    {
        Assert.True(Math.Abs(expected.X - actual.X) < 0.01f && Math.Abs(expected.Y - actual.Y) < 0.01f,
            $"expected {expected}, got {actual}");
    }
}
