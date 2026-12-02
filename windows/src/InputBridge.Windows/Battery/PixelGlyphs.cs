using System.Drawing;

namespace InputBridge.Windows;

/// <summary>
/// Hand-drawn glyphs for 16 px tray icons (100 % scaling), one '#' per opaque pixel. Antialiased 1 px curves, such as
/// the mouse's capsule and the headset's band, come out as grey smears at that size and read as blurry, so these are
/// built from whole pixels. Larger icons have thicker strokes and more room, and keep the vector glyphs.
/// </summary>
public static class PixelGlyphs
{
    public const int Size = 16;

    public static readonly string[] Keyboard =
    [
        ".#############.",
        "#.............#",
        "#.#.#.#.#.#.#.#",
        "#.............#",
        "#.#.#.#.#.#.#.#",
        "#.............#",
        "#...#######...#",
        "#.............#",
        ".#############.",
    ];

    public static readonly string[] Mouse =
    [
        "..#####..",
        ".#..#..#.",
        "#...#...#",
        "#...#...#",
        "#...#...#",
        "#########",
        "#.......#",
        "#.......#",
        "#.......#",
        "#.......#",
        "#.......#",
        "#.......#",
        ".#.....#.",
        "..#####..",
    ];

    public static readonly string[] Headset =
    [
        "....######....",
        "..##......##..",
        ".#..........#.",
        ".#..........#.",
        "#............#",
        "#............#",
        "#............#",
        "###........###",
        "###........###",
        "###........###",
        "###........###",
        "###........###",
        "###........###",
    ];

    /// <summary>Trackpads and other devices.</summary>
    public static readonly string[] Battery =
    [
        "##############.",
        "#............#.",
        "#............##",
        "#............##",
        "#............##",
        "#............##",
        "#............#.",
        "##############.",
    ];

    public static readonly string[] Bolt =
    [
        "...##",
        "..##.",
        ".##..",
        "#####",
        "..##.",
        ".##..",
        "##...",
    ];

    /// <summary>The hand-drawn glyph for <paramref name="kind"/>, or null when the icon is not 16 px.</summary>
    public static string[]? Glyph(DeviceKind kind, int size) => size != Size ? null : kind switch
    {
        DeviceKind.Keyboard => Keyboard,
        DeviceKind.Mouse => Mouse,
        DeviceKind.Headset => Headset,
        _ => Battery
    };

    /// <summary>Sets every '#' of <paramref name="rows"/> to <paramref name="color"/>, centred in <paramref name="box"/>.</summary>
    public static void Paint(Bitmap bitmap, string[] rows, RectangleF box, Color color)
    {
        var (left, top) = Origin(rows, box);
        for (var y = 0; y < rows.Length; y++)
        for (var x = 0; x < rows[y].Length; x++)
        {
            if (rows[y][x] == '#') bitmap.SetPixel(left + x, top + y, color);
        }
    }

    /// <summary>
    /// Like <see cref="Paint"/>, after clearing every pixel next to the glyph (diagonals too), so it stands apart from
    /// whatever was painted under it.
    /// </summary>
    public static void PaintCutOut(Bitmap bitmap, string[] rows, RectangleF box, Color color)
    {
        var (left, top) = Origin(rows, box);
        var hadNeighbour = new bool[bitmap.Width, bitmap.Height];
        for (var y = 0; y < bitmap.Height; y++)
        for (var x = 0; x < bitmap.Width; x++)
        {
            hadNeighbour[x, y] = OpaqueNeighbours(bitmap, x, y) > 0;
        }

        for (var y = 0; y < rows.Length; y++)
        for (var x = 0; x < rows[y].Length; x++)
        {
            if (rows[y][x] != '#') continue;
            for (var dy = -1; dy <= 1; dy++)
            for (var dx = -1; dx <= 1; dx++)
            {
                int px = left + x + dx, py = top + y + dy;
                if (px >= 0 && py >= 0 && px < bitmap.Width && py < bitmap.Height) bitmap.SetPixel(px, py, Color.Transparent);
            }
        }

        // The cut can leave a lone pixel of the glyph beside it (the headset's right cup). Drop the pixels it cut off
        // from the rest, but not the ones that stand alone by design, such as the keyboard's keys.
        for (var y = 0; y < bitmap.Height; y++)
        for (var x = 0; x < bitmap.Width; x++)
        {
            if (hadNeighbour[x, y] && Opaque(bitmap, x, y) && OpaqueNeighbours(bitmap, x, y) == 0)
            {
                bitmap.SetPixel(x, y, Color.Transparent);
            }
        }
        Paint(bitmap, rows, box, color);
    }

    /// <summary>How many of the four pixels beside (x, y) are opaque.</summary>
    private static int OpaqueNeighbours(Bitmap bitmap, int x, int y) =>
        (Opaque(bitmap, x - 1, y) ? 1 : 0) + (Opaque(bitmap, x + 1, y) ? 1 : 0)
        + (Opaque(bitmap, x, y - 1) ? 1 : 0) + (Opaque(bitmap, x, y + 1) ? 1 : 0);

    private static bool Opaque(Bitmap bitmap, int x, int y) =>
        x >= 0 && y >= 0 && x < bitmap.Width && y < bitmap.Height && bitmap.GetPixel(x, y).A > 0;

    private static (int Left, int Top) Origin(string[] rows, RectangleF box) =>
        ((int)box.Left + ((int)box.Width - rows[0].Length) / 2, (int)box.Top + ((int)box.Height - rows.Length) / 2);
}
