using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace DesktopIconToggle
{
    /// <summary>Карточка с закруглёнными углами на тёмном фоне.</summary>
    public class CardPanel : Panel
    {
        public int CornerRadius { get; set; } = 12;

        public CardPanel()
        {
            SetStyle(ControlStyles.UserPaint |
                     ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw, true);
            BackColor = Theme.ContentBg;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BackColor);

            var rect = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
            using (var path = Theme.RoundRect(rect, CornerRadius))
            {
                using (var brush = new SolidBrush(Theme.CardBg))
                    g.FillPath(brush, path);
                using (var pen = new Pen(Theme.CardBorder, 1f))
                    g.DrawPath(pen, path);
            }
        }
    }

    /// <summary>Боковая панель с нейтральным серым градиентом.</summary>
    public class SidebarPanel : Panel
    {
        public SidebarPanel()
        {
            SetStyle(ControlStyles.UserPaint |
                     ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Theme.SidebarTop;
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            var rect = new Rectangle(0, 0, Math.Max(1, Width), Math.Max(1, Height));
            using (var brush = new LinearGradientBrush(rect, Theme.SidebarTop, Theme.SidebarBottom, 90f))
                e.Graphics.FillRectangle(brush, rect);

            // мягкий нейтральный свет в верхней части панели
            using (var glow = new GraphicsPath())
            {
                glow.AddEllipse(-70, -160, Width + 140, 260);
                using (var pgb = new PathGradientBrush(glow))
                {
                    pgb.CenterColor = Color.FromArgb(16, 255, 255, 255);
                    pgb.SurroundColors = new[] { Color.FromArgb(0, 255, 255, 255) };
                    e.Graphics.FillPath(pgb, glow);
                }
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (var pen = new Pen(Theme.SidebarBorder, 1f))
                e.Graphics.DrawLine(pen, Width - 1, 0, Width - 1, Height);
        }
    }

    /// <summary>Переключатель (тумблер) в нейтральном сером стиле.</summary>
    public class ToggleSwitch : Control
    {
        private bool _checked;
        private bool _hover;

        public event EventHandler CheckedChanged;

        public bool Checked
        {
            get { return _checked; }
            set
            {
                if (_checked == value) return;
                _checked = value;
                Invalidate();
                var handler = CheckedChanged;
                if (handler != null) handler(this, EventArgs.Empty);
            }
        }

        public ToggleSwitch()
        {
            SetStyle(ControlStyles.UserPaint |
                     ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw |
                     ControlStyles.Selectable |
                     ControlStyles.SupportsTransparentBackColor, true);
            Size = new Size(44, 24);
            BackColor = Theme.CardBg;
            Cursor = Cursors.Hand;
            TabStop = true;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.Clear(BackColor);

            if (Focused)
            {
                using (var halo = Theme.RoundRect(new RectangleF(0.75f, 0.75f, Width - 1.5f, Height - 1.5f), (Height - 1.5f) / 2f))
                using (var pen = new Pen(Color.FromArgb(150, Theme.Accent), 1.4f))
                    g.DrawPath(pen, halo);
            }

            var track = new RectangleF(3f, 3f, Width - 6f, Height - 6f);
            float radius = track.Height / 2f;
            using (var path = Theme.RoundRect(track, radius))
            {
                if (_checked)
                {
                    using (var brush = new LinearGradientBrush(new RectangleF(0, 0, Width, Height),
                               _hover ? Theme.AccentBright : Theme.Accent, Theme.Accent2, 0f))
                        g.FillPath(brush, path);
                }
                else
                {
                    using (var brush = new SolidBrush(_hover ? Color.FromArgb(72, 72, 80) : Theme.ToggleOff))
                        g.FillPath(brush, path);
                    using (var pen = new Pen(Color.FromArgb(84, 84, 94), 1f))
                        g.DrawPath(pen, path);
                }
            }

            float d = track.Height - 4f;
            float x = _checked ? track.Right - 2f - d : track.X + 2f;
            float y = track.Y + 2f;

            using (var shadow = new SolidBrush(Color.FromArgb(70, 0, 0, 0)))
                g.FillEllipse(shadow, x - 0.5f, y + 1f, d + 1f, d + 1f);
            using (var thumb = new SolidBrush(_checked ? Color.FromArgb(26, 26, 29) : Color.FromArgb(214, 214, 220)))
                g.FillEllipse(thumb, x, y, d, d);
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            _hover = true;
            Invalidate();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _hover = false;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnClick(EventArgs e)
        {
            Focus();
            Checked = !Checked;
            base.OnClick(e);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter)
            {
                Checked = !Checked;
                e.Handled = true;
                e.SuppressKeyPress = true;
                return;
            }
            base.OnKeyDown(e);
        }

        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
    }

    public enum NavIconKind
    {
        Sliders,
        Bolt,
        Info
    }

    /// <summary>Пункт бокового меню с векторной иконкой.</summary>
    public class NavButton : Control
    {
        private bool _selected;
        private bool _hover;

        public NavIconKind IconKind { get; set; }

        public bool Selected
        {
            get { return _selected; }
            set
            {
                if (_selected == value) return;
                _selected = value;
                Invalidate();
            }
        }

        public NavButton()
        {
            SetStyle(ControlStyles.UserPaint |
                     ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw |
                     ControlStyles.Selectable |
                     ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Font = Theme.FontNav;
            Cursor = Cursors.Hand;
            TabStop = true;
            Size = new Size(146, 36);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            base.OnPaintBackground(e);

            var rect = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
            using (var path = Theme.RoundRect(rect, 9f))
            {
                if (_selected)
                {
                    using (var brush = new SolidBrush(Color.FromArgb(34, 255, 255, 255)))
                        g.FillPath(brush, path);
                    using (var pen = new Pen(Color.FromArgb(46, 255, 255, 255), 1f))
                        g.DrawPath(pen, path);
                }
                else if (_hover)
                {
                    using (var brush = new SolidBrush(Color.FromArgb(16, 255, 255, 255)))
                        g.FillPath(brush, path);
                }

                if (Focused && !_selected)
                {
                    using (var pen = new Pen(Color.FromArgb(110, Theme.Accent), 1f))
                        g.DrawPath(pen, path);
                }
            }

            Color iconColor = _selected ? Theme.AccentBright : _hover ? Theme.Text : Theme.TextMuted;
            DrawIcon(g, new PointF(13f, (Height - 16f) / 2f), iconColor);

            Color textColor = _selected ? Theme.Text : _hover ? Theme.TextSoft : Theme.TextMuted;
            var textRect = new Rectangle(36, 0, Width - 42, Height);
            TextRenderer.DrawText(g, Text, _selected ? Theme.FontNavSelected : Theme.FontNav, textRect, textColor,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
        }

        private void DrawIcon(Graphics g, PointF o, Color color)
        {
            using (var pen = new Pen(color, 1.5f))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                pen.LineJoin = LineJoin.Round;

                if (IconKind == NavIconKind.Sliders)
                {
                    float[] knobX = { 4.3f, 10.6f, 6.2f };
                    for (int i = 0; i < 3; i++)
                    {
                        float y = o.Y + 2.2f + i * 5.8f;
                        float kx = o.X + knobX[i];
                        g.DrawLine(pen, o.X + 0.8f, y, kx - 3.2f, y);
                        g.DrawLine(pen, kx + 3.2f, y, o.X + 15.2f, y);
                        using (var brush = new SolidBrush(color))
                            g.FillEllipse(brush, kx - 2.1f, y - 2.1f, 4.2f, 4.2f);
                    }
                }
                else if (IconKind == NavIconKind.Bolt)
                {
                    var pts = new[]
                    {
                        new PointF(o.X + 9.2f, o.Y + 1.2f),
                        new PointF(o.X + 3.0f, o.Y + 9.2f),
                        new PointF(o.X + 7.6f, o.Y + 9.2f),
                        new PointF(o.X + 6.2f, o.Y + 14.8f),
                        new PointF(o.X + 13.0f, o.Y + 6.6f),
                        new PointF(o.X + 8.4f, o.Y + 6.6f)
                    };
                    g.DrawPolygon(pen, pts);
                }
                else
                {
                    g.DrawEllipse(pen, o.X + 1.2f, o.Y + 1.2f, 13.6f, 13.6f);
                    g.DrawLine(pen, o.X + 8f, o.Y + 7.2f, o.X + 8f, o.Y + 11.4f);
                    using (var brush = new SolidBrush(color))
                        g.FillEllipse(brush, o.X + 6.9f, o.Y + 3.8f, 2.2f, 2.2f);
                }
            }
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter)
            {
                OnClick(EventArgs.Empty);
                e.Handled = true;
                e.SuppressKeyPress = true;
                return;
            }
            base.OnKeyDown(e);
        }
    }

    /// <summary>Карточка выбора режима автозапуска (с радиокнопкой).</summary>
    public class OptionCard : Control
    {
        private bool _selected;
        private bool _hover;

        public string Title { get; set; }
        public string Description { get; set; }

        public event EventHandler CardClicked;

        public bool Selected
        {
            get { return _selected; }
            set
            {
                if (_selected == value) return;
                _selected = value;
                Invalidate();
            }
        }

        public OptionCard()
        {
            SetStyle(ControlStyles.UserPaint |
                     ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw |
                     ControlStyles.Selectable, true);
            BackColor = Theme.CardBg;
            Cursor = Cursors.Hand;
            TabStop = true;
            Font = Theme.FontOptionTitle;
            Size = new Size(222, 86);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.Clear(BackColor);

            bool enabled = Enabled;
            bool selected = enabled && _selected;
            bool hover = enabled && _hover;

            Color fill = selected ? Color.FromArgb(43, 43, 48)
                : hover ? Theme.CardBgHover
                : Color.FromArgb(27, 27, 30);
            Color border = selected ? Theme.Accent
                : hover ? Theme.CardBorderHover
                : Theme.CardBorder;

            var rect = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
            using (var path = Theme.RoundRect(rect, 10f))
            {
                using (var brush = new SolidBrush(fill))
                    g.FillPath(brush, path);
                using (var pen = new Pen(border, selected ? 1.5f : 1f))
                    g.DrawPath(pen, path);
            }

            // Радиокнопка
            float cx = 22f, cy = 23f;
            using (var pen = new Pen(selected ? Theme.Accent : (enabled ? Color.FromArgb(110, 110, 120) : Color.FromArgb(64, 64, 72)), 1.5f))
                g.DrawEllipse(pen, cx - 7f, cy - 7f, 14f, 14f);
            if (selected)
            {
                using (var brush = new SolidBrush(Theme.AccentBright))
                    g.FillEllipse(brush, cx - 3.4f, cy - 3.4f, 6.8f, 6.8f);
            }

            Color titleColor = enabled ? (selected ? Theme.Text : Theme.TextSoft) : Theme.TextDim;
            Color descColor = enabled ? Theme.TextMuted : Color.FromArgb(86, 86, 94);

            var titleRect = new Rectangle(40, 13, Width - 52, 20);
            TextRenderer.DrawText(g, Title ?? "", Theme.FontOptionTitle, titleRect, titleColor,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);

            var descRect = new Rectangle(40, 35, Width - 52, Height - 43);
            TextRenderer.DrawText(g, Description ?? "", Theme.FontOptionDesc, descRect, descColor,
                TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.WordBreak | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnEnabledChanged(EventArgs e) { _hover = false; Invalidate(); base.OnEnabledChanged(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

        protected override void OnClick(EventArgs e)
        {
            Focus();
            var handler = CardClicked;
            if (handler != null) handler(this, EventArgs.Empty);
            base.OnClick(e);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter)
            {
                var handler = CardClicked;
                if (handler != null) handler(this, EventArgs.Empty);
                e.Handled = true;
                e.SuppressKeyPress = true;
                return;
            }
            base.OnKeyDown(e);
        }
    }

    /// <summary>Переключаемая плашка монитора (выбран — значки и панель задач на нём скрываются).</summary>
    public class MonitorChip : Control
    {
        private bool _selected;
        private bool _hover;

        public string DeviceName { get; set; }
        public string Title { get; set; }
        public string Subtitle { get; set; }

        public event EventHandler ChipClicked;

        public bool Selected
        {
            get { return _selected; }
            set
            {
                if (_selected == value) return;
                _selected = value;
                Invalidate();
            }
        }

        public MonitorChip()
        {
            SetStyle(ControlStyles.UserPaint |
                     ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw |
                     ControlStyles.Selectable, true);
            BackColor = Theme.CardBg;
            Cursor = Cursors.Hand;
            TabStop = true;
            Size = new Size(223, 38);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.Clear(BackColor);

            Color fill = _selected ? Color.FromArgb(43, 43, 48) : (_hover ? Theme.CardBgHover : Color.FromArgb(27, 27, 30));
            Color border = _selected ? Theme.Accent : (_hover ? Theme.CardBorderHover : Theme.CardBorder);

            var rect = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
            using (var path = Theme.RoundRect(rect, 9f))
            {
                using (var brush = new SolidBrush(fill))
                    g.FillPath(brush, path);
                using (var pen = new Pen(border, _selected ? 1.4f : 1f))
                    g.DrawPath(pen, path);
            }

            // Флажок
            var box = new RectangleF(11f, (Height - 14f) / 2f, 14f, 14f);
            using (var boxPath = Theme.RoundRect(box, 4f))
            {
                if (_selected)
                {
                    using (var brush = new SolidBrush(Theme.AccentBright))
                        g.FillPath(brush, boxPath);
                    using (var pen = new Pen(Color.FromArgb(28, 28, 32), 1.8f))
                    {
                        pen.StartCap = LineCap.Round;
                        pen.EndCap = LineCap.Round;
                        pen.LineJoin = LineJoin.Round;
                        g.DrawLines(pen, new[]
                        {
                            new PointF(box.X + 3.1f, box.Y + 7.3f),
                            new PointF(box.X + 5.9f, box.Y + 10.1f),
                            new PointF(box.X + 11.0f, box.Y + 4.4f)
                        });
                    }
                }
                else
                {
                    using (var pen = new Pen(Color.FromArgb(110, 110, 120), 1.3f))
                        g.DrawPath(pen, boxPath);
                }
            }

            var titleRect = new Rectangle(32, 4, Width - 40, 16);
            TextRenderer.DrawText(g, Title ?? "", Theme.FontChipTitle, titleRect, _selected ? Theme.Text : Theme.TextSoft,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);

            var subRect = new Rectangle(32, 20, Width - 40, 13);
            TextRenderer.DrawText(g, Subtitle ?? "", Theme.FontChipSub, subRect, Theme.TextMuted,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

        protected override void OnClick(EventArgs e)
        {
            Focus();
            var handler = ChipClicked;
            if (handler != null) handler(this, EventArgs.Empty);
            base.OnClick(e);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter)
            {
                var handler = ChipClicked;
                if (handler != null) handler(this, EventArgs.Empty);
                e.Handled = true;
                e.SuppressKeyPress = true;
                return;
            }
            base.OnKeyDown(e);
        }
    }

    /// <summary>Кнопка закрытия окна настроек.</summary>
    public class CloseButton : Control
    {
        private bool _hover;
        private bool _pressed;

        public CloseButton()
        {
            SetStyle(ControlStyles.UserPaint |
                     ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw, true);
            BackColor = Theme.ContentBg;
            Size = new Size(28, 28);
            Cursor = Cursors.Hand;
            TabStop = false;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.Clear(BackColor);

            if (_hover || _pressed)
            {
                using (var path = Theme.RoundRect(new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f), 7f))
                {
                    using (var brush = new SolidBrush(_pressed ? Color.FromArgb(58, 58, 66) : Color.FromArgb(46, 46, 52)))
                        g.FillPath(brush, path);
                    using (var pen = new Pen(Color.FromArgb(84, 84, 94), 1f))
                        g.DrawPath(pen, path);
                }
            }

            using (var pen = new Pen(_hover || _pressed ? Theme.Text : Theme.TextMuted, 1.7f))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                float c = Width / 2f;
                g.DrawLine(pen, c - 4.5f, c - 4.5f, c + 4.5f, c + 4.5f);
                g.DrawLine(pen, c + 4.5f, c - 4.5f, c - 4.5f, c + 4.5f);
            }
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; _pressed = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { _pressed = true; Invalidate(); } base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { _pressed = false; Invalidate(); base.OnMouseUp(e); }
    }
}
