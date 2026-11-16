using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Runtime.InteropServices;

namespace EntityViewer;

public class OverlayForm : Form
{
    // ===== Dependencies =====
    private readonly List<SpriteEntity> _entities = new();
    private readonly object _lock = new();
    private readonly NotifyIcon _tray;

    private readonly System.Windows.Forms.Timer _timeoutTimer;
    private DateTime _lastUpdateUtc = DateTime.MinValue;
    private const int DataTimeoutMs = 2000;

    private const float BoxAspect = 0.45f;

    // ===== Killer Panel State =====
    private KillerPanelData? _killerData;
    private readonly object _killerLock = new();
    private DateTime _lastKillerUtc = DateTime.MinValue;
    private bool _showKillerPanel = true;
    private const int KillerTimeoutMs = 3000;

    // ===== Global Hotkey (F2) =====
    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    private const int   WM_HOTKEY     = 0x0312;
    private const int   HOTKEY_F1     = 0x1001;
    private const uint  MOD_NOREPEAT  = 0x4000;
    private const uint  VK_F1         = 0x70;

    // ===== Constructor =====
    public OverlayForm()
    {
        FormBorderStyle = FormBorderStyle.None;
        StartPosition   = FormStartPosition.Manual;
        Bounds          = Screen.PrimaryScreen?.Bounds ?? new Rectangle(0, 0, 1920, 1080);
        ShowInTaskbar   = false;
        TopMost         = true;
        BackColor       = Color.Black;
        TransparencyKey = Color.Black;
        DoubleBuffered  = true;
        KeyPreview      = true;

        var menu = new ContextMenuStrip();
        menu.Items.Add("Toggle Killer Panel (F2)", null, (_, _) =>
        {
            _showKillerPanel = !_showKillerPanel;
            Console.WriteLine($"[Overlay] Killer panel: {(_showKillerPanel ? "ON" : "OFF")}");
            InvalidateSafe();
        });
        menu.Items.Add("Exit", null, (_, _) => Close());

        _tray = new NotifyIcon
        {
            Icon             = SystemIcons.Application,
            Visible          = true,
            Text             = "Entity 2D Viewer (Overlay)",
            ContextMenuStrip = menu
        };

        KeyDown += (_, e) => { if (e.KeyCode == Keys.Escape) Close(); };

        _timeoutTimer = new System.Windows.Forms.Timer { Interval = 100 };
        _timeoutTimer.Tick += (_, _) => CheckDataTimeout();
        _timeoutTimer.Start();
    }

