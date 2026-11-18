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
                        | Native.WS_EX_TRANSPARENT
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

    // ===== Acrylic =====
    private enum AccentState
    {
        ACCENT_DISABLED = 0,
        ACCENT_ENABLE_GRADIENT = 1,
        ACCENT_ENABLE_TRANSPARENTGRADIENT = 2,
        ACCENT_ENABLE_BLURBEHIND = 3,
        ACCENT_ENABLE_ACRYLICBLURBEHIND = 4,
        ACCENT_INVALID_STATE = 6,
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct AccentPolicy
    {
        public AccentState AccentState;
        public int AccentFlags;
        public int GradientColor;
        public int AnimationId;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WindowCompositionAttributeData
    {
        public int Attribute;
        public IntPtr Data;
        public int SizeOfData;
    }

    [DllImport("user32.dll")]
    private static extern int SetWindowCompositionAttribute(
        IntPtr hwnd, ref WindowCompositionAttributeData data);

    private const int WCA_ACCENT_POLICY = 19;

    private void TryEnableAcrylic()
    {
        try
        {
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
                    Attribute = WCA_ACCENT_POLICY,
                    Data = ptr,
                    SizeOfData = size,
                };
                int hr = SetWindowCompositionAttribute(Handle, ref data);
                Console.WriteLine($"[KillerPanel] Acrylic → {hr}");
            }
            finally { Marshal.FreeHGlobal(ptr); }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[KillerPanel] Acrylic gagal: {ex.Message}");
        }
    }

    // ===== Layout calc =====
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
            int rankRows   = CountRankRows(d);

            float total = PAD * 2
                        + (HEADER_H + 2f * ROW_H)
                        + (HEADER_H + 3f * ROW_H)
                        + (rankRows > 0 ? (HEADER_H + rankRows * ROW_H + DIV_H) : 0f)
                        + (HEADER_H + perkRows   * ROW_H)
                        + (HEADER_H + statusRows * ROW_H)
                        + (HEADER_H + cdRows     * CD_ROW_H)
                        + DIV_H * 4;
            h = (int)Math.Ceiling(total);
        }
        if (Height != h) Height = h;
    }

    private static int CountRankRows(KillerPanelData d)
    {
        int n = 0;
        if (d.PlayerLevel.HasValue || d.PlayerExp.HasValue) n++;
        if (d.PlayerKillerMmr.HasValue || d.PlayerSurvivorMmr.HasValue) n++;
        if (d.PlayerSelectedKillerElo.HasValue || d.PlayerSurvivorElo.HasValue) n++;
        if (!string.IsNullOrEmpty(d.PlayerSelectedKiller)) n++;
        if (d.PlayerRankedChange.HasValue) n++;
        return n;
    }

    private static string FormatNumber(float n)
    {
        if (n >= 1_000_000) return (n / 1_000_000f).ToString("F1") + "M";
        if (n >= 1_000)     return (n / 1_000f).ToString("F1") + "k";
        return n.ToString("F0");
    }

    // ===== Painting =====
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        g.SmoothingMode     = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

        using (var glow = new Pen(Color.FromArgb(60, 255, 255, 255), 4f))
            g.DrawRectangle(glow, 2f, 2f, Width - 5f, Height - 5f);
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
        g.DrawString("KILLER PANEL", fH, bW, PAD, PAD);
        g.DrawString("Menunggu data dari entityviewer.lua…", fB, bM, PAD, PAD + 20f);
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

        // ===== RANK =====
        int rankRows = CountRankRows(d);
        if (rankRows > 0)
        {
            Section("RANK");

            if (d.PlayerLevel.HasValue || d.PlayerExp.HasValue)
            {
                string lvText  = "Lv " + (d.PlayerLevel?.ToString("F0") ?? "?");
                string expText = d.PlayerExp.HasValue ? "· EXP " + FormatNumber(d.PlayerExp.Value) : "";
                using (var b = new SolidBrush(Color.White))
                    g.DrawString(lvText, boldFont, b, x, y);
                if (d.PlayerExp.HasValue)
                {
                    var lvSz = g.MeasureString(lvText + "  ", boldFont);
                    using var b = new SolidBrush(Color.FromArgb(180, 255, 255, 255));
                    g.DrawString(expText, smallFont, b, x + lvSz.Width, y + 2);
                }
                y += ROW_H;
            }

            if (d.PlayerKillerMmr.HasValue || d.PlayerSurvivorMmr.HasValue)
            {
                string row = "MMR   K " + (d.PlayerKillerMmr?.ToString("F0") ?? "—")
                           + "   /   S " + (d.PlayerSurvivorMmr?.ToString("F0") ?? "—");
                using var b = new SolidBrush(Color.White);
                g.DrawString(row, bodyFont, b, x, y);
                y += ROW_H;
            }

            if (d.PlayerSelectedKillerElo.HasValue || d.PlayerSurvivorElo.HasValue)
            {
                string row = "Elo   K " + (d.PlayerSelectedKillerElo?.ToString("F0") ?? "—")
                           + "   /   S " + (d.PlayerSurvivorElo?.ToString("F0") ?? "—");
                using var b = new SolidBrush(Color.White);
                g.DrawString(row, bodyFont, b, x, y);
                y += ROW_H;
            }

            if (!string.IsNullOrEmpty(d.PlayerSelectedKiller))
            {
                string row = "Main: " + d.PlayerSelectedKiller;
                if (d.PlayerSelectedKillerMmr.HasValue)
                    row += "   (" + d.PlayerSelectedKillerMmr.Value.ToString("F0") + ")";
                using var b = new SolidBrush(Color.FromArgb(210, 255, 255, 255));
                g.DrawString(row, bodyFont, b, x, y);
                y += ROW_H;
            }

            if (d.PlayerRankedChange.HasValue)
            {
                string sign = d.PlayerRankedChange.Value >= 0 ? "+" : "";
                string row = "Last: " + sign + d.PlayerRankedChange.Value.ToString("F0");
                if (d.PlayerRankedAfter.HasValue)
                    row += "   →   " + d.PlayerRankedAfter.Value.ToString("F0");
                if (d.PlayerRankedPlaced == false)
                    row += "   (not placed)";
                Color c = d.PlayerRankedChange.Value >= 0
                    ? Color.FromArgb(180, 255, 180)
                    : Color.FromArgb(255, 180, 180);
                using var b = new SolidBrush(c);
                g.DrawString(row, bodyFont, b, x, y);
                y += ROW_H;
            }

            Divider();
        }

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
                using (var tr = new SolidBrush(Color.FromArgb(50, 255, 255, 255)))
                    g.FillRectangle(tr, x, y, barW, CD_ROW_H - 3f);

                Color fillCol = c.Ready == true
                    ? Color.FromArgb(235, 255, 255, 255)
                    : (c.Remaining < 3f
                        ? Color.FromArgb(170, 255, 255, 255)
                        : Color.FromArgb(100, 255, 255, 255));

                float prog = Math.Clamp(c.Progress, 0f, 1f);
                if (c.Ready == true) prog = 1f;
                if (prog > 0f)
                {
                    using var fill = new SolidBrush(fillCol);
                    g.FillRectangle(fill, x, y, barW * prog, CD_ROW_H - 3f);
                }

                using (var tb = new SolidBrush(Color.White))
                    g.DrawString(c.Name, boldFont, tb, x + 4f, y + 2f);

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