using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;

namespace DesktopIconToggle
{
    public class MainForm : Form
    {
        private const int FormWidth = 700;
        private const int BaseFormHeight = 520;
        private const int SidebarWidth = 170;
        private const int CardX = 22;
        private const int CardW = 488;
        private const int CardPad = 18;
        private const int PageTop = 72;
        private const int FooterDividerGap = 54;
        private const int ChipGap = 6;
        private const int ChipHeight = 38;
        private const int ChipRowStep = 44;

        private static readonly string[] PageTitles = { "Основные", "Автозапуск с Windows", "О программе" };
        private static readonly string[] PageSubtitles =
        {
            "Горячая клавиша, поведение и выбор мониторов",
            "Обычный запуск или высокий приоритет",
            "Сведения о программе и расположение настроек"
        };

        private readonly AppSettings _original;
        private readonly AppSettings _edit;
        private readonly Func<uint, uint, bool> _isHotkeyAvailable;
        private readonly Func<AppSettings, string> _applySettings;
        private readonly int _formHeight;
        private readonly List<Screen> _screens = new List<Screen>();
        private readonly HashSet<string> _selectedMonitors = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        private StartupMode _actualStartupMode;
        private StartupMode _selectedStartupMode;

        private HotkeyInput _hotkeyInput;
        private ToggleSwitch _chkHideTaskbar;
        private ToggleSwitch _chkShowTray;
        private ToggleSwitch _chkStartup;
        private OptionCard _optNormal;
        private OptionCard _optHigh;
        private Label _lblStartupNote;
        private MonitorChip[] _monitorChips;
        private Label _lblAboutHotkey;
        private Label _lblAboutStartup;
        private Label _lblAboutMonitors;
        private Label _lblAboutPath;
        private Label _lblTitle;
        private Label _lblSubtitle;
        private NavButton[] _navButtons;
        private Panel[] _pages;
        private CloseButton _btnClose;
        private RoundedButton _btnSave;
        private RoundedButton _btnCancel;
        private ToolTip _toolTip;
        private Icon _formIcon;
        private Image _brandImage;
        private Image _aboutImage;

        private class BufferedPanel : Panel
        {
            public BufferedPanel()
            {
                DoubleBuffered = true;
                SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw, true);
            }
        }

        private struct MonitorLayout
        {
            public int PerRow;
            public int ChipWidth;
            public int Rows;
        }

        public MainForm(AppSettings settings, Func<uint, uint, bool> isHotkeyAvailable, Func<AppSettings, string> applySettings)
        {
            _original = settings;
            _edit = settings.Clone();
            _isHotkeyAvailable = isHotkeyAvailable;
            _applySettings = applySettings;

            // Фактическое состояние автозапуска берём из системы, а не из файла настроек.
            _actualStartupMode = StartupManager.GetMode();
            _selectedStartupMode = _actualStartupMode == StartupMode.Disabled ? StartupMode.Normal : _actualStartupMode;

            // Список мониторов: основной первым, остальные — по положению на рабочем столе.
            var screens = new List<Screen>(Screen.AllScreens);
            screens.Sort(delegate(Screen a, Screen b)
            {
                if (a.Primary != b.Primary) return a.Primary ? -1 : 1;
                int byX = a.Bounds.X.CompareTo(b.Bounds.X);
                return byX != 0 ? byX : a.Bounds.Y.CompareTo(b.Bounds.Y);
            });
            _screens.AddRange(screens);
            foreach (Screen screen in _screens)
            {
                if (_edit.HiddenMonitors == null || _edit.HiddenMonitors.Length == 0 ||
                    Array.Exists(_edit.HiddenMonitors, n => string.Equals(n, screen.DeviceName, StringComparison.OrdinalIgnoreCase)))
                {
                    _selectedMonitors.Add(screen.DeviceName);
                }
            }
            if (_selectedMonitors.Count == 0)
            {
                foreach (Screen screen in _screens) _selectedMonitors.Add(screen.DeviceName);
            }

            int extraRows = Math.Max(0, ComputeMonitorLayout().Rows - 1);
            _formHeight = BaseFormHeight + extraRows * ChipRowStep;

            SetStyle(ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.UserPaint |
                     ControlStyles.ResizeRedraw, true);

            AutoScaleDimensions = new SizeF(96f, 96f);
            AutoScaleMode = AutoScaleMode.Dpi;
            Text = "HideIcons — Настройки";
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterScreen;
            MaximizeBox = false;
            MinimizeBox = false;
            ClientSize = new Size(FormWidth, _formHeight);
            BackColor = Theme.ContentBg;
            ForeColor = Theme.Text;
            Font = Theme.FontBody;
            KeyPreview = true;
            DoubleBuffered = true;

            _formIcon = AppIcon.LoadIcon(64);
            Icon = _formIcon;
            _toolTip = new ToolTip();

            BuildSidebar();
            BuildHeader();
            BuildPages();
            BuildFooter();
            LoadValues();

            MouseDown += delegate(object s, MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Left) BeginWindowDrag();
            };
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