    // ===== CreateParams =====
    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= Native.WS_EX_LAYERED
                        | Native.WS_EX_TRANSPARENT
                        | Native.WS_EX_TOPMOST
                        | Native.WS_EX_TOOLWINDOW;
            return cp;
        }
    }

    // ===== Lifecycle =====
    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        TryEnableStreamproof();

        bool ok = RegisterHotKey(Handle, HOTKEY_F1, MOD_NOREPEAT, VK_F1);
        Console.WriteLine($"[Overlay] RegisterHotKey(F2) → {ok} (err={Marshal.GetLastWin32Error()})");
    }

    private void TryEnableStreamproof()
    {
        try
        {
            int ok = Native.SetWindowDisplayAffinity(Handle, Native.WDA_EXCLUDEFROMCAPTURE);
            Debug.WriteLine(ok != 0 ? "[Overlay] Streamproof aktif." : "[Overlay] Streamproof gagal.");
        }
        catch { }
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        UnregisterHotKey(Handle, HOTKEY_F1);

        _timeoutTimer.Stop();
        _timeoutTimer.Dispose();
        _tray.Visible = false;
        _tray.Dispose();
        base.OnFormClosed(e);
    }

    // ===== WndProc — tangkap WM_HOTKEY =====
    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WM_HOTKEY && m.WParam.ToInt32() == HOTKEY_F1)
        {
            _showKillerPanel = !_showKillerPanel;
            Console.WriteLine($"[Overlay] Killer panel: {(_showKillerPanel ? "ON" : "OFF")}");
            InvalidateSafe();
            return;
        }
        base.WndProc(ref m);
    }

    // ===== Data updates =====
    public void UpdateEntities(List<SpriteEntity> newList)
    {
        lock (_lock)
        {
            _entities.Clear();
            _entities.AddRange(newList);
        }
        _lastUpdateUtc = DateTime.UtcNow;
        InvalidateSafe();
    }

    public void UpdateKillerPanel(KillerPanelData data)
    {
        lock (_killerLock) { _killerData = data; }
        _lastKillerUtc = DateTime.UtcNow;
        InvalidateSafe();
    }

    private void CheckDataTimeout()
    {
        if (_lastUpdateUtc != DateTime.MinValue &&
            (DateTime.UtcNow - _lastUpdateUtc).TotalMilliseconds > DataTimeoutMs)
        {
            bool had;
            lock (_lock) { had = _entities.Count > 0; _entities.Clear(); }
            _lastUpdateUtc = DateTime.MinValue;
            if (had) InvalidateSafe();
        }

        if (_lastKillerUtc != DateTime.MinValue &&
            (DateTime.UtcNow - _lastKillerUtc).TotalMilliseconds > KillerTimeoutMs)
        {
            lock (_killerLock) { _killerData = null; }
            _lastKillerUtc = DateTime.MinValue;
            InvalidateSafe();
        }
    }

    private void InvalidateSafe()
    {
        if (IsHandleCreated && !IsDisposed)
        {
            try { BeginInvoke((Action)Invalidate); }
            catch { }
        }
    }

    // ===== Painting =====
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);

        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        List<SpriteEntity> snap;
        lock (_lock) { snap = new List<SpriteEntity>(_entities); }

        using var outlinePen  = new Pen(Color.FromArgb(150, 0, 0, 0), 2);
        using var labelShadow = new SolidBrush(Color.FromArgb(200, 0, 0, 0));
        using var hpTrack     = new SolidBrush(Color.FromArgb(180, 30, 30, 30));

        foreach (var en in snap)
        {
            var color = Color.FromArgb(
                Math.Clamp(en.R, 0, 255),
                Math.Clamp(en.G, 0, 255),
                Math.Clamp(en.B, 0, 255));

            if (en.Type != null && en.Type.ToLower() == "generator")
            {
                float boxWidth = 90f, boxHeight = 24f;
                float left = en.X - (boxWidth / 2f);
                float top  = en.Y - (boxHeight / 2f);

                using var genPen = new Pen(color, 2f);
                g.DrawRectangle(outlinePen, left - 1, top - 1, boxWidth + 2, boxHeight + 2);
                g.DrawRectangle(genPen, left, top, boxWidth, boxHeight);

                string text = $"{en.Progress:F0}%";
                using var genFont = new Font("Consolas", 12f, FontStyle.Bold);
                var ts = g.MeasureString(text, genFont);
                var tp = new PointF(en.X - ts.Width / 2f, en.Y - ts.Height / 2f);

                Color textColor = en.Progress <= 20 ? Color.LimeGreen :
                                  en.Progress <= 60 ? Color.Yellow : Color.Red;
                using var textBrush = new SolidBrush(textColor);
                g.DrawString(text, genFont, labelShadow, tp.X + 1, tp.Y + 1);
                g.DrawString(text, genFont, textBrush, tp);
                continue;
            }

            float pTop = en.HeadY, pBottom = en.FootY;
            float h = Math.Clamp(pBottom - pTop, 8f, 1000f);
            float w = h * BoxAspect;
            float centerX = en.X;
            float leftP = centerX - w / 2f;

            using var pen   = new Pen(color, Math.Max(1f, h * 0.02f));
            using var brush = new SolidBrush(color);

            g.DrawRectangle(outlinePen, leftP - 1, pTop - 1, w + 2, h + 2);
            g.DrawRectangle(pen, leftP, pTop, w, h);

            float barW = Math.Max(2f, h * 0.06f);
            float barGap = Math.Max(2f, h * 0.10f);
            float ratio = en.MaxHealth > 0 ? Math.Clamp(en.Health / en.MaxHealth, 0f, 1f) : 0f;
            float hpFillH = h * ratio;
            var hpColor = ratio < 0.3f ? Color.Red : Color.LimeGreen;
            using var hpFill = new SolidBrush(hpColor);
            float barX = leftP - barW - barGap;

            g.FillRectangle(hpTrack, barX, pTop, barW, h);
            g.FillRectangle(hpFill, barX + 1, pTop + (h - hpFillH), Math.Max(1f, barW - 2), hpFillH);

            if (h >= 24f)
            {
                float fontSize = Math.Clamp(h * 0.10f, 7f, 12f);
                using var labelFont = new Font("Consolas", fontSize, FontStyle.Bold);
                string text = $"{en.DisplayName} [{en.Distance:F0}m]";
                var ts = g.MeasureString(text, labelFont);
                var tp = new PointF(centerX - ts.Width / 2f, pTop - ts.Height - 4);
                g.DrawString(text, labelFont, labelShadow, tp.X + 1, tp.Y + 1);
                g.DrawString(text, labelFont, brush, tp);
            }
        }

        using var hintFont = new Font("Segoe UI", 8);
        g.DrawString("Entity 2D Viewer — F2: killer panel, right-click tray to exit",
                     hintFont, Brushes.Gray, 8, 8);

        if (_showKillerPanel) DrawKillerPanel(g);
    }

    // ===== Killer Panel Renderer =====
    private void DrawKillerPanel(Graphics g)
    {
        KillerPanelData? d;
        lock (_killerLock) { d = _killerData; }

        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

        const float PAD     = 8f;
        const float MARGIN  = 16f;
        const float PANEL_W = 320f;
        float panelX = Bounds.Width - PANEL_W - MARGIN;
        float panelY = MARGIN;

        using var bg  = new SolidBrush(Color.FromArgb(230, 16, 18, 24));
        using var bdr = new Pen(d == null
            ? Color.FromArgb(220, 120, 120, 140)
            : Color.FromArgb(220, 255, 60, 60), 1f);

        // Placeholder bila belum ada data
        if (d == null)
        {
            const float PH = 62f;
            using var fH = new Font("Segoe UI", 9f, FontStyle.Bold);
            using var fB = new Font("Segoe UI", 8f, FontStyle.Regular);
            using var bY = new SolidBrush(Color.FromArgb(255, 200, 120));
            using var bW = new SolidBrush(Color.FromArgb(200, 200, 220));

            g.FillRectangle(bg, panelX, panelY, PANEL_W, PH);
            g.DrawRectangle(bdr, panelX, panelY, PANEL_W, PH);
            g.DrawString("KILLER PANEL", fH, bY, panelX + PAD, panelY + PAD);
            g.DrawString("Menunggu data dari killer_collector.lua…",
                         fB, bW, panelX + PAD, panelY + PAD + 18f);
            return;
        }

        const float HEADER_H = 14f;
        const float ROW_H    = 15f;
        const float CD_ROW_H = 22f;
        const float DIV_H    = 5f;

        int perkRows   = Math.Max(1, Math.Min(d.Perks.Count,     6));
        int statusRows = Math.Max(1, Math.Min(d.Status.Count,    4));
        int cdRows     = Math.Max(1, Math.Min(d.Cooldowns.Count, 8));

        float totalH = PAD * 2
                     + (HEADER_H + 2f * ROW_H)           // map
                     + (HEADER_H + 3f * ROW_H)           // killer
                     + (HEADER_H + perkRows   * ROW_H)
                     + (HEADER_H + statusRows * ROW_H)
                     + (HEADER_H + cdRows     * CD_ROW_H)
                     + DIV_H * 4;

        g.FillRectangle(bg, panelX, panelY, PANEL_W, totalH);
        g.DrawRectangle(bdr, panelX, panelY, PANEL_W, totalH);

        using var hdrFont   = new Font("Segoe UI", 8f,  FontStyle.Bold);
        using var bodyFont  = new Font("Consolas", 10f, FontStyle.Regular);
        using var boldFont  = new Font("Consolas", 10f, FontStyle.Bold);
        using var smallFont = new Font("Segoe UI", 7.5f, FontStyle.Regular);

        float x = panelX + PAD;
        float y = panelY + PAD;

        void Section(string title, Color color)
        {
            using var b = new SolidBrush(color);
            g.DrawString(title, hdrFont, b, x, y);
            y += HEADER_H;
        }
        void Divider()
        {
            y += 2f;
            using var p = new Pen(Color.FromArgb(70, 46, 48, 58), 1f);
            g.DrawLine(p, x, y, panelX + PANEL_W - PAD, y);
            y += DIV_H - 2f;
        }

        // ===== MAP =====
        Section("MAP", Color.FromArgb(255, 180, 100));
        using (var b = new SolidBrush(Color.FromArgb(255, 220, 120)))
            g.DrawString(string.IsNullOrEmpty(d.MapName) ? "Unknown" : d.MapName,
                         boldFont, b, x, y);
        y += ROW_H;

        string srcLine = d.MapSource;
        if (!string.IsNullOrEmpty(d.MapPhase))
        {
            srcLine += $" [{d.MapPhase}";
            if (d.MapTimeLeft.HasValue) srcLine += $" {d.MapTimeLeft:F0}s";
            srcLine += "]";
        }
        using (var b = new SolidBrush(Color.FromArgb(180, 170, 220)))
            g.DrawString(srcLine, smallFont, b, x, y);
        y += ROW_H;
        Divider();

        // ===== KILLER =====
        Section("KILLER", Color.FromArgb(255, 100, 100));
        using (var b = new SolidBrush(Color.FromArgb(255, 200, 100)))
            g.DrawString(string.IsNullOrEmpty(d.KillerType) ? "searching..."
                : (string.IsNullOrEmpty(d.KillerTypeDisplay) ? d.KillerType : d.KillerTypeDisplay),
                boldFont, b, x, y);
        y += ROW_H + 2f;

        using (var b = new SolidBrush(Color.FromArgb(255, 140, 140)))
            g.DrawString("Player: " + (string.IsNullOrEmpty(d.KillerPlayer) ? "—" : d.KillerPlayer),
                         bodyFont, b, x, y);
        y += ROW_H;

        if (!string.IsNullOrEmpty(d.KillerSource))
        {
            using var b = new SolidBrush(Color.FromArgb(140, 140, 160));
            g.DrawString("via " + d.KillerSource, smallFont, b, x, y);
        }
        y += ROW_H;
        Divider();

        // ===== PERKS =====
        Section("PERKS", Color.FromArgb(255, 200, 100));
        if (d.Perks.Count == 0)
        {
            using var b = new SolidBrush(Color.FromArgb(120, 120, 140));
            g.DrawString("(none)", smallFont, b, x, y);
            y += ROW_H;
        }
        else
        {
            using var b = new SolidBrush(Color.FromArgb(200, 220, 255));
            foreach (var p in d.Perks.Take(6))
            {
                string line = "• " + p.Name + (string.IsNullOrEmpty(p.Level) ? "" : $" [{p.Level}]");
                g.DrawString(line, bodyFont, b, x, y);
                y += ROW_H;
            }
        }
        Divider();

        // ===== STATUS =====
        Section("STATUS", Color.FromArgb(100, 220, 255));
        if (d.Status.Count == 0)
        {
            using var b = new SolidBrush(Color.FromArgb(120, 120, 140));
            g.DrawString("(no config)", smallFont, b, x, y);
            y += ROW_H;
        }
        else
        {
            foreach (var s in d.Status.Take(4))
            {
                using var nb = new SolidBrush(Color.FromArgb(150, 220, 255));
                using var vb = new SolidBrush(s.IsPositive
                    ? Color.FromArgb(180, 255, 180) : Color.FromArgb(255, 200, 200));
                var nameSize = g.MeasureString(s.Name + ": ", bodyFont);
                g.DrawString(s.Name + ": ", bodyFont, nb, x, y);
                g.DrawString(s.Value,        bodyFont, vb, x + nameSize.Width, y);
                y += ROW_H;
            }
        }
        Divider();

        // ===== COOLDOWNS =====
        Section("COOLDOWNS", Color.FromArgb(220, 180, 100));
        if (d.Cooldowns.Count == 0)
        {
            using var b = new SolidBrush(Color.FromArgb(120, 120, 140));
            g.DrawString("(none)", smallFont, b, x, y);
            y += CD_ROW_H;
        }
        else
        {
            float barX = x;
            float barW = PANEL_W - PAD * 2;
            foreach (var c in d.Cooldowns.Take(8))
            {
                using (var tr = new SolidBrush(Color.FromArgb(30, 32, 40)))
                    g.FillRectangle(tr, barX, y, barW, CD_ROW_H - 3f);

                Color fillCol = c.Ready == true  ? Color.FromArgb(80, 220, 120)
                              : c.Ready == false ? (c.Remaining < 3f
                                    ? Color.FromArgb(220, 200, 80)
                                    : Color.FromArgb(220, 80, 80))
                              : Color.FromArgb(120, 120, 140);

                float prog = Math.Clamp(c.Progress, 0f, 1f);
                if (c.Ready == true) prog = 1f;
                if (prog > 0f)
                {
                    using var fill = new SolidBrush(fillCol);
                    g.FillRectangle(fill, barX, y, barW * prog, CD_ROW_H - 3f);
                }

                using (var tb = new SolidBrush(Color.FromArgb(240, 240, 240)))
                    g.DrawString(c.Name, boldFont, tb, barX + 4f, y + 2f);

                using (var tb = new SolidBrush(fillCol))
                {
                    var sz = g.MeasureString(c.Text, boldFont);
                    g.DrawString(c.Text, boldFont, tb, barX + barW - sz.Width - 4f, y + 2f);
                }
                y += CD_ROW_H;
            }
        }
    }
}