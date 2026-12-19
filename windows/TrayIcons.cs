using System.Drawing.Drawing2D;

namespace Vocee;

/// <summary>Draws the microphone tray icon at runtime, so there is no .ico to ship.</summary>
static class TrayIcons
{
    public static Icon Microphone(bool recording)
    {
        var color = recording ? Color.FromArgb(232, 17, 35)
            : Theme.SystemUsesLightTheme ? Color.FromArgb(32, 32, 32)
            : Color.White;

        using var bitmap = new Bitmap(32, 32);
        using (var g = Graphics.FromImage(bitmap))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Color.Transparent);

            using var brush = new SolidBrush(color);
            using var pen = new Pen(color, 2.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            using var capsule = RoundedRect(new RectangleF(11, 2, 10, 18), 5);
            g.FillPath(brush, capsule);
            g.DrawArc(pen, 6.5f, 8f, 19f, 16f, 0, 180);
            g.DrawLine(pen, 16f, 24f, 16f, 29f);
            g.DrawLine(pen, 11f, 29.5f, 21f, 29.5f);
        }

        var handle = bitmap.GetHicon();
        try
        {
            using var temporary = Icon.FromHandle(handle);
            return (Icon)temporary.Clone();
        }
        finally
        {
            NativeMethods.DestroyIcon(handle);
        }
    }

    static GraphicsPath RoundedRect(RectangleF r, float radius)
    {
        float d = radius * 2;
        var path = new GraphicsPath();
        path.AddArc(r.X, r.Y, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }
}
