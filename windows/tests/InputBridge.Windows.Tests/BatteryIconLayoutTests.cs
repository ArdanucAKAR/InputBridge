using System.Drawing;
using Xunit;

namespace InputBridge.Windows.Tests;

public class BatteryIconLayoutTests
{
    public static TheoryData<int, bool> Sizes => new()
    {
        { 16, false }, { 16, true }, { 20, false }, { 24, true }, { 32, false }, { 32, true }
    };

    [Theory, MemberData(nameof(Sizes))]
    public void Boxes_StayInsideIcon(int size, bool charging)
    {
        var b = BatteryIconLayout.Compute(size, charging);
        AssertInside(b.Glyph, size);
        if (b.Bolt is { } bolt) AssertInside(bolt, size);
    }

    [Theory, MemberData(nameof(Sizes))]
    public void Glyph_FillsTheIcon(int size, bool charging) =>
        Assert.Equal(new RectangleF(0, 0, size, size), BatteryIconLayout.Compute(size, charging).Glyph);

    [Theory, MemberData(nameof(Sizes))]
    public void Boxes_AreSnappedToWholePixels(int size, bool charging)
    {
        var b = BatteryIconLayout.Compute(size, charging);
        AssertWholePixels(b.Glyph);
        if (b.Bolt is { } bolt) AssertWholePixels(bolt);
    }

    [Fact]
    public void Bolt_OnlyWhenCharging_InTheBottomRightQuarter()
    {
        Assert.Null(BatteryIconLayout.Compute(16, false).Bolt);
        Assert.Equal(new RectangleF(8, 8, 8, 8), BatteryIconLayout.Compute(16, true).Bolt);
        Assert.Equal(new RectangleF(12, 12, 12, 12), BatteryIconLayout.Compute(24, true).Bolt);
    }

    private static void AssertInside(RectangleF box, int size)
    {
        Assert.True(box.Left >= 0 && box.Top >= 0, $"{box} starts outside the icon");
        Assert.True(box.Right <= size && box.Bottom <= size, $"{box} ends outside the {size} px icon");
        Assert.True(box.Width > 0 && box.Height > 0, $"{box} is empty");
    }

    private static void AssertWholePixels(RectangleF box)
    {
        foreach (var v in new[] { box.X, box.Y, box.Width, box.Height })
            Assert.Equal(MathF.Round(v), v);
    }
}
