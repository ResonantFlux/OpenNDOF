using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace OpenNDOF.App;

internal static class TrayIcon
{
    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(nint icon);

    public static Icon Create()
    {
        // Orthographic projection along (1,1,1). The normals of the two
        // perpendicular unit circles make opposite 30-degree angles on screen.
        int size = System.Windows.Forms.SystemInformation.SmallIconSize.Width;
        using var bitmap = new Bitmap(size, size);
        using (var graphics = Graphics.FromImage(bitmap))
        using (var pen = new Pen(Color.White, Math.Max(1.25f, size * .078f)))
        {
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            graphics.PixelOffsetMode = PixelOffsetMode.Half;
            float radius = (size - pen.Width - 1) / (2 * MathF.Sqrt(5f / 6));
            float minor = radius / MathF.Sqrt(3);
            graphics.TranslateTransform(size / 2f, size / 2f);
            graphics.RotateTransform(-30);
            graphics.DrawEllipse(pen, -minor, -radius, 2 * minor, 2 * radius);
            graphics.RotateTransform(60);
            graphics.DrawEllipse(pen, -minor, -radius, 2 * minor, 2 * radius);
        }

        nint handle = bitmap.GetHicon();
        try
        {
            using var borrowed = Icon.FromHandle(handle);
            return (Icon)borrowed.Clone();
        }
        finally { DestroyIcon(handle); }
    }
}
