// VERSION: split-killer-panel-v2
using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace EntityViewer;

public class OverlayForm : Form
{
    // ===== Entity state =====
    private readonly List<SpriteEntity> _entities = new();
    private readonly object _lock = new();
    private readonly NotifyIcon _tray;

    private readonly System.Windows.Forms.Timer _timeoutTimer;
    private DateTime _lastUpdateUtc = DateTime.MinValue;
    private const int DataTimeoutMs = 2000;

    private const float BoxAspect = 0.45f;

    // ===== Killer panel delegate =====
    private readonly KillerPanelForm? _killerPanel;

    // ===== Global Hotkey (F1) =====
    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    private const int  WM_HOTKEY    = 0x0312;
    private const int  HOTKEY_F1    = 0x1001;
    private const uint MOD_NOREPEAT = 0x4000;
    private const uint VK_F1        = 0x70;

    // ===== Constructor =====
    public OverlayForm(KillerPanelForm? killerPanel = null)
    {
        _killerPanel = killerPanel;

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
        menu.Items.Add("Toggle Killer Panel (F1)", null, (_, _) =>
        {
            if (_killerPanel != null)
                _killerPanel.Visible = !_killerPanel.Visible;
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

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        TryEnableStreamproof();

        bool ok = RegisterHotKey(Handle, HOTKEY_F1, MOD_NOREPEAT, VK_F1);
        Console.WriteLine($"[Overlay] RegisterHotKey(F1) → {ok} (err={Marshal.GetLastWin32Error()})");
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

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WM_HOTKEY && m.WParam.ToInt32() == HOTKEY_F1)
        {
            if (_killerPanel != null)
                _killerPanel.Visible = !_killerPanel.Visible;
            return;
        }
        base.WndProc(ref m);
    }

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
        _killerPanel?.UpdateData(data);
    }

    private void CheckDataTimeout()
    {
        if (_lastUpdateUtc == DateTime.MinValue) return;
        if ((DateTime.UtcNow - _lastUpdateUtc).TotalMilliseconds > DataTimeoutMs)
        {
            bool had;
            lock (_lock)
            {
                had = _entities.Count > 0;
                _entities.Clear();
            }
            _lastUpdateUtc = DateTime.MinValue;
            if (had) InvalidateSafe();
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
                float boxWidth  = 90f;
                float boxHeight = 24f;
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

            float pTop    = en.HeadY;
            float pBottom = en.FootY;
            float h       = Math.Clamp(pBottom - pTop, 8f, 1000f);
            float w       = h * BoxAspect;
            float centerX = en.X;
            float leftP   = centerX - w / 2f;

            using var pen   = new Pen(color, Math.Max(1f, h * 0.02f));
            using var brush = new SolidBrush(color);

            g.DrawRectangle(outlinePen, leftP - 1, pTop - 1, w + 2, h + 2);
            g.DrawRectangle(pen, leftP, pTop, w, h);

            float barW   = Math.Max(2f, h * 0.06f);
            float barGap = Math.Max(2f, h * 0.10f);
            float ratio  = en.MaxHealth > 0 ? Math.Clamp(en.Health / en.MaxHealth, 0f, 1f) : 0f;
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
        g.DrawString("Entity 2D Viewer — F1: killer panel, right-click tray to exit",
                     hintFont, Brushes.Gray, 8, 8);
    }
}