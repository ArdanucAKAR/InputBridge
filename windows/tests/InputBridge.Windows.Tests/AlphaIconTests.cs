using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using Xunit;

namespace InputBridge.Windows.Tests;

public class AlphaIconTests
{
    public static readonly TheoryData<int> Backgrounds = new() { 0x20, 0xF3 };

    [Theory]
    [MemberData(nameof(Backgrounds))]
    public void FromBitmap_DrawsPartlyTransparentPixelsWithStraightAlpha(int background)
    {
        // Bitmap.GetHicon stores premultiplied colour, which Windows multiplies by alpha again: a white pixel at alpha 191
        // drew as 150 on the 0x202020 taskbar instead of 198, a dark halo around every edge of the tray symbols.
        using var bitmap = new Bitmap(16, 16, PixelFormat.Format32bppArgb);
        var alphas = new[] { 0, 32, 64, 80, 128, 191, 230, 255 };
        for (var i = 0; i < alphas.Length; i++)
        {
            bitmap.SetPixel(i, 0, Color.FromArgb(alphas[i], 255, 255, 255));
            bitmap.SetPixel(i, 1, Color.FromArgb(alphas[i], 0xE8, 0x11, 0x23));
            bitmap.SetPixel(i, 2, Color.FromArgb(alphas[i], 0, 0, 0));
        }

        using var icon = AlphaIcon.FromBitmap(bitmap);

        AssertDrawsLike(bitmap, icon, background);
    }

    [Fact]
    public void FromBitmap_KeepsTheSize()
    {
        using var bitmap = new Bitmap(20, 20, PixelFormat.Format32bppArgb);
        using var icon = AlphaIcon.FromBitmap(bitmap);

        Assert.Equal(new Size(20, 20), icon.Size);
    }

    /// <summary>
    /// Draws <paramref name="icon"/> with DrawIconEx, as the shell does, over an opaque grey and checks every pixel
    /// against <paramref name="expected"/> blended with straight alpha.
    /// </summary>
    internal static void AssertDrawsLike(Bitmap expected, Icon icon, int background)
    {
        var drawn = DrawOver(icon, expected.Width, background);
        for (var y = 0; y < expected.Height; y++)
        for (var x = 0; x < expected.Width; x++)
        {
            var c = expected.GetPixel(x, y);
            var d = Color.FromArgb(drawn[y * expected.Width + x]);
            int Blend(int channel) => (int)Math.Round(background + (channel - background) * c.A / 255.0);
            Assert.True(
                Math.Abs(d.R - Blend(c.R)) <= 1 && Math.Abs(d.G - Blend(c.G)) <= 1 && Math.Abs(d.B - Blend(c.B)) <= 1,
                $"({x},{y}) ARGB {c.A},{c.R},{c.G},{c.B} over {background} drew {d.R},{d.G},{d.B}, expected {Blend(c.R)},{Blend(c.G)},{Blend(c.B)}");
        }
    }

    private static int[] DrawOver(Icon icon, int size, int background)
    {
        var header = new BitmapInfoHeader { Size = 40, Width = size, Height = -size, Planes = 1, BitCount = 32 };
        var dc = CreateCompatibleDC(IntPtr.Zero);
        var dib = CreateDIBSection(dc, ref header, 0, out var bits, IntPtr.Zero, 0);
        var old = SelectObject(dc, dib);
        try
        {
            var pixels = Enumerable.Repeat(Color.FromArgb(255, background, background, background).ToArgb(), size * size).ToArray();
            Marshal.Copy(pixels, 0, bits, pixels.Length);
            Assert.True(DrawIconEx(dc, 0, 0, icon.Handle, size, size, 0, IntPtr.Zero, DI_NORMAL));
            GdiFlush();
            Marshal.Copy(bits, pixels, 0, pixels.Length);
            return pixels;
        }
        finally
        {
            SelectObject(dc, old);
            DeleteObject(dib);
            DeleteDC(dc);
        }
    }

    private const int DI_NORMAL = 3;

    [StructLayout(LayoutKind.Sequential)]
    private struct BitmapInfoHeader
    {
        public int Size, Width, Height;
        public short Planes, BitCount;
        public int Compression, SizeImage, XPelsPerMeter, YPelsPerMeter, ClrUsed, ClrImportant;
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DrawIconEx(IntPtr dc, int x, int y, IntPtr icon, int cx, int cy, int step, IntPtr brush, int flags);

    [DllImport("gdi32.dll")] private static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")] private static extern bool DeleteDC(IntPtr dc);
    [DllImport("gdi32.dll")] private static extern IntPtr SelectObject(IntPtr dc, IntPtr gdiObject);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr gdiObject);
    [DllImport("gdi32.dll")] private static extern bool GdiFlush();

    [DllImport("gdi32.dll")]
    private static extern IntPtr CreateDIBSection(IntPtr dc, ref BitmapInfoHeader header, uint usage, out IntPtr bits, IntPtr section, uint offset);
}
