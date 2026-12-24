using System;
using System.ComponentModel;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace DesktopIconToggle
{
    /// <summary>
    /// Скрытое окно-приёмник сообщений: принимает WM_HOTKEY, запрос на открытие настроек
    /// от повторно запущенного экземпляра и уведомление о перезапуске проводника.
    /// </summary>
    public class HotkeyWindow : Form
    {
        public const string WindowTitle = "DesktopIconToggle_HiddenHost_v1";

        private const int WM_HOTKEY = 0x0312;
        private const int HotkeyIdA = 0x4D31;
        private const int HotkeyIdB = 0x4D32;
        private const int HotkeyIdTest = 0x4D3F;

        public static readonly int ShowSettingsMessage = NativeMethods.RegisterWindowMessage("DesktopIconToggle_ShowSettings_v1");
        public static readonly int TaskbarCreatedMessage = NativeMethods.RegisterWindowMessage("TaskbarCreated");

        public event Action OnHotkeyPressed;
        public event Action OnShowSettingsRequested;
        public event Action OnExplorerRestarted;

        private int _activeId;

        public uint CurrentModifiers { get; private set; }
        public uint CurrentKey { get; private set; }
        public bool IsRegistered { get { return _activeId != 0; } }

        public HotkeyWindow()
        {
            // Окно никогда не показывается — оно нужно только для получения сообщений.
            Text = WindowTitle;
            ShowInTaskbar = false;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            Location = new Point(-32000, -32000);
            Size = new Size(1, 1);
            WindowState = FormWindowState.Minimized;
            var unused = Handle; // принудительно создаём дескриптор окна
        }

        public bool RegisterInitial(uint modifiers, uint key, out string error)
        {
            error = null;
            if (modifiers == 0 || key == 0)
            {
                error = "комбинация не задана.";
                return false;
            }
            if (!NativeMethods.RegisterHotKey(Handle, HotkeyIdA, modifiers, key))
            {
                error = DescribeError(Marshal.GetLastWin32Error());
                return false;
            }
            _activeId = HotkeyIdA;
            CurrentModifiers = modifiers;
            CurrentKey = key;
            return true;
        }

        /// <summary>Пытается назначить новую комбинацию. При ошибке старая комбинация продолжает работать.</summary>
        public bool TrySetHotkey(uint modifiers, uint key, out string error)
        {
            error = null;
            if (modifiers == 0 || key == 0)
            {
                error = "комбинация не задана.";
                return false;
            }
            if (_activeId != 0 && modifiers == CurrentModifiers && key == CurrentKey)
                return true;

            int newId = _activeId == HotkeyIdA ? HotkeyIdB : HotkeyIdA;
            if (!NativeMethods.RegisterHotKey(Handle, newId, modifiers, key))
            {
                error = DescribeError(Marshal.GetLastWin32Error());
                return false;
            }
            if (_activeId != 0)
                NativeMethods.UnregisterHotKey(Handle, _activeId);

            _activeId = newId;
            CurrentModifiers = modifiers;
            CurrentKey = key;
            return true;
        }

        /// <summary>Проверяет, свободна ли комбинация (не меняя текущую регистрацию).</summary>
        public bool IsAvailable(uint modifiers, uint key)
        {
            if (modifiers == 0 || key == 0) return false;
            if (_activeId != 0 && modifiers == CurrentModifiers && key == CurrentKey) return true;
            if (!NativeMethods.RegisterHotKey(Handle, HotkeyIdTest, modifiers, key)) return false;
            NativeMethods.UnregisterHotKey(Handle, HotkeyIdTest);
            return true;
        }

        public void Unregister()
        {
            if (_activeId == 0) return;
            NativeMethods.UnregisterHotKey(Handle, _activeId);
            _activeId = 0;
        }

        private static string DescribeError(int code)
        {
            if (code == 1409) return "комбинация уже занята другой программой.";
            if (code == 0) return "не удалось зарегистрировать комбинацию.";
            return new Win32Exception(code).Message;
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_HOTKEY)
            {
                if (m.WParam.ToInt32() == _activeId)
                {
                    var handler = OnHotkeyPressed;
                    if (handler != null) handler();
                }
            }
            else if (ShowSettingsMessage != 0 && m.Msg == ShowSettingsMessage)
            {
                BeginInvokeSafe(OnShowSettingsRequested);
            }
            else if (TaskbarCreatedMessage != 0 && m.Msg == TaskbarCreatedMessage)
            {
                BeginInvokeSafe(OnExplorerRestarted);
            }
            base.WndProc(ref m);
        }

        private void BeginInvokeSafe(Action action)
        {
            if (action == null) return;
            try
            {
                if (IsHandleCreated && !IsDisposed)
                    BeginInvoke(new Action(action));
            }
            catch (InvalidOperationException) { }
        }

        /// <summary>Просит уже запущенный экземпляр открыть настройки. Возвращает false, если он не найден.</summary>
        public static bool RequestShowSettings()
        {
            for (int i = 0; i < 50; i++)
            {
                IntPtr hwnd = NativeMethods.FindWindow(null, WindowTitle);
                if (hwnd != IntPtr.Zero)
                {
                    return NativeMethods.PostMessage(hwnd, ShowSettingsMessage, IntPtr.Zero, IntPtr.Zero);
                }
                Thread.Sleep(100);
            }
            return false;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) Unregister();
            base.Dispose(disposing);
        }
    }
}
