using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

/// <summary>Скрытие и показ значков рабочего стола и панели задач (в том числе на выбранных мониторах).</summary>
public static class DesktopController
{
    [StructLayout(LayoutKind.Sequential)]
    private struct RECT { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT { public int X, Y; }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr FindWindow(string cls, string title);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr FindWindowEx(IntPtr parent, IntPtr child, string cls, string title);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr hwnd, int cmd);

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(IntPtr hwnd);

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr hwnd, out RECT rect);

    [DllImport("user32.dll")]
    private static extern int SetWindowRgn(IntPtr hwnd, IntPtr hRgn, bool redraw);

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint flags);

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromPoint(POINT pt, uint flags);

    [DllImport("gdi32.dll")]
    private static extern IntPtr CreateRectRgn(int left, int top, int right, int bottom);

    [DllImport("gdi32.dll")]
    private static extern int CombineRgn(IntPtr dest, IntPtr src1, IntPtr src2, int mode);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteObject(IntPtr hObject);

    private const int SW_HIDE = 0;
    private const int SW_SHOW = 5;
    private const uint MONITOR_DEFAULTTONEAREST = 2;
    private const int RGN_OR = 2;

    private struct TaskbarEntry
    {
        public IntPtr Handle;
        public IntPtr Monitor;
    }

    /// <summary>
    /// Мониторы, на которых нужно скрыть значки и панель задач.
    /// Пустой или null-список — все мониторы; если ни одно имя не найдено среди текущих мониторов — тоже все.
    /// </summary>
    public static List<Screen> ResolveMonitors(string[] hiddenMonitors)
    {
        var all = Screen.AllScreens;
        var result = new List<Screen>();
        if (hiddenMonitors == null || hiddenMonitors.Length == 0)
        {
            result.AddRange(all);
            return result;
        }
        foreach (var screen in all)
        {
            foreach (string name in hiddenMonitors)
            {
                if (string.Equals(name, screen.DeviceName, StringComparison.OrdinalIgnoreCase))
                {
                    result.Add(screen);
                    break;
                }
            }
        }
        if (result.Count == 0) result.AddRange(all);
        return result;
    }

    public static bool IsIconsVisible()
    {
        IntPtr listView = GetDesktopListView();
        return listView != IntPtr.Zero && IsWindowVisible(listView);
    }

    /// <summary>
    /// Показывает значки на всех мониторах (visible = true) либо прячет их на выбранных мониторах.
    /// Значки рабочего стола — одно окно на весь виртуальный экран, поэтому для частичного скрытия
    /// окну задаётся область отсечения из мониторов, где значки должны остаться видимыми.
    /// </summary>
    public static void SetIconsVisible(bool visible, string[] hiddenMonitors = null)
    {
        IntPtr listView = GetDesktopListView();
        if (listView == IntPtr.Zero) return;

        if (visible)
        {
            SetWindowRgn(listView, IntPtr.Zero, true);
            ShowWindow(listView, SW_SHOW);
            return;
        }

        var all = Screen.AllScreens;
        var target = ResolveMonitors(hiddenMonitors);
        if (target.Count >= all.Length)
        {
            // Скрываем целиком — самый надёжный способ.
            SetWindowRgn(listView, IntPtr.Zero, true);
            ShowWindow(listView, SW_HIDE);
            return;
        }

        RECT winRect;
        if (!GetWindowRect(listView, out winRect))
        {
            ShowWindow(listView, SW_HIDE);
            return;
        }

        IntPtr region = IntPtr.Zero;
        foreach (var screen in all)
        {
            if (IsTarget(screen, target)) continue; // этот монитор скрываем — исключаем из области
            Rectangle b = screen.Bounds;
            IntPtr part = CreateRectRgn(
                b.Left - winRect.Left, b.Top - winRect.Top,
                b.Right - winRect.Left, b.Bottom - winRect.Top);
            if (part == IntPtr.Zero) continue;
            if (region == IntPtr.Zero)
            {
                region = part;
            }
            else
            {
                CombineRgn(region, region, part, RGN_OR);
                DeleteObject(part);
            }
        }

        if (region == IntPtr.Zero)
        {
            SetWindowRgn(listView, IntPtr.Zero, true);
            ShowWindow(listView, SW_HIDE);
            return;
        }

        ShowWindow(listView, SW_SHOW);
        // При успехе система сама владеет регионом; при ошибке его нужно освободить.
        if (SetWindowRgn(listView, region, true) == 0) DeleteObject(region);
    }

    public static bool IsTaskbarVisible()
    {
        IntPtr main = FindWindow("Shell_TrayWnd", null);
        return main != IntPtr.Zero && IsWindowVisible(main);
    }

    /// <summary>
    /// Показывает панель задач на всех мониторах (visible = true) либо прячет её на выбранных мониторах.
    /// Основная панель — Shell_TrayWnd, панели на остальных мониторах — Shell_SecondaryTrayWnd.
    /// </summary>
    public static void SetTaskbarVisible(bool visible, string[] hiddenMonitors = null)
    {
        var all = Screen.AllScreens;
        var target = ResolveMonitors(hiddenMonitors);
        bool hideAll = !visible && target.Count >= all.Length;

        foreach (var entry in EnumerateTaskbars())
        {
            bool hide = false;
            if (!visible)
            {
                if (hideAll) hide = true;
                else hide = IsHiddenMonitor(entry.Monitor, target);
            }
            ShowWindow(entry.Handle, hide ? SW_HIDE : SW_SHOW);
        }
    }

    private static bool IsTarget(Screen screen, List<Screen> target)
    {
        foreach (var t in target)
            if (string.Equals(t.DeviceName, screen.DeviceName, StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

    private static bool IsHiddenMonitor(IntPtr hMonitor, List<Screen> target)
    {
        if (hMonitor == IntPtr.Zero) return false;
        foreach (var screen in target)
        {
            Rectangle b = screen.Bounds;
            var center = new POINT { X = b.Left + b.Width / 2, Y = b.Top + b.Height / 2 };
            if (MonitorFromPoint(center, MONITOR_DEFAULTTONEAREST) == hMonitor) return true;
        }
        return false;
    }

    private static List<TaskbarEntry> EnumerateTaskbars()
    {
        var list = new List<TaskbarEntry>();
        IntPtr main = FindWindow("Shell_TrayWnd", null);
        if (main != IntPtr.Zero)
            list.Add(new TaskbarEntry { Handle = main, Monitor = MonitorFromWindow(main, MONITOR_DEFAULTTONEAREST) });

        IntPtr secondary = IntPtr.Zero;
        while ((secondary = FindWindowEx(IntPtr.Zero, secondary, "Shell_SecondaryTrayWnd", null)) != IntPtr.Zero)
            list.Add(new TaskbarEntry { Handle = secondary, Monitor = MonitorFromWindow(secondary, MONITOR_DEFAULTTONEAREST) });

        return list;
    }

    private static IntPtr GetDesktopListView()
    {
        IntPtr progman = FindWindowEx(IntPtr.Zero, IntPtr.Zero, "Progman", null);
        IntPtr defView = FindWindowEx(progman, IntPtr.Zero, "SHELLDLL_DefView", null);
        if (defView == IntPtr.Zero)
        {
            IntPtr workerW = IntPtr.Zero;
            while ((workerW = FindWindowEx(IntPtr.Zero, workerW, "WorkerW", null)) != IntPtr.Zero)
            {
                defView = FindWindowEx(workerW, IntPtr.Zero, "SHELLDLL_DefView", null);
                if (defView != IntPtr.Zero) break;
            }
        }
        if (defView == IntPtr.Zero) return IntPtr.Zero;
        return FindWindowEx(defView, IntPtr.Zero, "SysListView32", null);
    }
}
