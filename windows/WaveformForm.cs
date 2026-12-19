namespace Vocee;

/// <summary>
/// Small always-on-top bar of 40 level meters shown at the bottom of the
/// screen while recording. It never takes focus, so the paste still goes to
/// the window you were typing in.
/// </summary>
sealed class WaveformForm : Form
{
    const int BarCount = 40;
    static readonly Color Accent = Color.FromArgb(0, 120, 212);

    readonly AppSettings settings;
    readonly float[] levels = new float[BarCount];

    public WaveformForm(AppSettings settings)
    {
        this.settings = settings;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        DoubleBuffered = true;
        BackColor = Theme.AppsUseLightTheme ? Color.White : Color.FromArgb(32, 32, 32);
        Opacity = 0.95;
        CreateHandle();
    }

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= NativeMethods.WS_EX_NOACTIVATE | NativeMethods.WS_EX_TOOLWINDOW | NativeMethods.WS_EX_TOPMOST;
            return cp;
        }
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        int round = NativeMethods.DWMWCP_ROUND;
        NativeMethods.DwmSetWindowAttribute(Handle, NativeMethods.DWMWA_WINDOW_CORNER_PREFERENCE, ref round, sizeof(int)); // Windows 11 only; ignored elsewhere
    }

    public void ShowOverlay()
    {
        Array.Clear(levels);
        float dpi = DeviceDpi / 96f;
        float scale = (float)settings.BarScale;
        var size = new Size((int)(220 * dpi), (int)((40 + 60 * scale) * dpi));
        var area = Screen.FromPoint(Cursor.Position).WorkingArea;
        Bounds = new Rectangle(
            area.Left + (area.Width - size.Width) / 2,
            area.Bottom - size.Height - (int)(80 * dpi),
            size.Width,
            size.Height);
        Show();
        Invalidate();
    }

    /// <summary>Thread-safe: called from the audio capture thread.</summary>
    public void Push(float level)
    {
        if (!IsHandleCreated || IsDisposed) return;
        try
        {
            BeginInvoke(new Action(() =>
            {
                Array.Copy(levels, 1, levels, 0, BarCount - 1);
                levels[^1] = level;
                Invalidate();
            }));
        }
        catch (InvalidOperationException) { } // handle destroyed while quitting
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;

        float dpi = DeviceDpi / 96f;
        float scale = (float)settings.BarScale;
        float barWidth = 3 * dpi;
        float gap = 2 * dpi;
        float x = (ClientSize.Width - (BarCount * barWidth + (BarCount - 1) * gap)) / 2f;
        float midY = ClientSize.Height / 2f;

        using var brush = new SolidBrush(Accent);
        foreach (var level in levels)
        {
            float height = Math.Max(2 * dpi, level * 56 * scale * dpi);
            g.FillRectangle(brush, x, midY - height / 2, barWidth, height);
            x += barWidth + gap;
        }
    }
}