        private void BeginWindowDrag()
        {
            NativeMethods.ReleaseCapture();
            NativeMethods.SendMessage(Handle, NativeMethods.WM_NCLBUTTONDOWN, (IntPtr)NativeMethods.HTCAPTION, IntPtr.Zero);
        }

        private void MakeDraggable(Control control)
        {
            control.MouseDown += delegate(object s, MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Left) BeginWindowDrag();
            };
        }

        // ------------------------------------------------------------------
        //  Построение интерфейса
        // ------------------------------------------------------------------

        private void BuildSidebar()
        {
            var side = new SidebarPanel
            {
                Location = new Point(0, 0),
                Size = new Size(SidebarWidth, _formHeight)
            };

            _brandImage = AppIcon.LoadBitmap(64);
            var logo = new PictureBox
            {
                Image = _brandImage,
                Location = new Point(16, 18),
                Size = new Size(30, 30),
                BackColor = Color.Transparent,
                SizeMode = PictureBoxSizeMode.Zoom,
                TabStop = false
            };
            var lblBrand = Theme.MakeLabel("HideIcons", 54, 14, 112, 22, Theme.FontBrand, Theme.Text, Color.Transparent);
            var lblBrandSub = Theme.MakeLabel("настройки", 54, 35, 112, 14, Theme.FontBrandSub, Theme.TextMuted, Color.Transparent);

            side.Controls.Add(logo);
            side.Controls.Add(lblBrand);
            side.Controls.Add(lblBrandSub);

            string[] navTexts = { "Основные", "Автозапуск", "О программе" };
            NavIconKind[] navIcons = { NavIconKind.Sliders, NavIconKind.Bolt, NavIconKind.Info };
            _navButtons = new NavButton[navTexts.Length];
            for (int i = 0; i < navTexts.Length; i++)
            {
                var nav = new NavButton
                {
                    Text = navTexts[i],
                    IconKind = navIcons[i],
                    Location = new Point(12, 72 + i * 42)
                };
                int index = i;
                nav.Click += delegate { SelectPage(index); };
                _navButtons[i] = nav;
                side.Controls.Add(nav);
            }

            var lblStatus = Theme.MakeLabel("●  Программа работает", 16, _formHeight - 50, 146, 16, Theme.FontSmall, Theme.Success, Color.Transparent);
            var lblVersion = Theme.MakeLabel("HideIcons  ·  версия 1.2.0", 16, _formHeight - 32, 146, 14, Theme.FontTiny, Theme.TextDim, Color.Transparent);
            side.Controls.Add(lblStatus);
            side.Controls.Add(lblVersion);

            Controls.Add(side);

            MakeDraggable(side);
            MakeDraggable(logo);
            MakeDraggable(lblBrand);
            MakeDraggable(lblBrandSub);
            MakeDraggable(lblStatus);
            MakeDraggable(lblVersion);
        }

        private void BuildHeader()
        {
            int x = SidebarWidth + CardX;
            _lblTitle = Theme.MakeLabel(PageTitles[0], x, 13, 430, 30, Theme.FontPageTitle, Theme.Text, Theme.ContentBg);
            _lblSubtitle = Theme.MakeLabel(PageSubtitles[0], x, 44, 440, 18, Theme.FontPageSubtitle, Theme.TextMuted, Theme.ContentBg);

            _btnClose = new CloseButton { Location = new Point(FormWidth - 18 - 28, 15) };
            _btnClose.Click += delegate { OnCancel(); };

            Controls.Add(_lblTitle);
            Controls.Add(_lblSubtitle);
            Controls.Add(_btnClose);

            MakeDraggable(_lblTitle);
            MakeDraggable(_lblSubtitle);
        }

        private void BuildPages()
        {
            int pageHeight = _formHeight - FooterDividerGap - PageTop - 4;
            _pages = new Panel[3];
            for (int i = 0; i < _pages.Length; i++)
            {
                _pages[i] = new BufferedPanel
                {
                    Location = new Point(SidebarWidth, PageTop),
                    Size = new Size(FormWidth - SidebarWidth, pageHeight),
                    BackColor = Theme.ContentBg,
                    Visible = i == 0
                };
                MakeDraggable(_pages[i]);
            }

            BuildGeneralPage(_pages[0]);
            BuildLaunchPage(_pages[1]);
            BuildAboutPage(_pages[2]);
            Controls.AddRange(_pages);
        }

        private static Panel MakeDivider(int x, int y, int width, Color back)
        {
            return new Panel { Location = new Point(x, y), Size = new Size(width, 1), BackColor = Theme.RowDivider, TabStop = false };
        }

        // ------------------------------------------------------------------
        //  Страница «Основные»
        // ------------------------------------------------------------------

        private static string MonitorNumberText(Screen screen)
        {
            string device = screen.DeviceName ?? "";
            int i = device.Length - 1;
            while (i >= 0 && char.IsDigit(device[i])) i--;
            int number = 0;
            if (i < device.Length - 1) int.TryParse(device.Substring(i + 1), out number);
            if (number <= 0)
            {
                var all = Screen.AllScreens;
                for (int k = 0; k < all.Length; k++)
                {
                    if (string.Equals(all[k].DeviceName, device, StringComparison.OrdinalIgnoreCase)) { number = k + 1; break; }
                }
            }
            if (number <= 0) number = 1;
            return "Монитор " + number;
        }

        private static string MonitorTitle(Screen screen)
        {
            return MonitorNumberText(screen) + (screen.Primary ? " · основной" : "");
        }

        private static string MonitorSubtitle(Screen screen)
        {
            return screen.Bounds.Width + " × " + screen.Bounds.Height;
        }

        private MonitorLayout ComputeMonitorLayout()
        {
            int avail = CardW - CardPad * 2;
            int natural = 0;
            foreach (Screen screen in _screens)
            {
                string title = MonitorTitle(screen);
                string subtitle = MonitorSubtitle(screen);
                int tw = TextRenderer.MeasureText(title, Theme.FontChipTitle).Width;
                int sw = TextRenderer.MeasureText(subtitle, Theme.FontChipSub).Width;
                natural = Math.Max(natural, 32 + Math.Max(tw, sw) + 14);
            }
            natural = Math.Max(160, Math.Min(280, natural));
            int perRow = Math.Max(1, Math.Min(_screens.Count, (avail + ChipGap) / (natural + ChipGap)));
            int chipWidth = (avail - (perRow - 1) * ChipGap) / perRow;
            int rows = Math.Max(1, (int)Math.Ceiling(_screens.Count / (double)perRow));
            return new MonitorLayout { PerRow = perRow, ChipWidth = chipWidth, Rows = rows };
        }

        private void BuildGeneralPage(Panel page)
        {
            int avail = CardW - CardPad * 2;

            // --- Горячая клавиша ---
            var cardHotkey = new CardPanel { Location = new Point(CardX, 0), Size = new Size(CardW, 112) };
            cardHotkey.Controls.Add(Theme.MakeLabel("Горячая клавиша", CardPad, 9, 300, 20, Theme.FontCardTitle, Theme.Text, Theme.CardBg));
            cardHotkey.Controls.Add(Theme.MakeLabel("Нажмите на поле и введите новое сочетание клавиш.", CardPad, 29, avail, 16,
                Theme.FontSmall, Theme.TextMuted, Theme.CardBg));

            _hotkeyInput = new HotkeyInput
            {
                Location = new Point(CardPad, 49),
                Size = new Size(avail, 36)
            };
            _hotkeyInput.HotkeyChanged += delegate { UpdateAboutInfo(); };
            cardHotkey.Controls.Add(_hotkeyInput);

            cardHotkey.Controls.Add(Theme.MakeLabel(
                "Нужен модификатор (Ctrl, Alt, Shift или Win). Backspace — очистить.",
                CardPad, 89, avail, 16, Theme.FontSmall, Theme.TextDim, Theme.CardBg));
            page.Controls.Add(cardHotkey);

            // --- Поведение ---
            var cardBehavior = new CardPanel { Location = new Point(CardX, 122), Size = new Size(CardW, 120) };
            cardBehavior.Controls.Add(Theme.MakeLabel("Поведение", CardPad, 9, 300, 20, Theme.FontCardTitle, Theme.Text, Theme.CardBg));

            cardBehavior.Controls.Add(Theme.MakeLabel("Скрывать панель задач вместе с иконками", CardPad, 34, 400, 17,
                Theme.FontRowTitle, Theme.Text, Theme.CardBg));
            cardBehavior.Controls.Add(Theme.MakeLabel("Панель задач исчезнет и вернётся вместе с иконками.", CardPad, 51, 400, 15,
                Theme.FontRowDesc, Theme.TextMuted, Theme.CardBg));
            _chkHideTaskbar = new ToggleSwitch { Location = new Point(CardW - CardPad - 44, 36) };
            cardBehavior.Controls.Add(_chkHideTaskbar);

            cardBehavior.Controls.Add(MakeDivider(CardPad, 74, avail, Theme.CardBg));

            cardBehavior.Controls.Add(Theme.MakeLabel("Показывать значок в трее", CardPad, 81, 400, 17,
                Theme.FontRowTitle, Theme.Text, Theme.CardBg));
            cardBehavior.Controls.Add(Theme.MakeLabel("Если скрыть, настройки откроются повторным запуском HideIcons.exe.", CardPad, 98, 400, 15,
                Theme.FontRowDesc, Theme.TextMuted, Theme.CardBg));
            _chkShowTray = new ToggleSwitch { Location = new Point(CardW - CardPad - 44, 83) };
            cardBehavior.Controls.Add(_chkShowTray);

            page.Controls.Add(cardBehavior);

            // --- Мониторы ---
            MonitorLayout layout = ComputeMonitorLayout();
            int cardMonitorsHeight = 50 + layout.Rows * ChipHeight + (layout.Rows - 1) * ChipGap + 12;
            var cardMonitors = new CardPanel { Location = new Point(CardX, 252), Size = new Size(CardW, cardMonitorsHeight) };
            cardMonitors.Controls.Add(Theme.MakeLabel("Мониторы", CardPad, 9, 300, 20, Theme.FontCardTitle, Theme.Text, Theme.CardBg));
            cardMonitors.Controls.Add(Theme.MakeLabel("Где скрывать значки и панель задач при нажатии горячей клавиши:", CardPad, 29, avail, 16,
                Theme.FontSmall, Theme.TextMuted, Theme.CardBg));

            _monitorChips = new MonitorChip[_screens.Count];
            for (int i = 0; i < _screens.Count; i++)
            {
                Screen screen = _screens[i];
                int col = i % layout.PerRow;
                int row = i / layout.PerRow;
                var chip = new MonitorChip
                {
                    DeviceName = screen.DeviceName,
                    Title = MonitorTitle(screen),
                    Subtitle = MonitorSubtitle(screen),
                    Location = new Point(CardPad + col * (layout.ChipWidth + ChipGap), 50 + row * ChipRowStep),
                    Size = new Size(layout.ChipWidth, ChipHeight),
                    Selected = _selectedMonitors.Contains(screen.DeviceName)
                };
                chip.ChipClicked += OnMonitorChipClicked;
                _toolTip.SetToolTip(chip, screen.DeviceName + "  ·  " + MonitorSubtitle(screen) + (screen.Primary ? "  ·  основной" : ""));
                _monitorChips[i] = chip;
                cardMonitors.Controls.Add(chip);
            }

            page.Controls.Add(cardMonitors);
        }

        // ------------------------------------------------------------------
        //  Страница «Автозапуск»
        // ------------------------------------------------------------------

        private void BuildLaunchPage(Panel page)
        {
            int avail = CardW - CardPad * 2;

            var cardStartup = new CardPanel { Location = new Point(CardX, 0), Size = new Size(CardW, 204) };
            cardStartup.Controls.Add(Theme.MakeLabel("Автозапуск с Windows", CardPad, 9, 320, 20, Theme.FontCardTitle, Theme.Text, Theme.CardBg));
            _chkStartup = new ToggleSwitch { Location = new Point(CardW - CardPad - 44, 10) };
            _chkStartup.CheckedChanged += delegate { UpdateStartupUi(); UpdateAboutInfo(); };
            cardStartup.Controls.Add(_chkStartup);
            cardStartup.Controls.Add(Theme.MakeLabel("Запускать HideIcons автоматически при входе в систему.", CardPad, 29, avail, 16,
                Theme.FontSmall, Theme.TextMuted, Theme.CardBg));

            int optionWidth = (avail - 8) / 2;
            _optNormal = new OptionCard
            {
                Title = "Обычный",
                Description = "Реестр текущего пользователя. Надёжно и просто.",
                Location = new Point(CardPad, 54),
                Size = new Size(optionWidth, 86)
            };
            _optNormal.CardClicked += OnStartupOptionClicked;
            cardStartup.Controls.Add(_optNormal);

            _optHigh = new OptionCard
            {
                Title = "Высокий приоритет",
                Description = "Планировщик Windows: высокий приоритет и все пользователи.",
                Location = new Point(CardPad + optionWidth + 8, 54),
                Size = new Size(optionWidth, 86)
            };
            _optHigh.CardClicked += OnStartupOptionClicked;
            cardStartup.Controls.Add(_optHigh);

            _lblStartupNote = Theme.MakeLabel("", CardPad, 150, avail, 44, Theme.FontSmall, Theme.TextMuted, Theme.CardBg, ContentAlignment.TopLeft);
            cardStartup.Controls.Add(_lblStartupNote);

            page.Controls.Add(cardStartup);

            // --- Пояснение к режимам ---
            var cardInfo = new CardPanel { Location = new Point(CardX, 216), Size = new Size(CardW, 156) };
            cardInfo.Controls.Add(Theme.MakeLabel("Как работают режимы", CardPad, 9, 300, 20, Theme.FontCardTitle, Theme.Text, Theme.CardBg));
            string[] lines =
            {
                "•  Обычный — автозагрузка в реестре Windows для текущего пользователя.",
                "•  Высокий приоритет — задание планировщика Windows: HideIcons стартует",
                "     при входе в систему с высоким приоритетом для всех пользователей.",
                "•  Высокий приоритет может потребовать прав администратора (UAC).",
                "•  Значки, панель задач и трей принадлежат Проводнику Windows.",
                "     Скрываются после его запуска — скорость зависит от загрузки Проводника."
            };
            int y = 33;
            for (int i = 0; i < lines.Length; i++)
            {
                cardInfo.Controls.Add(Theme.MakeLabel(lines[i], CardPad, y, avail, 16, Theme.FontSmall,
                    i >= 3 ? Theme.TextMuted : Theme.TextSoft, Theme.CardBg));
                y += i == 2 ? 19 : 17;
            }
            page.Controls.Add(cardInfo);
        }

        // ------------------------------------------------------------------
        //  Страница «О программе»
        // ------------------------------------------------------------------

        private void BuildAboutPage(Panel page)
        {
            int avail = CardW - CardPad * 2;
            var card = new CardPanel { Location = new Point(CardX, 0), Size = new Size(CardW, 304) };

            _aboutImage = AppIcon.LoadBitmap(64);
            var pic = new PictureBox
            {
                Image = _aboutImage,
                Location = new Point(CardPad, 18),
                Size = new Size(56, 56),
                BackColor = Theme.CardBg,
                SizeMode = PictureBoxSizeMode.Zoom,
                TabStop = false
            };
            card.Controls.Add(pic);
            card.Controls.Add(Theme.MakeLabel("HideIcons", CardPad + 68, 16, 300, 26, Theme.FontAboutName, Theme.Text, Theme.CardBg));
            card.Controls.Add(Theme.MakeLabel("Версия 1.2.0  ·  Windows 10 / 11", CardPad + 68, 44, 360, 16, Theme.FontSmall, Theme.TextMuted, Theme.CardBg));
            card.Controls.Add(Theme.MakeLabel(
                "Небольшая утилита для Windows: прячет значки рабочего стола и панель задач по горячей клавише и возвращает их обратно.",
                CardPad, 81, avail, 32, Theme.FontBody, Theme.TextSoft, Theme.CardBg));

            card.Controls.Add(MakeDivider(CardPad, 120, avail, Theme.CardBg));

            int labelX = CardPad;
            int valueX = 168;
            int valueW = CardW - CardPad - valueX;
            int y = 129;
            const int step = 25;
            const int rowH = 20;

            card.Controls.Add(Theme.MakeLabel("Горячая клавиша", labelX, y, 146, rowH, Theme.FontBody, Theme.TextMuted, Theme.CardBg));
            _lblAboutHotkey = Theme.MakeLabel("", valueX, y, valueW, rowH, Theme.FontBodyBold, Theme.Text, Theme.CardBg);
            card.Controls.Add(_lblAboutHotkey);
            y += step;

            card.Controls.Add(Theme.MakeLabel("Автозапуск", labelX, y, 146, rowH, Theme.FontBody, Theme.TextMuted, Theme.CardBg));
            _lblAboutStartup = Theme.MakeLabel("", valueX, y, valueW, rowH, Theme.FontBodyBold, Theme.Text, Theme.CardBg);
            card.Controls.Add(_lblAboutStartup);
            y += step;

            card.Controls.Add(Theme.MakeLabel("Скрывать на мониторах", labelX, y, 146, rowH, Theme.FontBody, Theme.TextMuted, Theme.CardBg));
            _lblAboutMonitors = Theme.MakeLabel("", valueX, y, valueW, rowH, Theme.FontBody, Theme.TextSoft, Theme.CardBg);
            _lblAboutMonitors.AutoEllipsis = true;
            card.Controls.Add(_lblAboutMonitors);
            y += step;

            card.Controls.Add(Theme.MakeLabel("Если значок скрыт", labelX, y, 146, rowH, Theme.FontBody, Theme.TextMuted, Theme.CardBg));
            card.Controls.Add(Theme.MakeLabel("Запустите HideIcons.exe ещё раз.", valueX, y, valueW, rowH, Theme.FontBody, Theme.TextSoft, Theme.CardBg));
            y += step;

            card.Controls.Add(Theme.MakeLabel("Файл настроек", labelX, y, 146, rowH, Theme.FontBody, Theme.TextMuted, Theme.CardBg));
            _lblAboutPath = Theme.MakeLabel("", valueX, y + 2, valueW, rowH, Theme.FontSmall, Theme.TextSoft, Theme.CardBg);
            _lblAboutPath.AutoEllipsis = true;
            card.Controls.Add(_lblAboutPath);

            var btnOpenFolder = new RoundedButton
            {
                Text = "Открыть папку настроек",
                Location = new Point(CardPad, 258),
                Size = new Size(190, 32),
                CornerRadius = 8,
                BackColor = Theme.CardBg
            };
            btnOpenFolder.Click += OpenSettingsFolder;
            card.Controls.Add(btnOpenFolder);

            card.Controls.Add(Theme.MakeLabel("Настройки хранятся в профиле пользователя.", CardPad + 198, 264, 266, 20, Theme.FontSmall, Theme.TextDim, Theme.CardBg));

            page.Controls.Add(card);
        }

        private void BuildFooter()
        {
            Controls.Add(MakeDivider(SidebarWidth + CardX, _formHeight - FooterDividerGap, CardW, Theme.ContentBg));

            int buttonY = _formHeight - 44;
            _btnSave = new RoundedButton
            {
                Text = "Сохранить",
                Primary = true,
                Location = new Point(FormWidth - 20 - 116, buttonY),
                Size = new Size(116, 32),
                CornerRadius = 8,
                BackColor = Theme.ContentBg
            };
            _btnSave.Click += OnSave;

            _btnCancel = new RoundedButton
            {
                Text = "Отмена",
                Location = new Point(FormWidth - 20 - 116 - 8 - 86, buttonY),
                Size = new Size(86, 32),
                CornerRadius = 8,
                BackColor = Theme.ContentBg
            };
            _btnCancel.Click += delegate { OnCancel(); };

            Controls.Add(_btnCancel);
            Controls.Add(_btnSave);
        }

        // ------------------------------------------------------------------
        //  Логика
        // ------------------------------------------------------------------

        private void LoadValues()
        {
            _hotkeyInput.SetHotkey(_edit.HotkeyModifiers, _edit.HotkeyKey);
            _chkHideTaskbar.Checked = _edit.HideTaskbar;
            _chkShowTray.Checked = _edit.ShowTrayIcon;
            _chkStartup.Checked = _actualStartupMode != StartupMode.Disabled;
            UpdateStartupUi();

            _lblAboutPath.Text = SettingsManager.ConfigPath;
            _toolTip.SetToolTip(_lblAboutPath, SettingsManager.ConfigPath);

            SelectPage(0);
            UpdateAboutInfo();
        }

        private void SelectPage(int index)
        {
            for (int i = 0; i < _pages.Length; i++) _pages[i].Visible = i == index;
            for (int i = 0; i < _navButtons.Length; i++) _navButtons[i].Selected = i == index;
            _lblTitle.Text = PageTitles[index];
            _lblSubtitle.Text = PageSubtitles[index];
            if (index == 2) UpdateAboutInfo();
        }

        private void OnMonitorChipClicked(object sender, EventArgs e)
        {
            var chip = sender as MonitorChip;
            if (chip == null) return;
            string name = chip.DeviceName;
            if (_selectedMonitors.Contains(name))
            {
                if (_selectedMonitors.Count <= 1)
                {
                    // Хотя бы один монитор должен оставаться выбранным.
                    chip.Selected = true;
                    _toolTip.Show("Должен быть выбран хотя бы один монитор.", chip, 0, chip.Height + 2, 1800);
                    return;
                }
                _selectedMonitors.Remove(name);
            }
            else
            {
                _selectedMonitors.Add(name);
            }
            chip.Selected = _selectedMonitors.Contains(name);
            UpdateAboutInfo();
        }

        private bool ConfirmHighPriority()
        {
            using (var dialog = new ConfirmDialog(
                "Высокий приоритет автозапуска",
                "Режим высокого приоритета создаёт задание планировщика задач Windows: HideIcons запускается при входе в систему с высоким приоритетом процесса — ещё до запуска Проводника.",
                new[]
                {
                    "Значки рабочего стола, панель задач и трей принадлежат Проводнику Windows: они скрываются и появляются только после его запуска — скорость зависит от загрузки Проводника.",
                    "Автозапуск включается для всех учётных записей Windows на этом компьютере.",
                    "При сохранении может потребоваться подтверждение прав администратора (UAC).",
                    "Можно обойтись и без этого режима: обычный автозапуск через реестр проще и не требует прав администратора, но процесс не получает высокий приоритет."
                },
                "Включить высокий приоритет",
                "Оставить обычный"))
            {
                return dialog.ShowDialog(this) == DialogResult.OK;
            }
        }

        private void OnStartupOptionClicked(object sender, EventArgs e)
        {
            var card = sender as OptionCard;
            if (card == null) return;
            if (card == _optHigh)
            {
                if (_selectedStartupMode == StartupMode.HighPriority) return;
                if (!ConfirmHighPriority()) return;
                _selectedStartupMode = StartupMode.HighPriority;
            }
            else if (card == _optNormal)
            {
                _selectedStartupMode = StartupMode.Normal;
            }
            UpdateStartupUi();
            UpdateAboutInfo();
        }

        private void UpdateStartupUi()
        {
            if (_lblStartupNote == null) return;
            bool on = _chkStartup.Checked;
            _optNormal.Enabled = on;
            _optHigh.Enabled = on;
            _optNormal.Selected = on && _selectedStartupMode == StartupMode.Normal;
            _optHigh.Selected = on && _selectedStartupMode == StartupMode.HighPriority;

            if (!on)
            {
                _lblStartupNote.Text = "Автозапуск выключен: программа не будет запускаться при входе в Windows.";
                _lblStartupNote.ForeColor = Theme.TextMuted;
            }
            else if (_selectedStartupMode == StartupMode.HighPriority)
            {
                _lblStartupNote.Text = "Будет создано задание планировщика «HideIcons» с высоким приоритетом процесса. При сохранении может потребоваться подтверждение прав администратора (UAC).";
                _lblStartupNote.ForeColor = Theme.TextSoft;
            }
            else
            {
                _lblStartupNote.Text = "HideIcons будет добавлен в автозагрузку текущего пользователя через реестр Windows — надёжный вариант без прав администратора.";
                _lblStartupNote.ForeColor = Theme.TextMuted;
            }
        }

        private void UpdateAboutInfo()
        {
            if (_lblAboutHotkey == null) return;
            _lblAboutHotkey.Text = _hotkeyInput != null && _hotkeyInput.HasHotkey
                ? HotkeyInput.FormatHotkey(_hotkeyInput.Modifiers, _hotkeyInput.Key)
                : "не задана";

            if (_lblAboutStartup != null)
            {
                if (_chkStartup == null || !_chkStartup.Checked)
                {
                    _lblAboutStartup.Text = "выключен";
                }
                else
                {
                    _lblAboutStartup.Text = (_selectedStartupMode == StartupMode.HighPriority ? "Высокий приоритет" : "Обычный") + " · включён";
                }
            }

            if (_lblAboutMonitors != null)
            {
                if (_monitorChips == null || _monitorChips.Length == 0)
                {
                    _lblAboutMonitors.Text = "—";
                }
                else if (_selectedMonitors.Count >= _monitorChips.Length)
                {
                    _lblAboutMonitors.Text = "Все мониторы (" + _monitorChips.Length + ")";
                }
                else
                {
                    var names = new List<string>();
                    foreach (MonitorChip chip in _monitorChips)
                    {
                        if (_selectedMonitors.Contains(chip.DeviceName))
                            names.Add(chip.Title.Replace(" · основной", " (основной)"));
                    }
                    _lblAboutMonitors.Text = string.Join(", ", names.ToArray()) + " · " + names.Count + " из " + _monitorChips.Length;
                    _toolTip.SetToolTip(_lblAboutMonitors, _lblAboutMonitors.Text);
                }
            }
        }

        private void OpenSettingsFolder(object sender, EventArgs e)
        {
            try
            {
                Directory.CreateDirectory(SettingsManager.ConfigDirectory);
                Process.Start("explorer.exe", "\"" + SettingsManager.ConfigDirectory + "\"");
            }
            catch (Exception ex)
            {
                ShowWarning("Не удалось открыть папку настроек: " + StartupManager.WithPeriod(ex.Message));
            }
        }

        private void ShowWarning(string text)
        {
            MessageBox.Show(this, text, "HideIcons", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        private void OnSave(object sender, EventArgs e)
        {
            if (!_hotkeyInput.HasHotkey)
            {
                ShowWarning("Сначала задайте горячую клавишу: нажмите на поле и введите комбинацию с Ctrl, Alt, Shift или Win.");
                SelectPage(0);
                _hotkeyInput.Focus();
                return;
            }

            if (!_isHotkeyAvailable(_hotkeyInput.Modifiers, _hotkeyInput.Key))
            {
                ShowWarning("Комбинация " + HotkeyInput.FormatHotkey(_hotkeyInput.Modifiers, _hotkeyInput.Key) +
                    " уже занята другой программой. Выберите другое сочетание.");
                SelectPage(0);
                _hotkeyInput.Focus();
                return;
            }

            _edit.HotkeyModifiers = _hotkeyInput.Modifiers;
            _edit.HotkeyKey = _hotkeyInput.Key;
            _edit.HideTaskbar = _chkHideTaskbar.Checked;
            _edit.ShowTrayIcon = _chkShowTray.Checked;
            _edit.StartupMode = _chkStartup.Checked ? (int)_selectedStartupMode : (int)StartupMode.Disabled;

            var selected = new List<string>();
            foreach (MonitorChip chip in _monitorChips)
                if (_selectedMonitors.Contains(chip.DeviceName)) selected.Add(chip.DeviceName);
            _edit.HiddenMonitors = selected.Count >= _monitorChips.Length ? null : selected.ToArray();

            string error = _applySettings(_edit);
            if (error != null)
            {
                if (error.StartsWith("Не удалось изменить автозапуск", StringComparison.Ordinal)) SelectPage(1);
                ShowWarning(error);
                return;
            }

            DialogResult = DialogResult.OK;
            Close();
        }

        private void OnCancel()
        {
            if (DialogResult == DialogResult.None) DialogResult = DialogResult.Cancel;
            Close();
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Escape)
            {
                OnCancel();
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            if (_hotkeyInput != null) _hotkeyInput.Focus();
        }

        protected override void Dispose(bool disposing)
        {
            Icon savedIcon = null;
            Image brand = null, about = null;
            if (disposing)
            {
                savedIcon = _formIcon;
                _formIcon = null;
                if (savedIcon != null) Icon = null;

                brand = _brandImage;
                _brandImage = null;
                about = _aboutImage;
                _aboutImage = null;

                if (_toolTip != null)
                {
                    _toolTip.Dispose();
                    _toolTip = null;
                }
            }
            base.Dispose(disposing);
            if (savedIcon != null) savedIcon.Dispose();
            if (brand != null) brand.Dispose();
            if (about != null) about.Dispose();
        }
    }
}
