using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace EntityViewer;

public sealed class KillerPanelForm : Form
{
    // ===== State =====
    private KillerPanelData? _data;
    private readonly object _lock = new();
    private readonly System.Windows.Forms.Timer _timeoutTimer;
    private DateTime _lastUpdateUtc = DateTime.MinValue;
    private const int DataTimeoutMs = 3000;

    // ===== Layout =====
    private const float PAD      = 12f;
    private const float HEADER_H = 14f;
    private const float ROW_H    = 16f;
    private const float CD_ROW_H = 22f;
    private const float DIV_H    = 6f;
    private const float MARGIN   = 16f;
    private const int   PANEL_W  = 320;

    private const int WS_EX_NOACTIVATE = 0x08000000;

    public KillerPanelForm()
    {
        FormBorderStyle = FormBorderStyle.None;
        StartPosition   = FormStartPosition.Manual;
        ShowInTaskbar   = false;
        TopMost         = true;
        DoubleBuffered  = true;

        // Transparency-key approach: pure black = transparan (acrylic tembus)
        BackColor       = Color.Black;
        TransparencyKey = Color.Black;

        var wa = Screen.PrimaryScreen?.WorkingArea ?? new Rectangle(0, 0, 1920, 1080);
        Bounds = new Rectangle(wa.Right - PANEL_W - (int)MARGIN, wa.Top + (int)MARGIN, PANEL_W, 200);

        _timeoutTimer = new System.Windows.Forms.Timer { Interval = 200 };
        _timeoutTimer.Tick += (_, _) => CheckTimeout();
        _timeoutTimer.Start();
    }

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= Native.WS_EX_TOOLWINDOW
                        | Native.WS_EX_TRANSPARENT      // click-through
                        | Native.WS_EX_TOPMOST
                        | WS_EX_NOACTIVATE;
            return cp;
        }
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        TryEnableAcrylic();
        Native.SetWindowDisplayAffinity(Handle, Native.WDA_EXCLUDEFROMCAPTURE);
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        _timeoutTimer.Stop();
        _timeoutTimer.Dispose();
        base.OnFormClosed(e);
    }

    // ===== Public API =====
    public void UpdateData(KillerPanelData data)
    {
        lock (_lock) { _data = data; }
        _lastUpdateUtc = DateTime.UtcNow;
        ResizeToFit();
        InvalidateSafe();
    }

    public void ClearData()
    {
        lock (_lock) { _data = null; }
        _lastUpdateUtc = DateTime.MinValue;
        ResizeToFit();
        InvalidateSafe();
    }

    private void CheckTimeout()
    {
        if (_lastUpdateUtc == DateTime.MinValue) return;
        if ((DateTime.UtcNow - _lastUpdateUtc).TotalMilliseconds > DataTimeoutMs)
            ClearData();
    }

    private void InvalidateSafe()
    {
        if (IsHandleCreated && !IsDisposed)
            try { BeginInvoke((Action)Invalidate); } catch { }
    }

    // ===== Acrylic blur =====
    private enum AccentState
    {
        ACCENT_DISABLED                   = 0,
        ACCENT_ENABLE_GRADIENT            = 1,
        ACCENT_ENABLE_TRANSPARENTGRADIENT = 2,
        ACCENT_ENABLE_BLURBEHIND          = 3,
        ACCENT_ENABLE_ACRYLICBLURBEHIND   = 4,   // Win10 1803+
        ACCENT_INVALID_STATE              = 6,
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct AccentPolicy
    {
        public AccentState AccentState;
        public int         AccentFlags;
        public int         GradientColor;
        public int         AnimationId;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WindowCompositionAttributeData
    {
        public int    Attribute;
        public IntPtr Data;
        public int    SizeOfData;
    }

    [DllImport("user32.dll")]
    private static extern int SetWindowCompositionAttribute(
        IntPtr hwnd, ref WindowCompositionAttributeData data);

    private const int WCA_ACCENT_POLICY = 19;

    private void TryEnableAcrylic()
    {
        try
        {
            // GradientColor = 0xAABBGGRR (alpha, blue, green, red)
            // 0xAA1C1C20 → alpha 170 (66%), RGB(32, 28, 28) — cool dark gray
            var accent = new AccentPolicy
            {
                AccentState   = AccentState.ACCENT_ENABLE_ACRYLICBLURBEHIND,
                AccentFlags   = 2,
                GradientColor = unchecked((int)0xAA201C1C),
                AnimationId   = 0,
            };

            int size = Marshal.SizeOf(accent);
            IntPtr ptr = Marshal.AllocHGlobal(size);
            try
            {
                Marshal.StructureToPtr(accent, ptr, false);
                var data = new WindowCompositionAttributeData
                {
                    Attribute  = WCA_ACCENT_POLICY,
                    Data       = ptr,
                    SizeOfData = size,
                };
                int hr = SetWindowCompositionAttribute(Handle, ref data);
                Console.WriteLine($"[KillerPanel] Acrylic SetWindowCompositionAttribute → {hr}");
            }
            finally
            {
                Marshal.FreeHGlobal(ptr);
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[KillerPanel] Acrylic gagal: {ex.Message}");
        }
    }

    // ===== Resize to fit content =====
    private void ResizeToFit()
    {
        KillerPanelData? d;
        lock (_lock) { d = _data; }

        int h;
        if (d == null)
        {
            h = 62;
        }
        else
        {
            int perkRows   = Math.Max(1, Math.Min(d.Perks.Count,     6));
            int statusRows = Math.Max(1, Math.Min(d.Status.Count,    4));
            int cdRows     = Math.Max(1, Math.Min(d.Cooldowns.Count, 8));
            float total = PAD * 2
                        + (HEADER_H + 2f * ROW_H)
                        + (HEADER_H + 3f * ROW_H)
                        + (HEADER_H + perkRows   * ROW_H)
                        + (HEADER_H + statusRows * ROW_H)
                        + (HEADER_H + cdRows     * CD_ROW_H)
                        + DIV_H * 4;
            h = (int)Math.Ceiling(total);
        }
        if (Height != h) Height = h;
    }

    // ===== Painting =====
    // Note: kita TIDAK override OnPaintBackground — biarkan WinForms paint
    // BackColor (hitam) di area kosong, sehingga TransparencyKey membuatnya
    // transparan dan acrylic tembus.
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        g.SmoothingMode     = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

        // Outer glow (putih lembut)
        using (var glow = new Pen(Color.FromArgb(60, 255, 255, 255), 4f))
            g.DrawRectangle(glow, 2f, 2f, Width - 5f, Height - 5f);

        // Border utama (putih semi-transparan)
        using (var bdr = new Pen(Color.FromArgb(180, 255, 255, 255), 1f))
            g.DrawRectangle(bdr, 0.5f, 0.5f, Width - 1f, Height - 1f);

        KillerPanelData? d;
        lock (_lock) { d = _data; }

        if (d == null) { DrawPlaceholder(g); return; }
        DrawContent(g, d);
    }

    private void DrawPlaceholder(Graphics g)
    {
        using var fH = new Font("Segoe UI", 9f, FontStyle.Bold);
        using var fB = new Font("Segoe UI", 8f, FontStyle.Regular);
        using var bW = new SolidBrush(Color.White);
        using var bM = new SolidBrush(Color.FromArgb(160, 255, 255, 255));

        g.DrawString("KILLER PANEL",     fH, bW, PAD, PAD);
        g.DrawString("Menunggu data dari killer_collector.lua…",
                     fB, bM, PAD, PAD + 20f);
    }

    private void DrawContent(Graphics g, KillerPanelData d)
    {
        using var hdrFont   = new Font("Segoe UI", 8f,   FontStyle.Bold);
        using var bodyFont  = new Font("Consolas", 10f,  FontStyle.Regular);
        using var boldFont  = new Font("Consolas", 10f,  FontStyle.Bold);
        using var smallFont = new Font("Segoe UI", 7.5f, FontStyle.Regular);

        float x     = PAD;
        float y     = PAD;
        float right = Width - PAD;

        void Section(string title)
        {
            using var b = new SolidBrush(Color.FromArgb(220, 255, 255, 255));
            g.DrawString(title, hdrFont, b, x, y);
            y += HEADER_H;
        }
        void Divider()
        {
            y += 2f;
            using var p = new Pen(Color.FromArgb(70, 255, 255, 255), 1f);
            g.DrawLine(p, x, y, right, y);
            y += DIV_H - 2f;
        }

        // ===== MAP =====
        Section("MAP");
        using (var b = new SolidBrush(Color.White))
            g.DrawString(string.IsNullOrEmpty(d.MapName) ? "Unknown" : d.MapName,
                         boldFont, b, x, y);
        y += ROW_H;

        string src = d.MapSource;
        if (!string.IsNullOrEmpty(d.MapPhase))
        {
            src += $" [{d.MapPhase}";
            if (d.MapTimeLeft.HasValue) src += $" {d.MapTimeLeft:F0}s";
            src += "]";
        }
        using (var b = new SolidBrush(Color.FromArgb(170, 255, 255, 255)))
            g.DrawString(src, smallFont, b, x, y);
        y += ROW_H;
        Divider();

        // ===== KILLER =====
        Section("KILLER");
        using (var b = new SolidBrush(Color.White))
            g.DrawString(string.IsNullOrEmpty(d.KillerType) ? "searching..."
                : (string.IsNullOrEmpty(d.KillerTypeDisplay) ? d.KillerType : d.KillerTypeDisplay),
                boldFont, b, x, y);
        y += ROW_H + 2f;

        using (var b = new SolidBrush(Color.FromArgb(210, 255, 255, 255)))
            g.DrawString("Player: " + (string.IsNullOrEmpty(d.KillerPlayer) ? "—" : d.KillerPlayer),
                         bodyFont, b, x, y);
        y += ROW_H;

        if (!string.IsNullOrEmpty(d.KillerSource))
        {
            using var b = new SolidBrush(Color.FromArgb(130, 255, 255, 255));
            g.DrawString("via " + d.KillerSource, smallFont, b, x, y);
        }
        y += ROW_H;
        Divider();

        // ===== PERKS =====
        Section("PERKS");
        if (d.Perks.Count == 0)
        {
            using var b = new SolidBrush(Color.FromArgb(110, 255, 255, 255));
            g.DrawString("(none)", smallFont, b, x, y);
            y += ROW_H;
        }
        else
        {
            using var b = new SolidBrush(Color.FromArgb(230, 255, 255, 255));
            foreach (var p in d.Perks.Take(6))
            {
                string line = "• " + p.Name + (string.IsNullOrEmpty(p.Level) ? "" : $" [{p.Level}]");
                g.DrawString(line, bodyFont, b, x, y);
                y += ROW_H;
            }
        }
        Divider();

        // ===== STATUS =====
        Section("STATUS");
        if (d.Status.Count == 0)
        {
            using var b = new SolidBrush(Color.FromArgb(110, 255, 255, 255));
            g.DrawString("(no config)", smallFont, b, x, y);
            y += ROW_H;
        }
        else
        {
            foreach (var s in d.Status.Take(4))
            {
                using var nb = new SolidBrush(Color.FromArgb(170, 255, 255, 255));
                using var vb = new SolidBrush(Color.White);
                var nameSize = g.MeasureString(s.Name + ": ", bodyFont);
                g.DrawString(s.Name + ": ", bodyFont, nb, x, y);
                g.DrawString(s.Value,        bodyFont, vb, x + nameSize.Width, y);
                y += ROW_H;
            }
        }
        Divider();

        // ===== COOLDOWNS =====
        Section("COOLDOWNS");
        if (d.Cooldowns.Count == 0)
        {
            using var b = new SolidBrush(Color.FromArgb(110, 255, 255, 255));
            g.DrawString("(none)", smallFont, b, x, y);
            y += CD_ROW_H;
        }
        else
        {
            float barW = Width - PAD * 2;
            foreach (var c in d.Cooldowns.Take(8))
            {
                // Track (putih redup)
                using (var tr = new SolidBrush(Color.FromArgb(50, 255, 255, 255)))
                    g.FillRectangle(tr, x, y, barW, CD_ROW_H - 3f);

                // Fill — nuansa putih monokrom
                Color fillCol = c.Ready == true
                    ? Color.FromArgb(235, 255, 255, 255)     // ready: putih terang
                    : (c.Remaining < 3f
                        ? Color.FromArgb(170, 255, 255, 255) // hampir siap: abu terang
                        : Color.FromArgb(100, 255, 255, 255)); // cooldown: abu

                float prog = Math.Clamp(c.Progress, 0f, 1f);
                if (c.Ready == true) prog = 1f;
                if (prog > 0f)
                {
                    using var fill = new SolidBrush(fillCol);
                    g.FillRectangle(fill, x, y, barW * prog, CD_ROW_H - 3f);
                }

                // Nama skill (putih)
                using (var tb = new SolidBrush(Color.White))
                    g.DrawString(c.Name, boldFont, tb, x + 4f, y + 2f);

                // Sisa detik (putih, kanan)
                using (var tb = new SolidBrush(Color.FromArgb(230, 255, 255, 255)))
                {
                    var sz = g.MeasureString(c.Text, boldFont);
                    g.DrawString(c.Text, boldFont, tb, x + barW - sz.Width - 4f, y + 2f);
                }

                y += CD_ROW_H;
            }
        }
    }
}