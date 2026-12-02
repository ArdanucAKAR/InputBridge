using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using Xunit;

namespace InputBridge.Windows.Tests;

public class BatteryIconRendererTests
{
    [Theory]
    [InlineData(DeviceKind.Keyboard, 16)]
    [InlineData(DeviceKind.Mouse, 16)]
    [InlineData(DeviceKind.Headset, 16)]
    [InlineData(DeviceKind.Other, 16)]
    [InlineData(DeviceKind.Trackpad, 16)]
    [InlineData(DeviceKind.Trackpad, 20)]
    [InlineData(DeviceKind.Keyboard, 32)]
    public void Draw_GlyphUsesMostOfTheIcon(DeviceKind kind, int size)
    {
        using var bitmap = BatteryIconRenderer.Draw(IconTone.Normal, kind, darkTaskbar: true, size);
        var ink = InkBounds(bitmap);

        // Fluent icons leave one or two pixels of padding around the symbol.
        Assert.True(Math.Max(ink.Width, ink.Height) >= size * 0.7f, $"glyph is only {ink.Width}x{ink.Height} in a {size} px icon");
    }

    [Fact]
    public void IconName_IsTheFluentIconForTheKind()
    {
        Assert.Equal("keyboard_filled", BatteryIconRenderer.IconName(DeviceKind.Keyboard));
        Assert.Equal("mouse_filled", BatteryIconRenderer.IconName(DeviceKind.Mouse));
        Assert.Equal("headphones_filled", BatteryIconRenderer.IconName(DeviceKind.Headset));
        Assert.Equal("hand_point_filled", BatteryIconRenderer.IconName(DeviceKind.Trackpad));
        Assert.Equal("battery_10_regular", BatteryIconRenderer.IconName(DeviceKind.Other));
    }

    [Fact]
    public void Draw_StraightEdgesLandOnWholePixels()
    {
        // keyboard_16_filled runs from y 3 to 13 between rounded corners: drawn 1:1 its top and bottom rows are fully
        // covered and the rows outside are empty, the way the system's own tray icons look.
        using var bitmap = BatteryIconRenderer.Draw(IconTone.Normal, DeviceKind.Keyboard, darkTaskbar: true, 16);
        for (var x = 3; x < 13; x++)
        {
            Assert.Equal(0, bitmap.GetPixel(x, 2).A);
            Assert.Equal(255, bitmap.GetPixel(x, 3).A);
            Assert.Equal(255, bitmap.GetPixel(x, 12).A);
            Assert.Equal(0, bitmap.GetPixel(x, 13).A);
        }
    }

    [Theory]
    [InlineData(DeviceKind.Keyboard)]
    [InlineData(DeviceKind.Mouse)]
    [InlineData(DeviceKind.Headset)]
    [InlineData(DeviceKind.Trackpad)]
    [InlineData(DeviceKind.Other)]
    public void Draw_LeavesNoFaintFringeOrNearlySolidPixels(DeviceKind kind)
    {
        // A screenshot of the 16 px keyboard showed ~10 % halos around its keys next to the crisp system icons.
        foreach (var tone in new[] { IconTone.Normal, IconTone.Low, IconTone.Charging })
        foreach (var dark in new[] { true, false })
        {
            using var bitmap = BatteryIconRenderer.Draw(tone, kind, dark, 16);
            Assert.False(
                HasPixel(bitmap, c => c.A is > 0 and <= BatteryIconRenderer.FringeAlpha
                    || c.A is >= BatteryIconRenderer.SolidAlpha and < 255),
                $"{kind} {tone} dark={dark} has soft pixels left");
        }
    }

    [Fact]
    public void Draw_DarkTaskbarIsWhite_LightTaskbarIsBlack()
    {
        using var dark = BatteryIconRenderer.Draw(IconTone.Normal, DeviceKind.Mouse, darkTaskbar: true, 16);
        using var light = BatteryIconRenderer.Draw(IconTone.Normal, DeviceKind.Mouse, darkTaskbar: false, 16);

        Assert.True(HasPixel(dark, c => c.A > 200 && c.R > 200 && c.G > 200 && c.B > 200));
        Assert.True(HasPixel(light, c => c.A > 200 && c.R < 60 && c.G < 60 && c.B < 60));
    }

    [Fact]
    public void Draw_LowIsRed()
    {
        using var bitmap = BatteryIconRenderer.Draw(IconTone.Low, DeviceKind.Mouse, darkTaskbar: true, 16);
        Assert.True(HasPixel(bitmap, c => c.R > 200 && c.G < 80 && c.A > 128));
    }

    [Fact]
    public void Draw_LowGlyphIsRedToo()
    {
        using var bitmap = BatteryIconRenderer.Draw(IconTone.Low, DeviceKind.Keyboard, darkTaskbar: true, 16);
        var glyph = BatteryIconLayout.Compute(16, charging: false).Glyph;
        Assert.True(HasPixel(bitmap, glyph, c => c.R > 200 && c.G < 80 && c.A > 128));
        Assert.False(HasPixel(bitmap, glyph, c => c.A > 128 && c.G > 200));
    }

    [Fact]
    public void Draw_ChargingHasInkInBoltBox()
    {
        using var bitmap = BatteryIconRenderer.Draw(IconTone.Charging, DeviceKind.Keyboard, darkTaskbar: true, 16);
        var bolt = BatteryIconLayout.Compute(16, charging: true).Bolt!.Value;

        Assert.True(HasInk(bitmap, bolt), "no bolt ink");
        Assert.True(HasInk(bitmap, new RectangleF(0, 0, 16, bolt.Top)), "no glyph ink above the bolt");
    }

