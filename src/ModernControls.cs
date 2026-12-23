using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace CursorFlowApp
{
    internal static class UiDraw
    {
        public static GraphicsPath RoundedRect(RectangleF r, float radius)
        {
            GraphicsPath p = new GraphicsPath();
            float d = radius * 2f;
            if (d > r.Width) d = r.Width;
            if (d > r.Height) d = r.Height;
            if (d <= 0.5f)
            {
                p.AddRectangle(r);
                return p;
            }
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }
    }

    internal class RoundedCard : Panel
    {
        public ThemePalette Palette = ThemePalette.ForMode(ThemeMode.SteamPulse);
        public float Radius = 14f;
        public bool IsPreview = false;

        public RoundedCard()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            if (Parent != null)
            {
                using (SolidBrush bg = new SolidBrush(Parent.BackColor))
                    e.Graphics.FillRectangle(bg, ClientRectangle);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            RectangleF r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using (GraphicsPath path = UiDraw.RoundedRect(r, Radius))
            using (SolidBrush fill = new SolidBrush(IsPreview ? Palette.PreviewBg : Palette.CardBg))
            using (Pen border = new Pen(Palette.CardBorder, 1f))
            {
                g.FillPath(fill, path);
                g.DrawPath(border, path);
            }
        }
    }

    internal class PillToggle : Control
    {
        private bool _checked;
        private bool _hover;
        public ThemePalette Palette = ThemePalette.ForMode(ThemeMode.SteamPulse);
        public event EventHandler CheckedChanged;

        public bool Checked
        {
            get { return _checked; }
            set
            {
                if (_checked == value) return;
                _checked = value;
                Invalidate();
                if (CheckedChanged != null) CheckedChanged(this, EventArgs.Empty);
            }
        }

        public PillToggle()
        {
            DoubleBuffered = true;
            Cursor = Cursors.Hand;
            Size = new Size(44, 24);
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnClick(EventArgs e) { Checked = !Checked; base.OnClick(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float h = Height - 2f;
            float w = Width - 2f;
            RectangleF track = new RectangleF(1f, 1f, w, h);
            Color fillCol = _checked ? (_hover ? Palette.AccentHover : Palette.Accent) : (_hover ? Palette.ControlHover : Palette.TrackBg);
            using (GraphicsPath path = UiDraw.RoundedRect(track, h * 0.5f))
            using (SolidBrush b = new SolidBrush(fillCol))
            {
                g.FillPath(b, path);
            }

            float pad = 3f;
            float knob = h - pad * 2f;
            float kx = _checked ? (w - knob - pad + 1f) : (pad + 1f);
            float ky = pad + 1f;
            Color knobColor = _checked ? Palette.AccentText : Color.White;
            using (SolidBrush kb = new SolidBrush(knobColor))
            {
                g.FillEllipse(kb, kx, ky, knob, knob);
            }
        }
    }

    internal class PillSlider : Control
    {
        private float _min = 0f;
        private float _max = 100f;
        private float _value = 50f;
        private bool _dragging = false;
        private bool _hover = false;

        public ThemePalette Palette = ThemePalette.ForMode(ThemeMode.SteamPulse);
        public event EventHandler ValueChanged;

        public float Minimum { get { return _min; } set { _min = value; Invalidate(); } }
        public float Maximum { get { return _max; } set { _max = value; Invalidate(); } }
        public float Value
        {
            get { return _value; }
            set
            {
                float clamped = Settings.Clamp(value, _min, _max);
                if (Math.Abs(_value - clamped) < 0.0001f) return;
                _value = clamped;
                Invalidate();
                if (ValueChanged != null) ValueChanged(this, EventArgs.Empty);
            }
        }

        public PillSlider()
        {
            DoubleBuffered = true;
            Cursor = Cursors.Hand;
            Size = new Size(200, 26);
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
        }

        private void UpdateFromMouse(int x)
        {
            float pad = 9f;
            float usable = Math.Max(1f, Width - pad * 2f);
            float t = Settings.Clamp((x - pad) / usable, 0f, 1f);
            Value = _min + t * (_max - _min);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && Enabled)
            {
                _dragging = true;
                UpdateFromMouse(e.X);
                Invalidate();
            }
            base.OnMouseDown(e);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (_dragging && Enabled) UpdateFromMouse(e.X);
            base.OnMouseMove(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            _dragging = false;
            Invalidate();
            base.OnMouseUp(e);
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            float pad = 9f;
            float cy = Height * 0.5f;
            float trackH = 5f;
            float usable = Math.Max(1f, Width - pad * 2f);
            float t = (_max > _min) ? Settings.Clamp((_value - _min) / (_max - _min), 0f, 1f) : 0f;
            float thumbX = pad + t * usable;

            RectangleF bgTrack = new RectangleF(pad, cy - trackH * 0.5f, usable, trackH);
            using (GraphicsPath p = UiDraw.RoundedRect(bgTrack, trackH * 0.5f))
            using (SolidBrush b = new SolidBrush(Palette.TrackBg))
                g.FillPath(b, p);

            if (thumbX > pad + 1f)
            {
                Color accent = Enabled ? Palette.Accent : Palette.TextSecondary;
                RectangleF fgTrack = new RectangleF(pad, cy - trackH * 0.5f, thumbX - pad, trackH);
                using (GraphicsPath p = UiDraw.RoundedRect(fgTrack, trackH * 0.5f))
                using (SolidBrush b = new SolidBrush(accent))
                    g.FillPath(b, p);
            }

            if ((_hover || _dragging) && Enabled)
            {
                using (SolidBrush halo = new SolidBrush(Palette.AccentSoft))
                    g.FillEllipse(halo, thumbX - 10f, cy - 10f, 20f, 20f);
            }

            float r = _dragging ? 7.5f : 6.5f;
            using (SolidBrush tb = new SolidBrush(Enabled ? (Palette.Accent.GetBrightness() > 0.85f ? Palette.WindowBg : Color.White) : Palette.TextSecondary))
            using (Pen tp = new Pen(Enabled ? Palette.Accent : Palette.CardBorder, 1.8f))
            {
                g.FillEllipse(tb, thumbX - r, cy - r, r * 2f, r * 2f);
                g.DrawEllipse(tp, thumbX - r, cy - r, r * 2f, r * 2f);
            }
        }
    }

    internal class PillButton : Control
    {
        private bool _hover = false;
        private bool _down = false;
        public ThemePalette Palette = ThemePalette.ForMode(ThemeMode.SteamPulse);
        public bool IsPrimary = false;
        public Color? SwatchColor = null;
        public float Radius = 9f;

        public PillButton()
        {
            DoubleBuffered = true;
            Cursor = Cursors.Hand;
            Size = new Size(110, 32);
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; _down = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { _down = true; Invalidate(); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { _down = false; Invalidate(); base.OnMouseUp(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            RectangleF r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            Color bg = IsPrimary
                ? (_hover ? Palette.AccentHover : Palette.Accent)
                : (_down ? Palette.TrackBg : (_hover ? Palette.ControlHover : Palette.ControlBg));
            Color fg = IsPrimary ? Palette.AccentText : Palette.TextPrimary;

            using (GraphicsPath path = UiDraw.RoundedRect(r, Radius))
            using (SolidBrush b = new SolidBrush(bg))
            {
                g.FillPath(b, path);
                if (!IsPrimary)
                {
                    using (Pen pen = new Pen(Palette.CardBorder, 1f))
                        g.DrawPath(pen, path);
                }
            }

            if (SwatchColor.HasValue)
            {
                float d = 14f;
                float sx = 10f;
                float sy = (Height - d) * 0.5f;
                using (SolidBrush sb = new SolidBrush(SwatchColor.Value))
                using (Pen sp = new Pen(Palette.CardBorder, 1f))
                {
                    g.FillEllipse(sb, sx, sy, d, d);
                    g.DrawEllipse(sp, sx, sy, d, d);
                }
                RectangleF textRect = new RectangleF(28f, -1f, Width - 34f, Height);
                using (SolidBrush tb = new SolidBrush(fg))
                using (StringFormat sf = new StringFormat(StringFormat.GenericTypographic) { Alignment = StringAlignment.Near, LineAlignment = StringAlignment.Center })
                    g.DrawString(Text, Font, tb, textRect, sf);
            }
            else
            {
                RectangleF tr = new RectangleF(r.X, r.Y - 1f, r.Width, r.Height);
                using (SolidBrush tb = new SolidBrush(fg))
                using (StringFormat sf = new StringFormat(StringFormat.GenericTypographic) { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                    g.DrawString(Text, Font, tb, tr, sf);
            }
        }
    }

    internal class PillTabs : Control
    {
        public ThemePalette Palette = ThemePalette.ForMode(ThemeMode.SteamPulse);
        private string[] _items = new string[0];
        private int _selectedIndex = 0;
        private int _hoverIndex = -1;

        public event EventHandler SelectedIndexChanged;

        public string[] Items
        {
            get { return _items; }
            set { _items = value ?? new string[0]; Invalidate(); }
        }

        public int SelectedIndex
        {
            get { return _selectedIndex; }
            set
            {
                if (_selectedIndex == value || value < 0 || value >= _items.Length) return;
                _selectedIndex = value;
                Invalidate();
                if (SelectedIndexChanged != null) SelectedIndexChanged(this, EventArgs.Empty);
            }
        }

        public PillTabs()
        {
            DoubleBuffered = true;
            Cursor = Cursors.Hand;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
        }

        private int HitTest(int x)
        {
            if (_items.Length == 0) return -1;
            float segW = (Width - 6f) / _items.Length;
            int idx = (int)((x - 3f) / segW);
            if (idx < 0) idx = 0;
            if (idx >= _items.Length) idx = _items.Length - 1;
            return idx;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int idx = HitTest(e.X);
            if (idx != _hoverIndex) { _hoverIndex = idx; Invalidate(); }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e) { _hoverIndex = -1; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                int idx = HitTest(e.X);
                if (idx >= 0) SelectedIndex = idx;
            }
            base.OnMouseDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            RectangleF outer = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using (GraphicsPath p = UiDraw.RoundedRect(outer, 11f))
            using (SolidBrush bg = new SolidBrush(Palette.CardBg))
            using (Pen border = new Pen(Palette.CardBorder, 1f))
            {
                g.FillPath(bg, p);
                g.DrawPath(border, p);
            }

            if (_items.Length == 0) return;
            float pad = 3f;
            float segW = (Width - pad * 2f) / _items.Length;
            for (int i = 0; i < _items.Length; i++)
            {
                RectangleF seg = new RectangleF(pad + i * segW, pad, segW, Height - pad * 2f);
                if (i == _selectedIndex)
                {
                    using (GraphicsPath sp = UiDraw.RoundedRect(seg, 8.5f))
                    using (SolidBrush ab = new SolidBrush(Palette.Accent))
                        g.FillPath(ab, sp);
                }
                else if (i == _hoverIndex)
                {
                    using (GraphicsPath sp = UiDraw.RoundedRect(seg, 8.5f))
                    using (SolidBrush hb = new SolidBrush(Palette.ControlHover))
                        g.FillPath(hb, sp);
                }

                Color fg = (i == _selectedIndex) ? Palette.AccentText : Palette.TextSecondary;
                RectangleF textSeg = new RectangleF(seg.X, seg.Y - 1f, seg.Width, seg.Height);
                using (SolidBrush tb = new SolidBrush(fg))
                using (StringFormat sf = new StringFormat(StringFormat.GenericTypographic) { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                {
                    g.DrawString(_items[i], Font, tb, textSeg, sf);
                }
            }
        }
    }

    internal class PillSelector : Control
    {
        public ThemePalette Palette = ThemePalette.ForMode(ThemeMode.SteamPulse);
        private string[] _items = new string[0];
        private int _selectedIndex = 0;
        private bool _hover = false;

        public event EventHandler SelectedIndexChanged;

        public string[] Items
        {
            get { return _items; }
            set
            {
                _items = value ?? new string[0];
                if (_selectedIndex >= _items.Length) _selectedIndex = 0;
                Invalidate();
            }
        }

        public int SelectedIndex
        {
            get { return _selectedIndex; }
            set
            {
                if (value < 0 || value >= _items.Length) return;
                if (_selectedIndex == value) return;
                _selectedIndex = value;
                Invalidate();
                if (SelectedIndexChanged != null) SelectedIndexChanged(this, EventArgs.Empty);
            }
        }

        public PillSelector()
        {
            DoubleBuffered = true;
            Cursor = Cursors.Hand;
            Size = new Size(210, 32);
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnClick(EventArgs e)
        {
            if (_items.Length == 0) return;
            ContextMenuStrip cms = new ContextMenuStrip();
            cms.Renderer = new ThemedMenuRenderer(Palette);
            cms.BackColor = Palette.CardBg;
            cms.ForeColor = Palette.TextPrimary;
            cms.Font = Font;
            for (int i = 0; i < _items.Length; i++)
            {
                int idx = i;
                ToolStripMenuItem item = new ToolStripMenuItem(_items[i]);
                item.Checked = (idx == _selectedIndex);
                item.ForeColor = Palette.TextPrimary;
                item.Click += delegate { SelectedIndex = idx; };
                cms.Items.Add(item);
            }
            Control owner = this;
            cms.Closed += delegate
            {
                if (owner.IsHandleCreated && !owner.IsDisposed)
                    owner.BeginInvoke(new Action(delegate { if (!cms.IsDisposed) cms.Dispose(); }));
            };
            cms.Show(this, new Point(0, Height + 2));
            base.OnClick(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            RectangleF r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using (GraphicsPath p = UiDraw.RoundedRect(r, 9f))
            using (SolidBrush bg = new SolidBrush(_hover ? Palette.ControlHover : Palette.ControlBg))
            using (Pen border = new Pen(Palette.CardBorder, 1f))
            {
                g.FillPath(bg, p);
                g.DrawPath(border, p);
            }

            string label = (_selectedIndex >= 0 && _selectedIndex < _items.Length) ? _items[_selectedIndex] : "";
            RectangleF tr = new RectangleF(12f, -1f, Width - 34f, Height);
            using (SolidBrush tb = new SolidBrush(Palette.TextPrimary))
            using (StringFormat sf = new StringFormat(StringFormat.GenericTypographic) { Alignment = StringAlignment.Near, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter })
                g.DrawString(label, Font, tb, tr, sf);

            // Chevron arrow
            float cx = Width - 16f;
            float cy = Height * 0.5f - 1f;
            using (Pen pen = new Pen(Palette.TextSecondary, 1.6f))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                g.DrawLine(pen, cx - 4f, cy - 2f, cx, cy + 2.5f);
                g.DrawLine(pen, cx, cy + 2.5f, cx + 4f, cy - 2f);
            }
        }
    }

    internal class ThemedMenuRenderer : ToolStripProfessionalRenderer
    {
        private readonly ThemePalette _p;
        public ThemedMenuRenderer(ThemePalette p) : base(new ThemedColorTable(p)) { _p = p; }
        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            Rectangle r = new Rectangle(4, 1, e.Item.Width - 8, e.Item.Height - 2);
            if (e.Item.Selected)
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (GraphicsPath path = UiDraw.RoundedRect(r, 6f))
                using (SolidBrush b = new SolidBrush(_p.Accent))
                    e.Graphics.FillPath(b, path);
                e.Item.ForeColor = _p.AccentText;
            }
            else
            {
                e.Item.ForeColor = _p.TextPrimary;
            }
        }
    }

    internal class ThemedColorTable : ProfessionalColorTable
    {
        private readonly ThemePalette _p;
        public ThemedColorTable(ThemePalette p) { _p = p; }
        public override Color ToolStripDropDownBackground { get { return _p.CardBg; } }
        public override Color MenuBorder { get { return _p.CardBorder; } }
        public override Color ImageMarginGradientBegin { get { return _p.CardBg; } }
        public override Color ImageMarginGradientMiddle { get { return _p.CardBg; } }
        public override Color ImageMarginGradientEnd { get { return _p.CardBg; } }
        public override Color SeparatorDark { get { return _p.CardBorder; } }
        public override Color SeparatorLight { get { return _p.CardBorder; } }
    }
}
