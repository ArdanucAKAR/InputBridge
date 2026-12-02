using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Runtime.InteropServices;

namespace InputBridge.Windows;

/// <summary>
/// Draws a device's battery tray icon (GDI+): what the device is, red when low, with a bolt while charging. The symbols
/// come from Windows' own icon font, the one the settings window uses, so they match the rest of the system.
/// </summary>
public static class BatteryIconRenderer
{
    private static readonly Color LowColor = Color.FromArgb(0xE8, 0x11, 0x23);

    /// <summary>Segoe Fluent Icons ships with Windows 11; Windows 10 has the same code points in Segoe MDL2 Assets.</summary>
    private static readonly string[] IconFonts = ["Segoe Fluent Icons", "Segoe MDL2 Assets"];

    public const string KeyboardSymbol = "";  // KeyboardClassic
    public const string MouseSymbol = "";     // Mouse
    public const string HeadsetSymbol = "";   // Headphone
    public const string TrackpadSymbol = "";  // Touchpad
    public const string OtherSymbol = "";     // Battery10
    public const string BoltSymbol = "";      // LightningBolt

    public static string Symbol(DeviceKind kind) => kind switch
    {
        DeviceKind.Keyboard => KeyboardSymbol,
        DeviceKind.Mouse => MouseSymbol,
        DeviceKind.Headset => HeadsetSymbol,
        DeviceKind.Trackpad => TrackpadSymbol,
        _ => OtherSymbol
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
        // Grid fitting uses the font's hinting, which keeps the symbols' strokes on whole pixels at 16 px. ClearType
        // would need an opaque background.
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;

        using var family = IconFamily();
        DrawSymbol(g, family, Symbol(kind), boxes.Glyph, color);
        if (boxes.Bolt is { } bolt) DrawBolt(g, family, bolt, plain);
        g.Flush();
        Sharpen(bitmap);
        return bitmap;
    }

    /// <summary>Alpha at or below this is a faint fringe and is cleared.</summary>
    public const int FringeAlpha = 63;

    /// <summary>Alpha at or above this is a nearly covered pixel and is made opaque.</summary>
    public const int SolidAlpha = 192;

    /// <summary>
    /// Clears the faint fringe the font's antialiasing leaves around small details (the keyboard's keys) and fills the
    /// nearly covered pixels, so at 16 px the symbol is as crisp as the system's own tray icons. Pixels that are well
    /// inside a curve's edge keep their partial alpha.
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

    /// <summary>
    /// The symbol at an em size of the box's height (the icon font is drawn for 16, 20, 24 and 32 px), centred on its
    /// ink and moved to whole pixels so the hinted strokes stay sharp.
    /// </summary>
    private static void DrawSymbol(Graphics g, FontFamily family, string symbol, RectangleF box, Color color)
    {
        using var font = new Font(family, box.Height, FontStyle.Regular, GraphicsUnit.Pixel);
        using var brush = new SolidBrush(color);
        g.DrawString(symbol, font, brush, Origin(family, symbol, box), StringFormat.GenericTypographic);
    }

    /// <summary>The bolt in <paramref name="box"/>, cut out of the symbol under it with a transparent margin.</summary>
    private static void DrawBolt(Graphics g, FontFamily family, RectangleF box, Color color)
    {
        var origin = Origin(family, BoltSymbol, box);
        using (var outline = new GraphicsPath())
        using (var pen = new Pen(Color.Black, Math.Max(2f, box.Height / 4f)) { LineJoin = LineJoin.Round })
        using (var clear = new SolidBrush(Color.Transparent))
        {
            outline.AddString(BoltSymbol, family, (int)FontStyle.Regular, box.Height, origin, StringFormat.GenericTypographic);
            using var margin = (GraphicsPath)outline.Clone();
            margin.Widen(pen);
            var mode = g.CompositingMode;
            g.CompositingMode = CompositingMode.SourceCopy;
            g.FillPath(clear, margin);
            g.FillPath(clear, outline);
            g.CompositingMode = mode;
        }

        DrawSymbol(g, family, BoltSymbol, box, color);
    }

    /// <summary>Where to draw <paramref name="symbol"/> so its ink is centred in <paramref name="box"/>, in whole pixels.</summary>
    private static PointF Origin(FontFamily family, string symbol, RectangleF box)
    {
        using var path = new GraphicsPath();
        path.AddString(symbol, family, (int)FontStyle.Regular, box.Height, PointF.Empty, StringFormat.GenericTypographic);
        var ink = path.GetBounds();
        if (ink.Width <= 0 || ink.Height <= 0) return box.Location;
        return new PointF(
            MathF.Round(box.X + (box.Width - ink.Width) / 2f - ink.X),
            MathF.Round(box.Y + (box.Height - ink.Height) / 2f - ink.Y));
    }

    private static FontFamily IconFamily()
    {
        foreach (var name in IconFonts)
        {
            try { return new FontFamily(name); }
            catch (ArgumentException) { /* not installed; try the next one */ }
        }
        throw new InvalidOperationException("Neither Segoe Fluent Icons nor Segoe MDL2 Assets is installed.");
    }

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyIcon(IntPtr handle);
}
