using System;
using System.Drawing;
using System.Windows.Forms;
using Microsoft.Win32;

namespace DesktopIconToggle
{
    public class TrayApplicationContext : ApplicationContext
    {
        private readonly HotkeyWindow _hotkeyWindow;
        private NotifyIcon _trayIcon;
        private ContextMenuStrip _trayMenu;
        private ToolStripMenuItem _toggleMenuItem;
        private Icon _trayIconImage;
        private Timer _startupTimer;
        private Timer _reapplyTimer;

        private AppSettings _settings;
        private string _startupWarning;
        private bool _settingsOpen;

        public TrayApplicationContext(bool openSettings)
        {
            _settings = SettingsManager.Load();

            _hotkeyWindow = new HotkeyWindow();
            _hotkeyWindow.OnHotkeyPressed += OnHotkey;
            _hotkeyWindow.OnShowSettingsRequested += OnOpenSettingsRequested;
            _hotkeyWindow.OnExplorerRestarted += OnExplorerRestarted;

            string hotkeyError;
            if (!_hotkeyWindow.RegisterInitial(_settings.HotkeyModifiers, _settings.HotkeyKey, out hotkeyError))
            {
                _startupWarning = "Не удалось зарегистрировать горячую клавишу " +
                    HotkeyInput.FormatHotkey(_settings.HotkeyModifiers, _settings.HotkeyKey) + ": " +
                    StartupManager.WithPeriod(hotkeyError) +
                    "\n\nОткройте настройки, чтобы выбрать другое сочетание клавиш.";
            }

            // Приводим состояние рабочего стола к сохранённому (с учётом выбранных мониторов).
            _settings.TaskbarHidden = _settings.HideTaskbar && _settings.IconsHidden;
            ApplyDesktopState();
            SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;

            BuildTrayIcon();

            if (openSettings)
                _hotkeyWindow.BeginInvoke(new Action(OnOpenSettingsRequested));

            _startupTimer = new Timer { Interval = 350 };
            _startupTimer.Tick += OnStartupTimerTick;
            _startupTimer.Start();
        }

        private void BuildTrayIcon()
        {
            _trayIconImage = AppIcon.LoadIcon(32);

            _trayMenu = new ContextMenuStrip();
            _toggleMenuItem = new ToolStripMenuItem("Скрыть значки", null, delegate { OnHotkey(); });
            _trayMenu.Items.Add(_toggleMenuItem);
            _trayMenu.Items.Add(new ToolStripSeparator());
            _trayMenu.Items.Add("Настройки…", null, OnOpenSettings);
            _trayMenu.Items.Add(new ToolStripSeparator());
            _trayMenu.Items.Add("Выход", null, delegate { ExitThread(); });
            _trayMenu.Opening += delegate { UpdateTrayMenu(); };

            _trayIcon = new NotifyIcon
            {
                Icon = _trayIconImage,
                Text = BuildTooltip(),
                ContextMenuStrip = _trayMenu,
                Visible = _settings.ShowTrayIcon
            };
            _trayIcon.DoubleClick += OnTrayDoubleClick;
            UpdateTrayMenu();
        }

