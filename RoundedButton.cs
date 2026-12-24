using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace DesktopIconToggle
{
    /// <summary>Кнопка со скруглёнными углами: основная (светло-серая) или вторичная (тёмная).</summary>
    public class RoundedButton : Button
    {
        public int CornerRadius { get; set; } = 8;
        public bool Primary { get; set; } = false;

        private bool _hover;
        private bool _pressed;

        public RoundedButton()
        {
            SetStyle(ControlStyles.UserPaint |
                     ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw, true);
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            FlatAppearance.MouseOverBackColor = Color.Transparent;
            FlatAppearance.MouseDownBackColor = Color.Transparent;
            UseVisualStyleBackColor = false;
            BackColor = Theme.ContentBg;
            ForeColor = Theme.Text;
            Font = Theme.FontButton;
            Cursor = Cursors.Hand;
            TabStop = true;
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
            _pressed = false;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left) { _pressed = true; Invalidate(); }
            base.OnMouseDown(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            _pressed = false;
            Invalidate();
            base.OnMouseUp(e);
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            Invalidate();
            base.OnEnabledChanged(e);
        }

        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.Clear(BackColor);

            var rect = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
            using (var path = Theme.RoundRect(rect, CornerRadius))
            {
                if (Primary)
                {
                    Color c1 = !Enabled ? Color.FromArgb(120, 120, 128)
                        : _pressed ? Color.FromArgb(198, 198, 206)
                        : _hover ? Color.FromArgb(252, 252, 253)
                        : Theme.AccentBright;
                    Color c2 = !Enabled ? Color.FromArgb(96, 96, 104)
                        : _pressed ? Color.FromArgb(174, 174, 184)
                        : _hover ? Color.FromArgb(228, 228, 234)
                        : Theme.Accent;
                    using (var brush = new LinearGradientBrush(new RectangleF(0, 0, Width, Height), c1, c2, 90f))
                        g.FillPath(brush, path);

                    // лёгкий блик сверху
                    using (var shine = new Pen(Color.FromArgb(60, 255, 255, 255), 1f))
                        g.DrawPath(shine, path);
                }
                else
                {
                    Color fill = _pressed ? Color.FromArgb(44, 44, 50) : _hover ? Theme.CardBgHover : Theme.CardBg;
                    using (var brush = new SolidBrush(fill))
                        g.FillPath(brush, path);
                    using (var pen = new Pen(_hover || _pressed ? Theme.CardBorderHover : Theme.CardBorder, 1f))
                        g.DrawPath(pen, path);
                }

                if (Focused && ShowFocusCues && Enabled)
                {
                    var inner = new RectangleF(2.5f, 2.5f, Width - 5f, Height - 5f);
                    using (var focusPath = Theme.RoundRect(inner, Math.Max(2f, CornerRadius - 2f)))
                    using (var pen = new Pen(Primary ? Color.FromArgb(90, 24, 24, 28) : Color.FromArgb(140, Theme.Accent), 1f))
                        g.DrawPath(pen, focusPath);
                }
            }

            Color textColor = !Enabled ? Theme.TextDim : (Primary ? Color.FromArgb(24, 24, 27) : Theme.Text);
            TextRenderer.DrawText(g, Text, Font, new Rectangle(0, 0, Width, Height), textColor,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
        }
    }
}
