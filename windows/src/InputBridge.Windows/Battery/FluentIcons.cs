using System.Drawing;
using System.Drawing.Drawing2D;

namespace InputBridge.Windows;

/// <summary>
/// Path data of the tray icons, copied from Fluent UI System Icons (https://github.com/microsoft/fluentui-system-icons,
/// npm @fluentui/svg-icons 1.1.347, MIT licence, Copyright (c) 2020 Microsoft Corporation; see THIRD-PARTY-NOTICES.md).
/// Each icon is drawn separately for each size so its strokes sit on whole pixels there. Fluent has no plain mouse;
/// <c>mouse_filled</c> is drawn for InputBridge after the mouse in <c>keyboard_mouse</c>: a solid body with the button
/// seam cut out.
/// </summary>
public static class FluentIcons
{
    private static readonly Dictionary<string, Dictionary<int, string>> Icons = new()
    {
        ["keyboard_filled"] = new()
        {
            [16] = "M2.75 3C1.78 3 1 3.78 1 4.75v6.5c0 .97.78 1.75 1.75 1.75h10.5c.97 0 1.75-.78 1.75-1.75v-6.5C15 3.78 14.22 3 13.25 3zM3 10.5c0-.28.22-.5.5-.5h9a.5.5 0 0 1 0 1h-9a.5.5 0 0 1-.5-.5M3.25 7a.75.75 0 1 1 0-1.5.75.75 0 0 1 0 1.5M10 6.25a.75.75 0 1 1-1.5 0 .75.75 0 0 1 1.5 0M6.25 7a.75.75 0 1 1 0-1.5.75.75 0 0 1 0 1.5M13 6.25a.75.75 0 1 1-1.5 0 .75.75 0 0 1 1.5 0M5.25 9a.75.75 0 1 1 0-1.5.75.75 0 0 1 0 1.5M9 8.25a.75.75 0 1 1-1.5 0 .75.75 0 0 1 1.5 0m2.25.75a.75.75 0 1 1 0-1.5.75.75 0 0 1 0 1.5",
            [20] = "M3.5 4C2.67 4 2 4.67 2 5.5v8c0 .83.67 1.5 1.5 1.5h13c.83 0 1.5-.67 1.5-1.5v-8c0-.83-.67-1.5-1.5-1.5zm2.75 3.25a.75.75 0 1 1-1.5 0 .75.75 0 0 1 1.5 0m6 0a.75.75 0 1 1-1.5 0 .75.75 0 0 1 1.5 0M5 12.5c0-.28.22-.5.5-.5h9a.5.5 0 0 1 0 1h-9a.5.5 0 0 1-.5-.5M14.5 8a.75.75 0 1 1 0-1.5.75.75 0 0 1 0 1.5M7 10.5A.75.75 0 1 1 7 9a.75.75 0 0 1 0 1.5m3.75-.75a.75.75 0 1 1-1.5 0 .75.75 0 0 1 1.5 0m2.26.75A.75.75 0 1 1 13 9a.75.75 0 0 1 0 1.5M9.25 7.25a.75.75 0 1 1-1.5 0 .75.75 0 0 1 1.5 0",
            [24] = "M19.75 5C20.99 5 22 6 22 7.25v9.5C22 18 20.99 19 19.75 19H4.25C3.01 19 2 18 2 16.75v-9.5C2 6.01 3 5 4.25 5zm-2.5 9.5H6.65a.75.75 0 0 0 0 1.5h10.7a.75.75 0 0 0 0-1.5zM16.5 11a1 1 0 1 0 0 2 1 1 0 0 0 0-2m-3 0a1 1 0 1 0 0 2 1 1 0 0 0 0-2m-3 0a1 1 0 1 0 0 2 1 1 0 0 0 0-2m-3 0a1 1 0 1 0 0 2 1 1 0 0 0 0-2M6 8a1 1 0 1 0 0 2 1 1 0 0 0 0-2m3 0a1 1 0 1 0 0 2 1 1 0 0 0 0-2m3 0a1 1 0 1 0 0 2 1 1 0 0 0 0-2m3 0a1 1 0 1 0 0 2 1 1 0 0 0 0-2m3 0a1 1 0 1 0 0 2 1 1 0 0 0 0-2",
        },
        ["mouse_filled"] = new()
        {
            [16] = "M6 2H11A2 2 0 0 1 13 4V9.5A4.5 4.5 0 0 1 4 9.5V4A2 2 0 0 1 6 2ZM8 3V5.5A0.5 0.5 0 0 0 9 5.5V3Z",
            [20] = "M7.5 3H13.5A2.5 2.5 0 0 1 16 5.5V11.5A5.5 5.5 0 0 1 5 11.5V5.5A2.5 2.5 0 0 1 7.5 3ZM10 4V7A0.5 0.5 0 0 0 11 7V4Z",
            [24] = "M9 3H15A3 3 0 0 1 18 6V15A6 6 0 0 1 6 15V6A3 3 0 0 1 9 3ZM11 4.5V8A1 1 0 0 0 13 8V4.5Z",
            [32] = "M12 4H20A4 4 0 0 1 24 8V20A8 8 0 0 1 8 20V8A4 4 0 0 1 12 4ZM15 6V11A1 1 0 0 0 17 11V6Z",
        },
        ["headphones_filled"] = new()
        {
            [16] = "M8 1a7 7 0 0 1 7 7v4.5a2.5 2.5 0 0 1-2.5 2.5h-2a.5.5 0 0 1-.5-.5v-5c0-.28.22-.5.5-.5H14V8A6 6 0 0 0 2 8v1h3.5c.28 0 .5.22.5.5v5a.5.5 0 0 1-.5.5h-2a2.5 2.5 0 0 1-2.49-2.24L1 12.5V8a7 7 0 0 1 7-7",
            [20] = "M3 10a7 7 0 0 1 14 0v1h-3.5a.5.5 0 0 0-.5.5v6c0 .28.22.5.5.5H16a2 2 0 0 0 2-2v-6a8 8 0 1 0-16 0v6c0 1.1.9 2 2 2h2.5a.5.5 0 0 0 .5-.5v-6a.5.5 0 0 0-.5-.5H3z",
            [24] = "M12 2a10 10 0 0 1 10 10v7a3 3 0 0 1-3 3h-3a1 1 0 0 1-1-1v-6a1 1 0 0 1 1-1h4.5v-2a8.5 8.5 0 0 0-17 0v2H8a1 1 0 0 1 1 1v6a1 1 0 0 1-1 1H5a3 3 0 0 1-3-3v-7A10 10 0 0 1 12 2",
            [32] = "M15.5 4A11.5 11.5 0 0 0 4 15.5V18h7a1 1 0 0 1 1 1v10a1 1 0 0 1-1 1H6.5A4.5 4.5 0 0 1 2 25.5v-10a13.5 13.5 0 0 1 27 0v10a4.5 4.5 0 0 1-4.5 4.5H20a1 1 0 0 1-1-1V19a1 1 0 0 1 1-1h7v-2.5A11.5 11.5 0 0 0 15.5 4",
        },
        ["hand_point_filled"] = new()
        {
            [16] = "M8 1a2 2 0 0 0-2 2v4.2l-.63-.27A3.5 3.5 0 0 0 1.2 7.97a.88.88 0 0 0 .34 1.35c2 .88 3.2 1.6 3.98 2.27a5 5 0 0 1 1.44 1.91 2.5 2.5 0 0 0 2.6 1.47l2.07-.28a2.5 2.5 0 0 0 2.1-1.87l.68-2.73c.5-2-.83-4-2.86-4.3L10 5.54V3a2 2 0 0 0-2-2",
            [20] = "M10 2a2 2 0 0 0-2 2v5.67l-1.31-.69a3.53 3.53 0 0 0-4.53 1.1.88.88 0 0 0 .37 1.32c4.33 1.87 5.95 3.58 6.67 4.9.54 1 1.61 1.85 2.9 1.67l2.87-.4a2.5 2.5 0 0 0 2.08-1.86l.82-3.25a4 4 0 0 0-3.29-4.94L12 7.14V4a2 2 0 0 0-2-2",
            [24] = "M11.5 2A2.5 2.5 0 0 0 9 4.5v6.41l-1.5-.57a4.34 4.34 0 0 0-5.38 2c-.3.55-.03 1.22.51 1.46 5.67 2.45 7.46 4.67 8.2 6.28.52 1.16 1.72 2.1 3.17 1.89l3.45-.54a2.8 2.8 0 0 0 2.25-2.05l1.15-4.63a4.75 4.75 0 0 0-3.87-5.84L14 8.44V4.5A2.5 2.5 0 0 0 11.5 2",
            [32] = "M12 5.5a3.5 3.5 0 0 1 7 0v5.54l4.06.63a7 7 0 0 1 5.73 8.63l-1.51 5.96A4 4 0 0 1 24 29.24l-4.73.71c-2.09.32-3.83-1.05-4.65-2.69-1.13-2.27-3.83-5.33-11.7-8.72a1.5 1.5 0 0 1-.65-2.23 6.9 6.9 0 0 1 8.36-2.4l1.37.58z",
        },
        ["battery_10_regular"] = new()
        {
            [16] = "M4 6h7.5v4H4zm9.5.5h.5c.28 0 .5.22.5.5v2a.5.5 0 0 1-.5.5h-.5v.5a2 2 0 0 1-2 2H4a2 2 0 0 1-2-2V6c0-1.1.9-2 2-2h7.5a2 2 0 0 1 2 2zm-2 4.5a1 1 0 0 0 1-1V6a1 1 0 0 0-1-1H4a1 1 0 0 0-1 1v4a1 1 0 0 0 1 1z",
            [20] = "M16 5a3 3 0 0 1 3 3 1 1 0 0 1 1 1v2a1 1 0 0 1-1 1 3 3 0 0 1-3 3H3a3 3 0 0 1-3-3V8a3 3 0 0 1 3-3zM3 6a2 2 0 0 0-2 2v4c0 1.1.9 2 2 2h13a2 2 0 0 0 2-2V8a2 2 0 0 0-2-2zm13 1a1 1 0 0 1 1 1v4a1 1 0 0 1-1 1H3a1 1 0 0 1-1-1V8a1 1 0 0 1 1-1z",
            [24] = "M17 6a3 3 0 0 1 3 3v1h1a1 1 0 0 1 1 1v2a1 1 0 0 1-1 1h-1v1a3 3 0 0 1-3 3H5a3 3 0 0 1-3-3V9a3 3 0 0 1 3-3zm0 1.5H5c-.78 0-1.42.6-1.5 1.36V15c0 .78.6 1.42 1.36 1.5H17c.78 0 1.42-.6 1.5-1.36V9c0-.78-.6-1.42-1.36-1.5zM6 9h10a1 1 0 0 1 1 .88V14a1 1 0 0 1-.88 1H6a1 1 0 0 1-1-.88V10a1 1 0 0 1 .88-1zh10z",
            [32] = "M7 12a1 1 0 0 0-1 1v6a1 1 0 0 0 1 1h16a1 1 0 0 0 1-1v-6a1 1 0 0 0-1-1zm-5 .5A4.5 4.5 0 0 1 6.5 8h17a4.5 4.5 0 0 1 4.5 4.5v.5h.5c.83 0 1.5.67 1.5 1.5v3c0 .83-.67 1.5-1.5 1.5H28v.5a4.5 4.5 0 0 1-4.5 4.5h-17A4.5 4.5 0 0 1 2 19.5zM6.5 10A2.5 2.5 0 0 0 4 12.5v7A2.5 2.5 0 0 0 6.5 22h17a2.5 2.5 0 0 0 2.5-2.5v-7a2.5 2.5 0 0 0-2.5-2.5z",
        },
        ["flash_filled"] = new()
        {
            [12] = "M8 1a.5.5 0 0 1 .47.66L7.7 4H9.5a.5.5 0 0 1 .38.82l-4.8 5.75a1.18 1.18 0 0 1-2.03-1.1L3.82 7H2.5a.5.5 0 0 1-.48-.64l1.5-5 .03-.08A.5.5 0 0 1 4 1z",
            [16] = "M5.87 1a1 1 0 0 0-.96.71L3.03 8.04c-.14.48.22.96.72.96h1.58l-1.28 4.39c-.38 1.31 1.33 2.2 2.18 1.13l6.6-8.3A.75.75 0 0 0 12.26 5h-2.03l1-2.65A1 1 0 0 0 10.27 1z",
            [20] = "M7.21 2c-.47 0-.89.31-1.02.77l-2.25 7.87c-.2.68.32 1.36 1.02 1.36h1.27l-1.17 4.68c-.26 1.05 1.04 1.78 1.8 1l8.67-8.86c.65-.68.19-1.82-.76-1.82H12.2l1.26-3.6c.23-.69-.28-1.4-1-1.4z",
            [24] = "M7.43 2.83C7.6 2.33 8.07 2 8.6 2h6.46c.85 0 1.45.84 1.18 1.65L14.8 8h3.96c1.1 0 1.67 1.33.9 2.12L8.59 21.54c-1.06 1.08-2.88.1-2.55-1.38l1.27-5.66-1.56-.01c-1.21 0-2.05-1.2-1.65-2.34z",
            [32] = "M12 2a2 2 0 0 0-1.9 1.37l-4 12A2 2 0 0 0 8 18h2.42l-2.3 8.82c-.66 2.6 2.65 4.29 4.35 2.23l13.07-15.77A2 2 0 0 0 24 10h-3.11l1.98-5.3A2 2 0 0 0 21 2z",
        },
    };

