using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace EntityViewer;

public class OverlayForm : Form
{
    // ---- Entity store ----
    private readonly List<SpriteEntity> _entities = new();
    private readonly object _lock = new();
    private readonly NotifyIcon _tray;

    // ---- Timeout / auto-clear ----
    private readonly System.Windows.Forms.Timer _timeoutTimer;
    private DateTime _lastUpdateUtc = DateTime.MinValue;
    private const int DataTimeoutMs = 500;   // 0.5 s tanpa data → clear

    // ---- Distance-based sizing ----
    private const float ReferenceDistance = 20f;    // stud
    private const float ReferenceHeight   = 120f;   // px tinggi box pada RefDistance
    private const float MinBoxHeight      = 8f;
    private const float MaxBoxHeight      = 500f;
    private const float BoxAspect         = 0.5f;   // width = height * 0.5
    private const float YOffset = 35f;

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
        menu.Items.Add("Exit", null, (_, _) => Close());

        _tray = new NotifyIcon
        {
            Icon             = SystemIcons.Application,
            Visible          = true,
            Text             = "Entity 2D Viewer (Overlay)",
            ContextMenuStrip = menu
        };

        KeyDown += (_, e) => { if (e.KeyCode == Keys.Escape) Close(); };

        // Timer untuk auto-clear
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
    }

    private void TryEnableStreamproof()
    {
        try
        {
            int ok = Native.SetWindowDisplayAffinity(Handle, Native.WDA_EXCLUDEFROMCAPTURE);
            Debug.WriteLine(ok != 0
                ? "[Overlay] Streamproof aktif."
                : $"[Overlay] Streamproof gagal. err={Marshal.GetLastWin32Error()}");
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[Overlay] Streamproof exception: {ex.Message}");
        }
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        _timeoutTimer.Stop();
        _timeoutTimer.Dispose();
        _tray.Visible = false;
        _tray.Dispose();
        base.OnFormClosed(e);
    }

    // ==== Data entry point (dipanggil dari HTTP thread) ====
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

    // ==== Auto-clear kalau data berhenti ====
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
            catch { /* form sudah tutup */ }
        }
    }

    // ==== Rendering ====
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        List<SpriteEntity> snap;
        lock (_lock) { snap = new List<SpriteEntity>(_entities); }

        // Catatan: pakai near-black (1,1,1) — karena hitam murni = tembus (TransparencyKey)
        using var outlinePen  = new Pen(Color.FromArgb(1, 1, 1), 3);
        using var labelShadow = new SolidBrush(Color.FromArgb(1, 1, 1));
        using var hpTrack     = new SolidBrush(Color.FromArgb(180, 1, 1, 1));

        foreach (var en in snap)
        {
            var color = Color.FromArgb(
                Math.Clamp(en.R, 0, 255),
                Math.Clamp(en.G, 0, 255),
                Math.Clamp(en.B, 0, 255));

            // ---- Ukuran box berdasarkan distance ----
            float h = Math.Clamp(
                ReferenceHeight * (ReferenceDistance / Math.Max(1f, en.Distance)),
                MinBoxHeight, MaxBoxHeight);
            float w = h * BoxAspect;

            float centerY = en.Y + YOffset;
            float left = en.X - w / 2f;
            float top  = centerY - h / 2f;

            using var pen   = new Pen(color, Math.Max(1f, h * 0.02f)); // outline ikut scale
            using var brush = new SolidBrush(color);

            // 1. Bounding box
            g.DrawRectangle(outlinePen, left - 1, top - 1, w + 2, h + 2);
            g.DrawRectangle(pen,        left,     top,     w,     h);

            // 2. Health bar vertikal (kiri box, ikut scale)
            float barW     = Math.Max(2f, h * 0.06f);
            float barGap   = Math.Max(2f, h * 0.10f);
            float ratio    = en.MaxHealth > 0
                             ? Math.Clamp(en.Health / en.MaxHealth, 0f, 1f) : 0f;
            float hpFillH  = h * ratio;
            var   hpColor  = ratio < 0.3f ? Color.Red : Color.LimeGreen;

            using var hpFill = new SolidBrush(hpColor);
            g.FillRectangle(hpTrack, left - barW - barGap, top,     barW, h);
            g.FillRectangle(hpFill,  left - barW - barGap + 1, top + (h - hpFillH),
                                     Math.Max(1f, barW - 2), hpFillH);

            // 3. Label — sembunyikan kalau box terlalu kecil biar tidak numpuk
            if (h >= 24f)
            {
                // Ukuran font mengikuti skala box, tapi di-clamp biar tetap terbaca
                float fontSize = Math.Clamp(h * 0.10f, 7f, 12f);
                using var labelFont = new Font("Consolas", fontSize, FontStyle.Bold);

                string text = $"{en.Label} [{en.Distance:F0}m]";
                var ts = g.MeasureString(text, labelFont);
                var tp = new PointF(en.X - ts.Width / 2f, top - ts.Height - 4);

                g.DrawString(text, labelFont, labelShadow, tp.X + 1, tp.Y + 1);
                g.DrawString(text, labelFont, brush, tp);
            }
        }

        using var hintFont = new Font("Segoe UI", 8);
        g.DrawString("Entity 2D Viewer — right-click tray icon untuk keluar",
                     hintFont, Brushes.Gray, 8, 8);
    }
}