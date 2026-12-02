using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace InputBridge.Windows;

/// <summary>
/// Draws a device's battery tray icon (GDI+): what the device is, red when low, with a bolt while charging. The symbols
/// are filled Fluent UI System Icons (see <see cref="FluentIcons"/>), Windows 11's own icon design: solid shapes
/// stay legible at 16 px where 1 px outlines do not.
/// </summary>
public static class BatteryIconRenderer
{
    private static readonly Color LowColor = Color.FromArgb(0xE8, 0x11, 0x23);

    public const string BoltIcon = "flash_filled";

    public static string IconName(DeviceKind kind) => kind switch
    {
        DeviceKind.Keyboard => "keyboard_filled",
        DeviceKind.Mouse => "mouse_filled",
        DeviceKind.Headset => "headphones_filled",
        DeviceKind.Trackpad => "hand_point_filled",
        // battery_10_filled is a thick hollow shell that blurs at 16 px; the regular one already reads as a full battery.
        _ => "battery_10_regular"
    };

    public static Icon Render(BatteryReading reading, bool darkTaskbar, int size)
    {
        using var bitmap = Draw(BatteryIconVisual.Tone(reading), reading.Kind, darkTaskbar, size);
        var handle = bitmap.GetHicon();
        try
        {
            using var temporary = Icon.FromHandle(handle);
            return (Icon)temporary.Clone();
        }
        finally
        {
            DestroyIcon(handle);
        }
    }

    /// <summary>
    /// The device symbol across the whole icon (see <see cref="BatteryIconLayout"/>); the percentage is in the tooltip.
    /// White on a dark taskbar, black on a light one; the symbol turns red when low. While charging a bolt sits in the
    /// bottom-right corner.
    /// </summary>
    public static Bitmap Draw(IconTone tone, DeviceKind kind, bool darkTaskbar, int size)
    {
        var plain = darkTaskbar ? Color.White : Color.Black;
        var color = tone == IconTone.Low ? LowColor : plain;
        var boxes = BatteryIconLayout.Compute(size, tone == IconTone.Charging);

        var bitmap = new Bitmap(size, size, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(bitmap);
        g.Clear(Color.Transparent);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        // Pixel (0, 0) covers 0..1, as in SVG, so the icons' whole-pixel strokes fill whole pixels. GDI+'s default
        // puts pixel centres on whole coordinates and would smear each edge over two pixels.
        g.PixelOffsetMode = PixelOffsetMode.Half;

        using (var glyph = FluentIcons.Path(IconName(kind), boxes.Glyph))
        using (var brush = new SolidBrush(color))
            g.FillPath(brush, glyph);
        if (boxes.Bolt is { } bolt) DrawBolt(g, bolt, plain);
        g.Flush();
        Sharpen(bitmap);
        return bitmap;
    }

    /// <summary>Alpha at or below this is a faint fringe and is cleared.</summary>
    public const int FringeAlpha = 63;

    /// <summary>Alpha at or above this is a nearly covered pixel and is made opaque.</summary>
    public const int SolidAlpha = 192;

    /// <summary>
    /// Clears the faint fringe antialiasing leaves around small details (the keyboard's keys) and fills the nearly
    /// covered pixels, so at 16 px the symbol is as crisp as the system's own tray icons. Pixels that are well inside a
    /// curve's edge keep their partial alpha.
    /// </summary>
    private static void Sharpen(Bitmap bitmap)
    {
        for (var y = 0; y < bitmap.Height; y++)
        for (var x = 0; x < bitmap.Width; x++)
        {
            var c = bitmap.GetPixel(x, y);
            if (c.A is 0 or 255) continue;
            if (c.A <= FringeAlpha) bitmap.SetPixel(x, y, Color.Transparent);
            else if (c.A >= SolidAlpha) bitmap.SetPixel(x, y, Color.FromArgb(255, c.R, c.G, c.B));
        }
    }

    /// <summary>The bolt in <paramref name="box"/>, cut out of the symbol under it with a transparent margin.</summary>
    private static void DrawBolt(Graphics g, RectangleF box, Color color)
    {
        using var bolt = FluentIcons.Path(BoltIcon, box);
        using (var margin = (GraphicsPath)bolt.Clone())
        using (var pen = new Pen(Color.Black, Math.Max(2f, box.Height / 4f)) { LineJoin = LineJoin.Round })
        using (var clear = new SolidBrush(Color.Transparent))
        {
            margin.Widen(pen);
            var mode = g.CompositingMode;
            g.CompositingMode = CompositingMode.SourceCopy;
            g.FillPath(clear, margin);
            g.FillPath(clear, bolt);
            g.CompositingMode = mode;
        }

        using var brush = new SolidBrush(color);
        g.FillPath(brush, bolt);
    }

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyIcon(IntPtr handle);
}