    public static IEnumerable<string> Names => Icons.Keys;

    /// <summary>The sizes <paramref name="name"/> is drawn for, smallest first.</summary>
    public static IReadOnlyList<int> Sizes(string name) => [.. Icons[name].Keys.Order()];

    public static string Data(string name, int size) => Icons[name][size];

    /// <summary>
    /// Which drawn size to use for a <paramref name="size"/> px icon: the same size; else one that scales up by a whole
    /// number (strokes stay on whole pixels); else one twice as large (halved); else the next larger one, scaled down.
    /// </summary>
    public static int Design(string name, int size)
    {
        var sizes = Sizes(name);
        if (sizes.Contains(size)) return size;
        var multiple = sizes.LastOrDefault(s => size % s == 0);
        if (multiple > 0) return multiple;
        if (sizes.Contains(size * 2)) return size * 2;
        var larger = sizes.FirstOrDefault(s => s > size);
        return larger > 0 ? larger : sizes[^1];
    }

    /// <summary><paramref name="name"/> scaled into <paramref name="box"/>, ready to fill (non-zero winding, as in SVG).</summary>
    public static GraphicsPath Path(string name, RectangleF box)
    {
        var design = Design(name, (int)MathF.Round(box.Height));
        var scale = box.Height / design;
        var path = new GraphicsPath(FillMode.Winding);
        foreach (var figure in SvgPath.Parse(Data(name, design)))
        {
            var points = Array.ConvertAll(figure.Points, p => new PointF(box.X + p.X * scale, box.Y + p.Y * scale));
            path.StartFigure();
            path.AddBeziers(points);
            if (figure.Closed) path.CloseFigure();
        }
        return path;
    }
}
