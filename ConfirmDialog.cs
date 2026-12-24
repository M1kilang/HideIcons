using System;
using System.Drawing;
using System.Windows.Forms;

namespace DesktopIconToggle
{
    /// <summary>Небольшой поясняющий диалог в стиле окна настроек (без стандартной рамки).</summary>
    public class ConfirmDialog : Form
    {
        private const int DialogWidth = 440;
        private const int Pad = 22;

        public ConfirmDialog(string title, string intro, string[] bullets, string primaryText, string secondaryText)
        {
            SetStyle(ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.UserPaint |
                     ControlStyles.ResizeRedraw, true);

            AutoScaleDimensions = new SizeF(96f, 96f);
            AutoScaleMode = AutoScaleMode.Dpi;
            Text = title;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            MaximizeBox = false;
            MinimizeBox = false;
            KeyPreview = true;
            BackColor = Theme.ContentBg;
            ForeColor = Theme.Text;
            Font = Theme.FontBody;
            DoubleBuffered = true;

            int textWidth = DialogWidth - Pad * 2;
            int y = 18;

            var lblTitle = Theme.MakeLabel(title, Pad, y, textWidth - 30, 26, Theme.FontDialogTitle, Theme.Text, Theme.ContentBg);
            y += 34;

            var lblIntro = new Label
            {
                Text = intro,
                Location = new Point(Pad, y),
                Size = new Size(textWidth, 10),
                Font = Theme.FontDialogBody,
                ForeColor = Theme.TextSoft,
                BackColor = Theme.ContentBg,
                AutoSize = false,
                UseMnemonic = false
            };
            int introHeight = MeasureHeight(intro, Theme.FontDialogBody, textWidth);
            lblIntro.Size = new Size(textWidth, introHeight);
            y += introHeight + 12;

            int bulletX = Pad + 12;
            int bulletWidth = textWidth - 12;
            if (bullets != null)
            {
                foreach (string bullet in bullets)
                {
                    if (string.IsNullOrEmpty(bullet)) continue;
                    int bulletHeight = MeasureHeight(bullet, Theme.FontDialogSmall, bulletWidth);
                    var dot = Theme.MakeLabel("•", Pad, y, 12, 18, Theme.FontDialogSmall, Theme.Accent, Theme.ContentBg, ContentAlignment.TopLeft);
                    var lbl = new Label
                    {
                        Text = bullet,
                        Location = new Point(bulletX, y),
                        Size = new Size(bulletWidth, bulletHeight),
                        Font = Theme.FontDialogSmall,
                        ForeColor = Theme.TextMuted,
                        BackColor = Theme.ContentBg,
                        AutoSize = false,
                        UseMnemonic = false
                    };
                    Controls.Add(dot);
                    Controls.Add(lbl);
                    y += bulletHeight + 6;
                }
            }

            y += 8;
            const int buttonHeight = 34;
            int secondaryWidth = 170;
            int primaryWidth = 204;

            var btnPrimary = new RoundedButton
            {
                Text = primaryText,
                Primary = true,
                Location = new Point(DialogWidth - Pad - primaryWidth, y),
                Size = new Size(primaryWidth, buttonHeight),
                CornerRadius = 8,
                BackColor = Theme.ContentBg,
                DialogResult = DialogResult.OK
            };
            var btnSecondary = new RoundedButton
            {
                Text = secondaryText,
                Location = new Point(Pad, y),
                Size = new Size(secondaryWidth, buttonHeight),
                CornerRadius = 8,
                BackColor = Theme.ContentBg,
                DialogResult = DialogResult.Cancel
            };
            var btnClose = new CloseButton
            {
                Location = new Point(DialogWidth - Pad - 28 + 4, 14),
                BackColor = Theme.ContentBg
            };
            btnClose.Click += delegate
            {
                DialogResult = DialogResult.Cancel;
                Close();
            };

            Controls.Add(lblTitle);
            Controls.Add(lblIntro);
            Controls.Add(btnSecondary);
            Controls.Add(btnPrimary);
            Controls.Add(btnClose);

            AcceptButton = btnPrimary;
            CancelButton = btnSecondary;
            ClientSize = new Size(DialogWidth, y + buttonHeight + 20);

            MouseDown += OnDialogMouseDown;
            lblTitle.MouseDown += OnDialogMouseDown;
            lblIntro.MouseDown += OnDialogMouseDown;
        }

        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.ClassStyle |= 0x20000; // CS_DROPSHADOW
                return cp;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            UpdateWindowRegion();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            UpdateWindowRegion();
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            e.Graphics.Clear(Theme.ContentBg);
        }

        private void UpdateWindowRegion()
        {
            if (Width <= 0 || Height <= 0) return;
            using (var path = Theme.RoundRect(new RectangleF(0, 0, Width, Height), 14f))
            {
                Region old = Region;
                Region = new Region(path);
                if (old != null) old.Dispose();
            }
        }

        private void OnDialogMouseDown(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            NativeMethods.ReleaseCapture();
            NativeMethods.SendMessage(Handle, NativeMethods.WM_NCLBUTTONDOWN, (IntPtr)NativeMethods.HTCAPTION, IntPtr.Zero);
        }

        private static int MeasureHeight(string text, Font font, int width)
        {
            Size measured = TextRenderer.MeasureText(text, font, new Size(Math.Max(20, width), int.MaxValue),
                TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
            return measured.Height + 2;
        }
    }
}
