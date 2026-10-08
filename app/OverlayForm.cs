using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace ExternalESP
{
    // Struktur harus match dengan JSON dari Lua (case-sensitive)
    public class EspEntity
    {
        public string name { get; set; }
        public string displayName { get; set; }
        public float x { get; set; }
        public float y { get; set; }
        public float distance { get; set; }
        public float health { get; set; }
        public float maxHealth { get; set; }
        public int r { get; set; }
        public int g { get; set; }
        public int b { get; set; }
        public bool sameTeam { get; set; }
    }

    public class OverlayForm : Form
    {
        // Extended window styles
        private const int WS_EX_LAYERED     = 0x80000;
        private const int WS_EX_TRANSPARENT = 0x20;    // klik nembus
        private const int WS_EX_TOPMOST     = 0x8;
        private const int WS_EX_TOOLWINDOW  = 0x80;    // sembunyi dari alt-tab

        private List<EspEntity> entities = new List<EspEntity>();
        private readonly object lockObj = new object();

        public OverlayForm()
        {
            FormBorderStyle = FormBorderStyle.None;
            StartPosition   = FormStartPosition.Manual;
            Bounds          = Screen.PrimaryScreen.Bounds;
            ShowInTaskbar   = false;
            TopMost         = true;
            BackColor       = Color.Black;
            TransparencyKey = Color.Black;   // hitam = transparan
            DoubleBuffered  = true;
        }

        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.ExStyle |= WS_EX_LAYERED | WS_EX_TRANSPARENT | WS_EX_TOPMOST | WS_EX_TOOLWINDOW;
                return cp;
            }
        }

        public void UpdateEntities(List<EspEntity> newEntities)
        {
            lock (lockObj) { entities = newEntities ?? new List<EspEntity>(); }
            if (IsHandleCreated) BeginInvoke((Action)Invalidate);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;

            List<EspEntity> snap;
            lock (lockObj) { snap = new List<EspEntity>(entities); }

            using (var nameFont   = new Font("Consolas", 10, FontStyle.Bold))
            using (var distFont   = new Font("Consolas", 8))
            using (var outlinePen = new Pen(Color.Black, 3))
            using (var hpBack     = new SolidBrush(Color.FromArgb(180, 0, 0, 0)))
            using (var hpFill     = new SolidBrush(Color.Lime))
            {
                foreach (var ent in snap)
                {
                    var color = Color.FromArgb(ent.r, ent.g, ent.b);

                    using (var pen   = new Pen(color, 2))
                    using (var brush = new SolidBrush(color))
                    {
                        // Box sederhana (placeholder, ganti dengan hitbox asli kalau mau)
                        float w = 40, h = 80;
                        float left = ent.x - w / 2f;
                        float top  = ent.y - h / 2f;

                        // Outline + box
                        e.Graphics.DrawRectangle(outlinePen, left - 1, top - 1, w + 2, h + 2);
                        e.Graphics.DrawRectangle(pen, left, top, w, h);

                        // Label
                        string label = $"{ent.displayName} [{ent.distance:F0}m]";
                        var size = e.Graphics.MeasureString(label, nameFont);
                        var tp   = new PointF(ent.x - size.Width / 2f, top - size.Height - 4);
                        e.Graphics.DrawString(label, nameFont, Brushes.Black, tp.X + 1, tp.Y + 1);
                        e.Graphics.DrawString(label, nameFont, brush, tp);

                        // Health bar kiri
                        float hpPct    = Math.Max(0f, Math.Min(1f, ent.health / Math.Max(1f, ent.maxHealth)));
                        float hpHeight = h * hpPct;
                        e.Graphics.FillRectangle(hpBack, left - 8, top - 1, 5, h + 2);
                        e.Graphics.FillRectangle(hpFill, left - 7, top + (h - hpHeight), 3, hpHeight);
                    }
                }
            }
        }
    }
}