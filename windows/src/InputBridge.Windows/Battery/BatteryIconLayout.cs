using System.Drawing;

namespace InputBridge.Windows;

/// <summary>Where a tray icon draws its parts, in pixels: the device glyph and, while charging, the bolt.</summary>
public readonly record struct IconBoxes(RectangleF Glyph, RectangleF? Bolt);

/// <summary>
/// The device glyph fills the square tray icon. The percentage is only in the tooltip: digits small enough to share a
/// 16 px icon with a readable glyph are not readable themselves. While charging, a bolt takes the bottom-right quarter
/// and is cut out of the glyph. Every box is snapped to whole pixels so 1 px strokes stay crisp at 16 px.
/// </summary>
public static class BatteryIconLayout
{
    /// <summary>Side of the bolt's corner box, as a share of the icon.</summary>
    private const float BoltRatio = 0.5f;

    public static IconBoxes Compute(int size, bool charging)
    {
        var glyph = new RectangleF(0, 0, size, size);
        if (!charging) return new IconBoxes(glyph, null);

        // 16 px: 8. 20: 10. 24: 12. 32: 16.
        var bolt = MathF.Round(size * BoltRatio);
        return new IconBoxes(glyph, new RectangleF(size - bolt, size - bolt, bolt, bolt));
    }
}
