using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace InputBridge.Windows;

/// <summary>
/// Turns a 32 bpp ARGB bitmap into an icon that the shell draws exactly like the bitmap. <c>Bitmap.GetHicon</c> cannot:
/// it stores the colour premultiplied by alpha, and Windows multiplies icon colour by alpha again when it draws, so
/// every partly transparent edge pixel came out darker (a white pixel at alpha 191 drew as 150 instead of 198 on the
/// dark taskbar). Here the icon is built with <c>CreateIconIndirect</c> from a DIB section holding the straight ARGB.
/// </summary>
internal static class AlphaIcon
{
    public static Icon FromBitmap(Bitmap bitmap)
    {
        int width = bitmap.Width, height = bitmap.Height;
        var pixels = new int[width * height];
        var data = bitmap.LockBits(new Rectangle(0, 0, width, height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        try
        {
            for (var y = 0; y < height; y++)
                Marshal.Copy(data.Scan0 + y * data.Stride, pixels, y * width, width);
        }
        finally
        {
            bitmap.UnlockBits(data);
        }

        // Top-down BI_RGB DIB: the same BGRA byte order as Format32bppArgb.
        var header = new BitmapInfoHeader { Size = Marshal.SizeOf<BitmapInfoHeader>(), Width = width, Height = -height, Planes = 1, BitCount = 32 };
        var color = CreateDIBSection(IntPtr.Zero, ref header, 0, out var bits, IntPtr.Zero, 0);
        if (color == IntPtr.Zero) throw new InvalidOperationException("CreateDIBSection failed.");
        var mask = IntPtr.Zero;
        try
        {
            Marshal.Copy(pixels, 0, bits, pixels.Length);
            mask = CreateBitmap(width, height, 1, 1, TransparencyMask(pixels, width, height));
            var info = new IconInfo { IsIcon = true, Mask = mask, Color = color };
            var handle = CreateIconIndirect(ref info);
            if (handle == IntPtr.Zero) throw new InvalidOperationException($"CreateIconIndirect failed (error {Marshal.GetLastWin32Error()}).");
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
        finally
        {
            // CreateIconIndirect copies both bitmaps.
            DeleteObject(color);
            if (mask != IntPtr.Zero) DeleteObject(mask);
        }
    }

    /// <summary>
    /// The AND mask for code that ignores alpha: set (screen shows through) where a pixel is fully transparent. Rows of
    /// a monochrome bitmap are padded to 16 bits.
    /// </summary>
    private static byte[] TransparencyMask(int[] pixels, int width, int height)
    {
        var stride = (width + 15) / 16 * 2;
        var mask = new byte[stride * height];
        for (var y = 0; y < height; y++)
        for (var x = 0; x < width; x++)
        {
            if ((uint)pixels[y * width + x] >> 24 == 0) mask[y * stride + x / 8] |= (byte)(0x80 >> (x % 8));
        }
        return mask;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BitmapInfoHeader
    {
        public int Size, Width, Height;
        public short Planes, BitCount;
        public int Compression, SizeImage, XPelsPerMeter, YPelsPerMeter, ClrUsed, ClrImportant;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct IconInfo
    {
        [MarshalAs(UnmanagedType.Bool)] public bool IsIcon;
        public int HotspotX, HotspotY;
        public IntPtr Mask, Color;
    }

    [DllImport("gdi32.dll")]
    private static extern IntPtr CreateDIBSection(IntPtr dc, ref BitmapInfoHeader header, uint usage, out IntPtr bits, IntPtr section, uint offset);

    [DllImport("gdi32.dll")]
    private static extern IntPtr CreateBitmap(int width, int height, uint planes, uint bitsPerPixel, byte[] bits);

    [DllImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DeleteObject(IntPtr gdiObject);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr CreateIconIndirect(ref IconInfo info);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyIcon(IntPtr handle);
}