    [Theory]
    [InlineData(DeviceKind.Headset, false, true, 0x20)]
    [InlineData(DeviceKind.Keyboard, false, true, 0x20)]
    [InlineData(DeviceKind.Mouse, true, true, 0x20)]
    [InlineData(DeviceKind.Trackpad, false, false, 0xF3)]
    public void Render_TrayIconDrawsLikeTheBitmap(DeviceKind kind, bool charging, bool dark, int background)
    {
        // What the shell gets must blend like Draw's bitmap: the curved edges are partly transparent.
        var reading = new BatteryReading("test", "Test", kind, [new BatteryComponent(ComponentRole.Main, 80, charging)], DateTimeOffset.Now);
        using var expected = BatteryIconRenderer.Draw(BatteryIconVisual.Tone(reading), kind, dark, 16);
        using var icon = BatteryIconRenderer.Render(reading, dark, 16);

        Assert.Equal(new Size(16, 16), icon.Size);
        AlphaIconTests.AssertDrawsLike(expected, icon, background);
    }

    [Fact]
    public void Draw_WritesPreviewPngs()
    {
        var folder = Path.Combine(Path.GetTempPath(), "InputBridge-icon-preview");
        Directory.CreateDirectory(folder);
        const int Zoom = 8;

        var kinds = new[] { DeviceKind.Keyboard, DeviceKind.Mouse, DeviceKind.Headset, DeviceKind.Trackpad, DeviceKind.Other };
        var tones = new[] { IconTone.Normal, IconTone.Low, IconTone.Charging };
        var sizes = new[] { 16, 20, 24, 32 };
        var written = new List<string>();

        foreach (var dark in new[] { true, false })
        {
            var background = dark ? Color.FromArgb(0x20, 0x20, 0x20) : Color.FromArgb(0xF3, 0xF3, 0xF3);
            var theme = dark ? "dark" : "light";
            foreach (var size in sizes)
            {
                // One contact sheet per size and theme: rows are kinds, columns are tones.
                var cell = size * Zoom + Zoom * 2;
                using var sheet = new Bitmap(cell * tones.Length, cell * kinds.Length, PixelFormat.Format32bppArgb);
                using var sheetGraphics = Graphics.FromImage(sheet);
                sheetGraphics.Clear(background);
                sheetGraphics.InterpolationMode = InterpolationMode.NearestNeighbor;
                sheetGraphics.PixelOffsetMode = PixelOffsetMode.Half;

                for (var row = 0; row < kinds.Length; row++)
                for (var column = 0; column < tones.Length; column++)
                {
                    var tone = tones[column];
                    using var icon = BatteryIconRenderer.Draw(tone, kinds[row], dark, size);
                    using var zoomed = new Bitmap(size * Zoom, size * Zoom, PixelFormat.Format32bppArgb);
                    using (var g = Graphics.FromImage(zoomed))
                    {
                        g.Clear(background);
                        g.InterpolationMode = InterpolationMode.NearestNeighbor;
                        g.PixelOffsetMode = PixelOffsetMode.Half;
                        g.DrawImage(icon, new Rectangle(0, 0, size * Zoom, size * Zoom));
                    }

                    var file = Path.Combine(folder, $"{kinds[row]}-{tone}-{size}-{theme}.png".ToLowerInvariant());
                    zoomed.Save(file, ImageFormat.Png);
                    written.Add(file);
                    sheetGraphics.DrawImage(zoomed, column * cell + Zoom, row * cell + Zoom);
                }

                var sheetFile = Path.Combine(folder, $"sheet-{size}-{theme}.png");
                sheet.Save(sheetFile, ImageFormat.Png);
                written.Add(sheetFile);
            }
        }

        Assert.All(written, file => Assert.True(File.Exists(file), file));
    }

    private static bool HasInk(Bitmap bitmap, RectangleF box) => HasPixel(bitmap, box, c => c.A > 128);

    /// <summary>The smallest rectangle holding every pixel with A > 128.</summary>
    private static Rectangle InkBounds(Bitmap bitmap)
    {
        int left = bitmap.Width, top = bitmap.Height, right = -1, bottom = -1;
        for (var y = 0; y < bitmap.Height; y++)
        for (var x = 0; x < bitmap.Width; x++)
        {
            if (bitmap.GetPixel(x, y).A <= 128) continue;
            left = Math.Min(left, x); top = Math.Min(top, y);
            right = Math.Max(right, x); bottom = Math.Max(bottom, y);
        }
        return right < 0 ? Rectangle.Empty : Rectangle.FromLTRB(left, top, right + 1, bottom + 1);
    }

    private static bool HasPixel(Bitmap bitmap, Func<Color, bool> match) =>
        HasPixel(bitmap, new RectangleF(0, 0, bitmap.Width, bitmap.Height), match);

    /// <summary>Whether a pixel whose centre lies inside <paramref name="box"/> matches.</summary>
    private static bool HasPixel(Bitmap bitmap, RectangleF box, Func<Color, bool> match)
    {
        for (var y = 0; y < bitmap.Height; y++)
        for (var x = 0; x < bitmap.Width; x++)
        {
            if (!box.Contains(x + 0.5f, y + 0.5f)) continue;
            if (match(bitmap.GetPixel(x, y))) return true;
        }
        return false;
    }
}