        private void OnStartupTimerTick(object sender, EventArgs e)
        {
            if (_startupTimer == null) return;
            _startupTimer.Stop();
            _startupTimer.Dispose();
            _startupTimer = null;

            if (!string.IsNullOrEmpty(_startupWarning))
            {
                MessageBox.Show(_startupWarning, "HideIcons", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                _startupWarning = null;
            }
        }

        private string BuildTooltip()
        {
            string text = "HideIcons — " + HotkeyInput.FormatHotkey(_settings.HotkeyModifiers, _settings.HotkeyKey);
            return text.Length > 63 ? text.Substring(0, 63) : text;
        }

        private void UpdateTrayMenu()
        {
            if (_toggleMenuItem != null)
                _toggleMenuItem.Text = _settings.IconsHidden ? "Показать значки" : "Скрыть значки";
            if (_trayIcon != null)
                _trayIcon.Text = BuildTooltip();
        }

        private void UpdateTrayState()
        {
            if (_trayIcon != null)
                _trayIcon.Visible = _settings.ShowTrayIcon;
            UpdateTrayMenu();
        }

        /// <summary>Приводит видимость значков и панели задач к текущим настройкам.</summary>
        private void ApplyDesktopState()
        {
            DesktopController.SetIconsVisible(!_settings.IconsHidden, _settings.HiddenMonitors);
            DesktopController.SetTaskbarVisible(!_settings.TaskbarHidden, _settings.HiddenMonitors);
        }

        private void OnHotkey()
        {
            bool hide = !_settings.IconsHidden;
            _settings.IconsHidden = hide;
            DesktopController.SetIconsVisible(!hide, _settings.HiddenMonitors);

            if (_settings.HideTaskbar)
            {
                _settings.TaskbarHidden = hide;
            }
            else
            {
                _settings.TaskbarHidden = false;
            }
            DesktopController.SetTaskbarVisible(!_settings.TaskbarHidden, _settings.HiddenMonitors);

            UpdateTrayMenu();
            SaveQuietly();
        }

        private void ReapplyHiddenState()
        {
            _settings.TaskbarHidden = _settings.HideTaskbar && _settings.IconsHidden;
            ApplyDesktopState();
            UpdateTrayState();
        }

        private void OnExplorerRestarted()
        {
            // Проводник мог ещё не успеть создать значки и панель задач — повторяем сразу и с небольшой задержкой.
            ReapplyHiddenState();
            if (_reapplyTimer == null)
            {
                _reapplyTimer = new Timer { Interval = 800 };
                _reapplyTimer.Tick += delegate
                {
                    if (_reapplyTimer != null) _reapplyTimer.Stop();
                    ReapplyHiddenState();
                };
            }
            _reapplyTimer.Stop();
            _reapplyTimer.Start();
        }

        private void OnDisplaySettingsChanged(object sender, EventArgs e)
        {
            try
            {
                if (_hotkeyWindow != null && _hotkeyWindow.IsHandleCreated && !_hotkeyWindow.IsDisposed)
                    _hotkeyWindow.BeginInvoke(new Action(ReapplyHiddenState));
            }
            catch { }
        }

        private void OnTrayDoubleClick(object sender, EventArgs e)
        {
            if (e is MouseEventArgs && ((MouseEventArgs)e).Button == MouseButtons.Left)
                OnOpenSettingsRequested();
        }

        private void OnOpenSettings(object sender, EventArgs e)
        {
            OnOpenSettingsRequested();
        }

        private void OnOpenSettingsRequested()
        {
            if (_settingsOpen) return;
            _settingsOpen = true;
            try
            {
                using (var form = new MainForm(_settings, IsHotkeyAvailable, ApplyNewSettings))
                {
                    form.ShowDialog();
                }
            }
            finally
            {
                _settingsOpen = false;
                UpdateTrayState();
            }
        }

        private bool IsHotkeyAvailable(uint modifiers, uint key)
        {
            if (_hotkeyWindow.IsRegistered &&
                modifiers == _hotkeyWindow.CurrentModifiers && key == _hotkeyWindow.CurrentKey)
                return true;
            return _hotkeyWindow.IsAvailable(modifiers, key);
        }

        /// <summary>Применяет новые настройки. Возвращает текст ошибки или null при успехе.</summary>
        private string ApplyNewSettings(AppSettings candidate)
        {
            AppSettings old = _settings;

            bool hadHotkey = _hotkeyWindow.IsRegistered;
            uint oldMods = hadHotkey ? _hotkeyWindow.CurrentModifiers : old.HotkeyModifiers;
            uint oldKey = hadHotkey ? _hotkeyWindow.CurrentKey : old.HotkeyKey;
            bool hotkeyChanged = !hadHotkey || candidate.HotkeyModifiers != oldMods || candidate.HotkeyKey != oldKey;

            StartupMode oldStartup = StartupManager.GetMode();
            StartupMode newStartup = (StartupMode)Math.Max(0, Math.Min(2, candidate.StartupMode));
            bool startupChanged = StartupManager.NeedsChange(newStartup);

            string error;

            // 1. Горячая клавиша
            if (hotkeyChanged && !_hotkeyWindow.TrySetHotkey(candidate.HotkeyModifiers, candidate.HotkeyKey, out error))
            {
                return "Не удалось назначить горячую клавишу " +
                    HotkeyInput.FormatHotkey(candidate.HotkeyModifiers, candidate.HotkeyKey) + ": " +
                    StartupManager.WithPeriod(error);
            }

            // 2. Автозапуск (обычный режим — реестр, высокий приоритет — задание планировщика)
            if (startupChanged && !StartupManager.ApplyMode(newStartup, out error))
            {
                RollbackHotkey(hotkeyChanged, hadHotkey, oldMods, oldKey);
                return "Не удалось изменить автозапуск.\n\n" + StartupManager.WithPeriod(error);
            }

            // Состояние «прямо сейчас» берём из работающего экземпляра, а не из копии в диалоге.
            candidate.IconsHidden = old.IconsHidden;
            candidate.TaskbarHidden = old.TaskbarHidden;
            candidate.StartupMode = (int)newStartup;
            if (candidate.HiddenMonitors != null && candidate.HiddenMonitors.Length == 0) candidate.HiddenMonitors = null;

            // 3. Сохранение на диск
            try
            {
                SettingsManager.Save(candidate);
            }
            catch (Exception ex)
            {
                if (startupChanged)
                {
                    string ignored;
                    try { StartupManager.ApplyMode(oldStartup, out ignored); } catch { }
                }
                RollbackHotkey(hotkeyChanged, hadHotkey, oldMods, oldKey);
                return "Не удалось сохранить настройки: " + StartupManager.WithPeriod(ex.Message);
            }

            // 4. Применяем изменения на рабочем столе (мониторы и панель задач)
            candidate.TaskbarHidden = candidate.HideTaskbar && candidate.IconsHidden;
            _settings = candidate;
            ApplyDesktopState();
            UpdateTrayState();
            return null;
        }

        private void RollbackHotkey(bool hotkeyChanged, bool hadHotkey, uint oldMods, uint oldKey)
        {
            if (!hotkeyChanged) return;
            string ignored;
            if (hadHotkey) _hotkeyWindow.TrySetHotkey(oldMods, oldKey, out ignored);
            else _hotkeyWindow.Unregister();
        }

        private void SaveQuietly()
        {
            try { SettingsManager.Save(_settings); }
            catch { /* не мешаем работе, если файл временно недоступен */ }
        }

        private void RestoreDesktop()
        {
            try
            {
                DesktopController.SetIconsVisible(true, null);
                DesktopController.SetTaskbarVisible(true, null);
            }
            catch { }
        }

        protected override void ExitThreadCore()
        {
            // Пункт меню «Выход»: возвращаем значки и панель задач до завершения цикла сообщений.
            RestoreDesktop();
            base.ExitThreadCore();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;

                // После выхода из программы рабочий стол и панель задач должны остаться видимыми.
                RestoreDesktop();

                if (_startupTimer != null)
                {
                    _startupTimer.Stop();
                    _startupTimer.Dispose();
                    _startupTimer = null;
                }
                if (_reapplyTimer != null)
                {
                    _reapplyTimer.Stop();
                    _reapplyTimer.Dispose();
                    _reapplyTimer = null;
                }

                if (_hotkeyWindow != null)
                {
                    _hotkeyWindow.OnHotkeyPressed -= OnHotkey;
                    _hotkeyWindow.OnShowSettingsRequested -= OnOpenSettingsRequested;
                    _hotkeyWindow.OnExplorerRestarted -= OnExplorerRestarted;
                    _hotkeyWindow.Dispose();
                }

                if (_trayIcon != null)
                {
                    _trayIcon.Visible = false;
                    _trayIcon.DoubleClick -= OnTrayDoubleClick;
                    _trayIcon.Dispose();
                    _trayIcon = null;
                }
                if (_trayMenu != null)
                {
                    _trayMenu.Dispose();
                    _trayMenu = null;
                }
                if (_trayIconImage != null)
                {
                    _trayIconImage.Dispose();
                    _trayIconImage = null;
                }
            }
            base.Dispose(disposing);
        }
    }
}
