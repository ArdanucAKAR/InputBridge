using Xunit;

namespace InputBridge.Windows.Tests;

public class PixelGlyphsTests
{
    public static TheoryData<string, string[]> Glyphs => new()
    {
        { "keyboard", PixelGlyphs.Keyboard }, { "mouse", PixelGlyphs.Mouse }, { "headset", PixelGlyphs.Headset },
        { "battery", PixelGlyphs.Battery }, { "bolt", PixelGlyphs.Bolt }
    };

    [Theory, MemberData(nameof(Glyphs))]
    public void Glyph_IsARectangleOfPixelsThatFitsTheIcon(string name, string[] rows)
    {
        Assert.InRange(rows.Length, 1, PixelGlyphs.Size);
        Assert.All(rows, row => Assert.Equal(rows[0].Length, row.Length));
        Assert.InRange(rows[0].Length, 1, PixelGlyphs.Size);
        Assert.All(rows, row => Assert.Matches("^[#.]+$", row));
        Assert.Contains(rows, row => row.Contains('#'));
        _ = name;
    }

    [Theory]
    [InlineData("keyboard")]
    [InlineData("mouse")]
    [InlineData("headset")]
    public void Glyph_IsMirrorSymmetric(string name)
    {
        var rows = name switch { "keyboard" => PixelGlyphs.Keyboard, "mouse" => PixelGlyphs.Mouse, _ => PixelGlyphs.Headset };
        Assert.All(rows, row => Assert.Equal(row, new string(row.Reverse().ToArray())));
    }

    [Fact]
    public void OnlySixteenPixelIconsUseThem()
    {
        Assert.Same(PixelGlyphs.Mouse, PixelGlyphs.Glyph(DeviceKind.Mouse, 16));
        Assert.Same(PixelGlyphs.Battery, PixelGlyphs.Glyph(DeviceKind.Trackpad, 16));
        Assert.Null(PixelGlyphs.Glyph(DeviceKind.Mouse, 20));
    }
}
