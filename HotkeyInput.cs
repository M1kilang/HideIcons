using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace DesktopIconToggle
{
    /// <summary>Поле ввода горячей клавиши с поддержкой Ctrl / Alt / Shift / Win.</summary>
    public class HotkeyInput : Control
    {
        public const uint MOD_ALT = 0x0001;
        public const uint MOD_CONTROL = 0x0002;
        public const uint MOD_SHIFT = 0x0004;
        public const uint MOD_WIN = 0x0008;

        private const int VK_CONTROL = 0x11;
        private const int VK_SHIFT = 0x10;
        private const int VK_MENU = 0x12;
        private const int VK_LWIN = 0x5B;
        private const int VK_RWIN = 0x5C;

        public uint Modifiers { get; private set; }
        public uint Key { get; private set; }

        public event EventHandler HotkeyChanged;

        private uint _draftMods;
        private bool _hasDraft;
        private bool _error;
        private bool _hover;
        private readonly Timer _errorTimer;

        public bool HasHotkey
        {
            get { return Modifiers != 0 && Key != 0; }
        }

        public HotkeyInput()
        {
            SetStyle(ControlStyles.UserPaint |
                     ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw |
                     ControlStyles.Selectable, true);
            BackColor = Theme.CardBg;   // цвет фона карточки (для скруглённых углов поля)
            Font = Theme.FontInput;
            Cursor = Cursors.Hand;
            TabStop = true;
            Size = new Size(452, 36);

            _errorTimer = new Timer { Interval = 1500 };
            _errorTimer.Tick += delegate
            {
                _errorTimer.Stop();
                _error = false;
                Invalidate();
            };
        }

        public void SetHotkey(uint modifiers, uint key)
        {
            Modifiers = modifiers;
            Key = key;
            ResetDraft();
            _error = false;
            _errorTimer.Stop();
            Invalidate();
        }

        public void ClearHotkey()
        {
            Modifiers = 0;
            Key = 0;
            ResetDraft();
            _error = false;
            _errorTimer.Stop();
            Invalidate();
            RaiseChanged();
        }

        private void ResetDraft()
        {
            _draftMods = 0;
            _hasDraft = false;
        }

        private void RaiseChanged()
        {
            var handler = HotkeyChanged;
            if (handler != null) handler(this, EventArgs.Empty);
        }

        private static bool IsDown(int vk)
        {
            return (NativeMethods.GetAsyncKeyState(vk) & 0x8000) != 0;
        }

        public static bool IsWinDown()
        {
            return IsDown(VK_LWIN) || IsDown(VK_RWIN);
        }

        private static uint CurrentModifiers()
        {
            uint mods = 0;
            if (IsDown(VK_CONTROL)) mods |= MOD_CONTROL;
            if (IsDown(VK_MENU)) mods |= MOD_ALT;
            if (IsDown(VK_SHIFT)) mods |= MOD_SHIFT;
            if (IsWinDown()) mods |= MOD_WIN;
            return mods;
        }

        private static uint ModifiersFromArgs(KeyEventArgs e)
        {
            uint mods = 0;
            if (e.Control) mods |= MOD_CONTROL;
            if (e.Alt) mods |= MOD_ALT;
            if (e.Shift) mods |= MOD_SHIFT;
            if (IsWinDown()) mods |= MOD_WIN;
            return mods;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.Clear(BackColor);

            bool focused = Focused;
            Color border = _error ? Theme.Danger
                : focused ? Theme.Accent
                : _hover ? Theme.CardBorderHover
                : Theme.CardBorder;

            var rect = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
            using (var path = Theme.RoundRect(rect, 9f))
            {
                using (var fill = new LinearGradientBrush(new RectangleF(0, 0, Width, Height),
                           Theme.FieldBg, Color.FromArgb(27, 27, 30), 90f))
                    g.FillPath(fill, path);
                using (var pen = new Pen(border, focused || _error ? 1.6f : 1f))
                    g.DrawPath(pen, path);
            }

            string text;
            Color color;
            Font font;
            if (_error)
            {
                text = "Нужен модификатор: Ctrl, Alt, Shift или Win.";
                color = Theme.Warning;
                font = Theme.FontInput;
            }
            else if (_hasDraft)
            {
                string draft = FormatHotkey(_draftMods, 0);
                text = (string.IsNullOrEmpty(draft) ? "" : draft + " + ") + "…";
                color = Theme.AccentBright;
                font = Theme.FontInputBold;
            }
            else if (HasHotkey)
            {
                text = FormatHotkey(Modifiers, Key);
                color = Theme.Text;
                font = Theme.FontInputBold;
            }
            else
            {
                text = focused ? "Нажмите комбинацию…" : "Нажмите, чтобы задать комбинацию…";
                color = Theme.TextMuted;
                font = Theme.FontInput;
            }

            TextRenderer.DrawText(g, text, font, new Rectangle(10, 0, Width - 20, Height), color,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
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

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (!Focused) Focus();
            base.OnMouseDown(e);
        }

        protected override void OnGotFocus(EventArgs e)
        {
            _error = false;
            ResetDraft();
            Invalidate();
            base.OnGotFocus(e);
        }

        protected override void OnLostFocus(EventArgs e)
        {
            _error = false;
            _errorTimer.Stop();
            ResetDraft();
            Invalidate();
            base.OnLostFocus(e);
        }

        private static bool IsModifierKey(Keys k)
        {
            return k == Keys.ControlKey || k == Keys.LControlKey || k == Keys.RControlKey ||
                   k == Keys.Menu || k == Keys.LMenu || k == Keys.RMenu ||
                   k == Keys.ShiftKey || k == Keys.LShiftKey || k == Keys.RShiftKey ||
                   k == Keys.LWin || k == Keys.RWin;
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            Keys k = e.KeyCode;

            if (k == Keys.Escape)
            {
                ResetDraft();
                _error = false;
                Invalidate();
                e.Handled = false; // Escape обрабатывает форма (отмена)
                return;
            }

            if (k == Keys.Tab && e.Modifiers == Keys.None)
            {
                ResetDraft();
                _error = false;
                Invalidate();
                e.Handled = false; // переход фокуса
                return;
            }

            e.Handled = true;
            e.SuppressKeyPress = true;

            if (k == Keys.Back || (k == Keys.Delete && e.Modifiers == Keys.None))
            {
                ClearHotkey();
                return;
            }

            uint mods = CurrentModifiers();

            if (IsModifierKey(k))
            {
                _error = false;
                _errorTimer.Stop();
                _draftMods = mods;
                _hasDraft = mods != 0;
                Invalidate();
                return;
            }

            if (mods == 0)
            {
                ResetDraft();
                _error = true;
                _errorTimer.Stop();
                _errorTimer.Start();
                Invalidate();
                return;
            }

            Modifiers = mods;
            Key = (uint)k;
            ResetDraft();
            _error = false;
            _errorTimer.Stop();
            Invalidate();
            RaiseChanged();
        }

        protected override void OnKeyUp(KeyEventArgs e)
        {
            base.OnKeyUp(e);
            if (!_hasDraft) return;

            uint mods = ModifiersFromArgs(e);
            if (mods == 0)
            {
                ResetDraft();
                Invalidate();
            }
            else if (mods != _draftMods)
            {
                _draftMods = mods;
                Invalidate();
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _errorTimer.Dispose();
            base.Dispose(disposing);
        }

        public static string FormatHotkey(uint modifiers, uint key)
        {
            var parts = new List<string>();
            if ((modifiers & MOD_CONTROL) != 0) parts.Add("Ctrl");
            if ((modifiers & MOD_ALT) != 0) parts.Add("Alt");
            if ((modifiers & MOD_SHIFT) != 0) parts.Add("Shift");
            if ((modifiers & MOD_WIN) != 0) parts.Add("Win");
            if (key != 0) parts.Add(FormatKey((Keys)key));
            return string.Join(" + ", parts);
        }

        private static string FormatKey(Keys k)
        {
            if (k >= Keys.D0 && k <= Keys.D9)
                return ((char)('0' + (k - Keys.D0))).ToString();
            if (k >= Keys.NumPad0 && k <= Keys.NumPad9)
                return "Num " + (k - Keys.NumPad0);

            switch (k)
            {
                case Keys.Up: return "↑";
                case Keys.Down: return "↓";
                case Keys.Left: return "←";
                case Keys.Right: return "→";
                case Keys.Space: return "Space";
                case Keys.Enter: return "Enter";
                case Keys.Tab: return "Tab";
                case Keys.Back: return "Backspace";
                case Keys.Delete: return "Delete";
                case Keys.Insert: return "Insert";
                case Keys.Escape: return "Esc";
                case Keys.PageUp: return "PgUp";
                case Keys.PageDown: return "PgDn";
                case Keys.OemMinus: return "-";
                case Keys.Oemplus: return "+";
                case Keys.OemOpenBrackets: return "[";
                case Keys.OemCloseBrackets: return "]";
                case Keys.OemPipe: return "\\";
                case Keys.OemSemicolon: return ";";
                case Keys.OemQuotes: return "'";
                case Keys.Oemcomma: return ",";
                case Keys.OemPeriod: return ".";
                case Keys.OemQuestion: return "/";
                case Keys.Oemtilde: return "`";
            }
            return k.ToString();
        }
    }
}
