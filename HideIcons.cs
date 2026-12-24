using System;
using System.Threading;
using System.Windows.Forms;

namespace DesktopIconToggle
{
    static class Program
    {
        private const string MutexName = @"Local\DesktopIconToggle.HideIcons.SingleInstance";

        [STAThread]
        static int Main(string[] args)
        {
            // Вспомогательный режим для задания планировщика с повышением прав (UAC):
            // работает до проверки одиночного экземпляра и ничего не показывает.
            if (args != null)
            {
                foreach (string arg in args)
                {
                    if (StartupManager.IsTaskHelperArgument(arg))
                        return StartupManager.RunTaskHelper(arg);
                }
            }

            bool createdNew;
            using (var mutex = new Mutex(true, MutexName, out createdNew))
            {
                if (!createdNew)
                {
                    // Второй экземпляр не запускаем: просим первый открыть окно настроек.
                    if (!HotkeyWindow.RequestShowSettings())
                    {
                        MessageBox.Show(
                            "HideIcons уже запущен. Не удалось открыть его окно настроек — попробуйте ещё раз через несколько секунд.",
                            "HideIcons", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }
                    return 0;
                }

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);

                bool openSettings = false;
                if (args != null)
                {
                    foreach (string arg in args)
                    {
                        if (string.Equals(arg, "--settings", StringComparison.OrdinalIgnoreCase) ||
                            string.Equals(arg, "-s", StringComparison.OrdinalIgnoreCase))
                        {
                            openSettings = true;
                            break;
                        }
                    }
                }

                Application.Run(new TrayApplicationContext(openSettings));
            }
            return 0;
        }
    }
}
