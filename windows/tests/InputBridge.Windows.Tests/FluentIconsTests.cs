using System.Drawing;
using Xunit;

namespace InputBridge.Windows.Tests;

public class FluentIconsTests
{
    public static TheoryData<string, int> AllIcons()
    {
        var data = new TheoryData<string, int>();
        foreach (var name in FluentIcons.Names)
        foreach (var size in FluentIcons.Sizes(name))
            data.Add(name, size);
        return data;
    }

    [Theory]
    [MemberData(nameof(AllIcons))]
    public void EveryIcon_ParsesAndStaysInsideItsViewBox(string name, int size)
    {
        var figures = SvgPath.Parse(FluentIcons.Data(name, size));

        Assert.NotEmpty(figures);
        const float Slack = 0.001f; // arcs that end on the edge come back a rounding error past it
        foreach (var point in figures.SelectMany(f => f.Points))
            Assert.True(point.X >= -Slack && point.X <= size + Slack && point.Y >= -Slack && point.Y <= size + Slack,
                $"{name} {size}: {point}");
    }

    [Theory]
    [InlineData("keyboard_regular", 16, 16)]
    [InlineData("keyboard_regular", 20, 20)]
    [InlineData("keyboard_regular", 24, 24)]
    [InlineData("keyboard_regular", 32, 16)]   // no 32 px design: the 16 px one doubled keeps its strokes on whole pixels
    [InlineData("flash_filled", 8, 16)]        // the 16 px design halved
    [InlineData("flash_filled", 10, 20)]
    [InlineData("flash_filled", 12, 12)]
    [InlineData("headphones_regular", 40, 20)] // 20 px doubled
    [InlineData("headphones_regular", 18, 20)] // nothing fits exactly: the next larger design, scaled down
    [InlineData("headphones_regular", 64, 32)]
    public void Design_PicksTheSizeThatScalesCleanest(string name, int size, int design) =>
        Assert.Equal(design, FluentIcons.Design(name, size));

    [Fact]
    public void Path_ScalesTheDesignIntoTheBox()
    {
        using var path = FluentIcons.Path("keyboard_regular", new RectangleF(10, 20, 32, 32));
        var bounds = path.GetBounds();

        // keyboard_16_regular spans x 1..15 and y 3..13; doubled and moved by (10, 20).
        Assert.Equal(12, bounds.X, 2);
        Assert.Equal(26, bounds.Y, 2);
        Assert.Equal(28, bounds.Width, 2);
        Assert.Equal(20, bounds.Height, 2);
    }

    [Fact]
    public void Data_UnknownIconThrows() =>
        Assert.Throws<KeyNotFoundException>(() => FluentIcons.Data("nope_regular", 16));
}
