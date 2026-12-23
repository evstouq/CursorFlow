using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.Windows.Forms;

namespace CursorFlowApp
{
    internal class ColorPickerPopup : Form
    {
        private readonly ThemePalette _p;
        private readonly float _dpi;
        private float _h, _s, _v;
        private bool _dragSv = false;
        private bool _dragHue = false;
        private bool _updatingHex = false;

        private Bitmap _svBmp;
        private Bitmap _hueBmp;
        private Rectangle _svRect;
        private Rectangle _hueRect;
        private TextBox _hexBox;

        private static readonly Color[] Presets = new Color[]
        {
            Color.FromArgb(20, 21, 24),
            Color.FromArgb(255, 255, 255),
            Color.FromArgb(228, 108, 48),
            Color.FromArgb(239, 68, 68),
            Color.FromArgb(59, 130, 246),
            Color.FromArgb(16, 185, 129),
            Color.FromArgb(168, 85, 247),
            Color.FromArgb(148, 163, 184)
        };
        private Rectangle[] _presetRects = new Rectangle[Presets.Length];

        public event Action<Color> ColorChanged;

        public ColorPickerPopup(Color initial, ThemePalette palette, float dpi)
        {
            _p = palette;
            _dpi = dpi;
            RgbToHsv(initial, out _h, out _s, out _v);

            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            DoubleBuffered = true;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);

            Size = new Size(S(236), S(264));
            BackColor = _p.CardBg;

            _svRect = new Rectangle(S(14), S(14), S(208), S(148));
            _hueRect = new Rectangle(S(14), S(172), S(208), S(16));

            int swSize = S(20);
            int gap = S(6);
            int startX = S(14);
            int swY = S(200);
            for (int i = 0; i < Presets.Length; i++)
            {
                _presetRects[i] = new Rectangle(startX + i * (swSize + gap), swY, swSize, swSize);
            }

            _hexBox = new TextBox();
            _hexBox.BorderStyle = BorderStyle.None;
            _hexBox.BackColor = _p.ControlBg;
            _hexBox.ForeColor = _p.TextPrimary;
            _hexBox.Font = UiFonts.Make(9.0f, FontStyle.Regular);
            _hexBox.Location = new Point(S(56), S(233));
            _hexBox.Size = new Size(S(88), S(20));
            _hexBox.MaxLength = 7;
            _hexBox.Text = ColorToHex(initial);
            _hexBox.TextChanged += OnHexChanged;
            Controls.Add(_hexBox);

            BuildHueBitmap();
            RebuildSvBitmap();
        }

        private int S(int v) { return (int)Math.Round(v * _dpi); }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try
            {
                int round = Native.DWMWCP_ROUND;
                Native.DwmSetWindowAttribute(Handle, Native.DWMWA_WINDOW_CORNER_PREFERENCE, ref round, 4);
            }
            catch { }
        }

        protected override void OnDeactivate(EventArgs e)
        {
            base.OnDeactivate(e);
            Close();
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Escape)
            {
                Close();
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        private void BuildHueBitmap()
        {
            if (_hueBmp != null) _hueBmp.Dispose();
            int w = Math.Max(1, _hueRect.Width);
            int h = Math.Max(1, _hueRect.Height);
            _hueBmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
            for (int x = 0; x < w; x++)
            {
                float hue = (float)x / Math.Max(1, w - 1) * 360f;
                Color c = HsvToRgb(hue, 1f, 1f);
                for (int y = 0; y < h; y++) _hueBmp.SetPixel(x, y, c);
            }
        }

        private void RebuildSvBitmap()
        {
            if (_svBmp != null) _svBmp.Dispose();
            int w = Math.Max(1, _svRect.Width);
            int h = Math.Max(1, _svRect.Height);
            _svBmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);

            Color pureHue = HsvToRgb(_h, 1f, 1f);
            using (Graphics g = Graphics.FromImage(_svBmp))
            {
                using (LinearGradientBrush whiteToHue = new LinearGradientBrush(new Point(0, 0), new Point(w, 0), Color.White, pureHue))
                    g.FillRectangle(whiteToHue, 0, 0, w, h);
                using (LinearGradientBrush transToBlack = new LinearGradientBrush(new Point(0, 0), new Point(0, h), Color.FromArgb(0, 0, 0, 0), Color.Black))
                    g.FillRectangle(transToBlack, 0, 0, w, h);
            }
        }

        private void EmitColor()
        {
            Color c = HsvToRgb(_h, _s, _v);
            _updatingHex = true;
            _hexBox.Text = ColorToHex(c);
            _updatingHex = false;
            Invalidate();
            if (ColorChanged != null) ColorChanged(c);
        }

        private void OnHexChanged(object sender, EventArgs e)
        {
            if (_updatingHex) return;
            string t = _hexBox.Text.Trim().TrimStart('#');
            if (t.Length == 6)
            {
                int rgb;
                if (int.TryParse(t, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out rgb))
                {
                    Color c = Color.FromArgb(255, (rgb >> 16) & 0xFF, (rgb >> 8) & 0xFF, rgb & 0xFF);
                    RgbToHsv(c, out _h, out _s, out _v);
                    RebuildSvBitmap();
                    Invalidate();
                    if (ColorChanged != null) ColorChanged(c);
                }
            }
        }

        private void UpdateSv(int x, int y)
        {
            _s = Settings.Clamp((float)(x - _svRect.X) / Math.Max(1, _svRect.Width), 0f, 1f);
            _v = 1f - Settings.Clamp((float)(y - _svRect.Y) / Math.Max(1, _svRect.Height), 0f, 1f);
            EmitColor();
        }

        private void UpdateHue(int x)
        {
            _h = Settings.Clamp((float)(x - _hueRect.X) / Math.Max(1, _hueRect.Width), 0f, 0.999f) * 360f;
            RebuildSvBitmap();
            EmitColor();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                if (_svRect.Contains(e.Location))
                {
                    _dragSv = true;
                    UpdateSv(e.X, e.Y);
                }
                else if (_hueRect.Contains(e.Location))
                {
                    _dragHue = true;
                    UpdateHue(e.X);
                }
                else
                {
                    for (int i = 0; i < _presetRects.Length; i++)
                    {
                        if (_presetRects[i].Contains(e.Location))
                        {
                            RgbToHsv(Presets[i], out _h, out _s, out _v);
                            RebuildSvBitmap();
                            EmitColor();
                            break;
                        }
                    }
                }
            }
            base.OnMouseDown(e);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (_dragSv) UpdateSv(e.X, e.Y);
            else if (_dragHue) UpdateHue(e.X);
            base.OnMouseMove(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            _dragSv = false;
            _dragHue = false;
            base.OnMouseUp(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(_p.CardBg);

            // Outer border
            using (Pen border = new Pen(_p.CardBorder, 1.2f))
                g.DrawRectangle(border, 0.5f, 0.5f, Width - 1.5f, Height - 1.5f);

            // SV square with rounded clip
            GraphicsState st = g.Save();
            using (GraphicsPath clip = UiDraw.RoundedRect(_svRect, S(8)))
            {
                g.SetClip(clip);
                if (_svBmp != null) g.DrawImage(_svBmp, _svRect);
            }
            g.Restore(st);

            // SV reticle
            float rx = _svRect.X + _s * _svRect.Width;
            float ry = _svRect.Y + (1f - _v) * _svRect.Height;
            using (Pen outer = new Pen(Color.Black, 2.5f))
            using (Pen inner = new Pen(Color.White, 1.8f))
            {
                g.DrawEllipse(outer, rx - S(6), ry - S(6), S(12), S(12));
                g.DrawEllipse(inner, rx - S(6), ry - S(6), S(12), S(12));
            }

            // Hue pill bar
            st = g.Save();
            using (GraphicsPath clip = UiDraw.RoundedRect(_hueRect, _hueRect.Height * 0.5f))
            {
                g.SetClip(clip);
                if (_hueBmp != null) g.DrawImage(_hueBmp, _hueRect);
            }
            g.Restore(st);

            float hx = _hueRect.X + (_h / 360f) * _hueRect.Width;
            float hy = _hueRect.Y + _hueRect.Height * 0.5f;
            using (SolidBrush hb = new SolidBrush(Color.White))
            using (Pen hp = new Pen(Color.FromArgb(40, 40, 46), 1.5f))
            {
                g.FillEllipse(hb, hx - S(7), hy - S(7), S(14), S(14));
                g.DrawEllipse(hp, hx - S(7), hy - S(7), S(14), S(14));
            }

            // Preset swatches
            for (int i = 0; i < Presets.Length; i++)
            {
                using (SolidBrush sb = new SolidBrush(Presets[i]))
                using (Pen sp = new Pen(_p.CardBorder, 1f))
                {
                    g.FillEllipse(sb, _presetRects[i]);
                    g.DrawEllipse(sp, _presetRects[i]);
                }
            }

            // Current color preview + HEX pill background
            Color current = HsvToRgb(_h, _s, _v);
            Rectangle curSw = new Rectangle(S(14), S(230), S(26), S(24));
            using (GraphicsPath cp = UiDraw.RoundedRect(curSw, S(6)))
            using (SolidBrush cb = new SolidBrush(current))
            using (Pen cpen = new Pen(_p.CardBorder, 1f))
            {
                g.FillPath(cb, cp);
                g.DrawPath(cpen, cp);
            }

            Rectangle hexBg = new Rectangle(S(48), S(229), S(104), S(26));
            using (GraphicsPath hp = UiDraw.RoundedRect(hexBg, S(7)))
            using (SolidBrush hb = new SolidBrush(_p.ControlBg))
            using (Pen hpen = new Pen(_p.CardBorder, 1f))
            {
                g.FillPath(hb, hp);
                g.DrawPath(hpen, hp);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_svBmp != null) { _svBmp.Dispose(); _svBmp = null; }
                if (_hueBmp != null) { _hueBmp.Dispose(); _hueBmp = null; }
            }
            base.Dispose(disposing);
        }

        private static string ColorToHex(Color c)
        {
            return "#" + c.R.ToString("X2") + c.G.ToString("X2") + c.B.ToString("X2");
        }

        private static void RgbToHsv(Color c, out float h, out float s, out float v)
        {
            float r = c.R / 255f, g = c.G / 255f, b = c.B / 255f;
            float max = Math.Max(r, Math.Max(g, b));
            float min = Math.Min(r, Math.Min(g, b));
            float delta = max - min;
            h = 0f;
            if (delta > 0.0001f)
            {
                if (max == r) h = 60f * (((g - b) / delta) % 6f);
                else if (max == g) h = 60f * (((b - r) / delta) + 2f);
                else h = 60f * (((r - g) / delta) + 4f);
                if (h < 0f) h += 360f;
            }
            s = (max <= 0.0001f) ? 0f : (delta / max);
            v = max;
        }

        private static Color HsvToRgb(float h, float s, float v)
        {
            float c = v * s;
            float x = c * (1f - Math.Abs(((h / 60f) % 2f) - 1f));
            float m = v - c;
            float r = 0, g = 0, b = 0;
            if (h < 60f) { r = c; g = x; }
            else if (h < 120f) { r = x; g = c; }
            else if (h < 180f) { g = c; b = x; }
            else if (h < 240f) { g = x; b = c; }
            else if (h < 300f) { r = x; b = c; }
            else { r = c; b = x; }
            return Color.FromArgb(255,
                (int)Settings.Clamp((r + m) * 255f, 0f, 255f),
                (int)Settings.Clamp((g + m) * 255f, 0f, 255f),
                (int)Settings.Clamp((b + m) * 255f, 0f, 255f));
        }
    }
}
