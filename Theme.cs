using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace DesktopIconToggle
{
    /// <summary>Цвета, шрифты и общие вспомогательные методы отрисовки интерфейса.</summary>
    internal static class Theme
    {
        // Нейтральная серая палитра (без сине-фиолетовых оттенков)
        public static readonly Color ContentBg = Color.FromArgb(24, 24, 26);        // #18181A
        public static readonly Color SidebarTop = Color.FromArgb(37, 37, 40);       // #252528
        public static readonly Color SidebarBottom = Color.FromArgb(26, 26, 28);    // #1A1A1C
        public static readonly Color SidebarBorder = Color.FromArgb(46, 46, 50);    // #2E2E32

        public static readonly Color CardBg = Color.FromArgb(32, 32, 35);           // #202023
        public static readonly Color CardBgHover = Color.FromArgb(38, 38, 42);      // #26262A
        public static readonly Color CardBorder = Color.FromArgb(48, 48, 53);       // #303035
        public static readonly Color CardBorderHover = Color.FromArgb(78, 78, 86);  // #4E4E56

        public static readonly Color FieldBg = Color.FromArgb(22, 22, 24);          // #161618
        public static readonly Color RowDivider = Color.FromArgb(46, 46, 51);       // #2E2E33
        public static readonly Color ToggleOff = Color.FromArgb(59, 59, 66);        // #3B3B42

        public static readonly Color Text = Color.FromArgb(243, 243, 245);          // #F3F3F5
        public static readonly Color TextSoft = Color.FromArgb(205, 205, 210);      // #CDCDD2
        public static readonly Color TextMuted = Color.FromArgb(154, 154, 162);     // #9A9AA2
        public static readonly Color TextDim = Color.FromArgb(106, 106, 114);       // #6A6A72

        public static readonly Color Accent = Color.FromArgb(222, 222, 228);        // #DEDEE4
        public static readonly Color Accent2 = Color.FromArgb(176, 176, 184);       // #B0B0B8
        public static readonly Color AccentBright = Color.FromArgb(245, 245, 248);  // #F5F5F8
        public static readonly Color Success = Color.FromArgb(126, 184, 154);       // #7EB89A
        public static readonly Color Warning = Color.FromArgb(214, 164, 92);        // #D6A45C
        public static readonly Color Danger = Color.FromArgb(217, 124, 124);        // #D97C7C

        // Компактная типографика
        public static readonly Font FontPageTitle = new Font("Segoe UI", 15f, FontStyle.Bold, GraphicsUnit.Point);
        public static readonly Font FontPageSubtitle = new Font("Segoe UI", 8.25f, FontStyle.Regular, GraphicsUnit.Point);
        public static readonly Font FontBrand = new Font("Segoe UI", 10.5f, FontStyle.Bold, GraphicsUnit.Point);
        public static readonly Font FontBrandSub = new Font("Segoe UI", 7.5f, FontStyle.Regular, GraphicsUnit.Point);
        public static readonly Font FontNav = new Font("Segoe UI", 9f, FontStyle.Regular, GraphicsUnit.Point);
        public static readonly Font FontNavSelected = new Font("Segoe UI", 9f, FontStyle.Bold, GraphicsUnit.Point);
        public static readonly Font FontCardTitle = new Font("Segoe UI", 10f, FontStyle.Bold, GraphicsUnit.Point);
        public static readonly Font FontCardDesc = new Font("Segoe UI", 8.25f, FontStyle.Regular, GraphicsUnit.Point);
        public static readonly Font FontRowTitle = new Font("Segoe UI", 8.75f, FontStyle.Bold, GraphicsUnit.Point);
        public static readonly Font FontRowDesc = new Font("Segoe UI", 7.75f, FontStyle.Regular, GraphicsUnit.Point);
        public static readonly Font FontBody = new Font("Segoe UI", 8.75f, FontStyle.Regular, GraphicsUnit.Point);
        public static readonly Font FontBodyBold = new Font("Segoe UI", 8.75f, FontStyle.Bold, GraphicsUnit.Point);
        public static readonly Font FontSmall = new Font("Segoe UI", 7.75f, FontStyle.Regular, GraphicsUnit.Point);
        public static readonly Font FontTiny = new Font("Segoe UI", 7.25f, FontStyle.Regular, GraphicsUnit.Point);
        public static readonly Font FontInput = new Font("Segoe UI", 9.25f, FontStyle.Regular, GraphicsUnit.Point);
        public static readonly Font FontInputBold = new Font("Segoe UI", 9.25f, FontStyle.Bold, GraphicsUnit.Point);
        public static readonly Font FontButton = new Font("Segoe UI", 8.75f, FontStyle.Bold, GraphicsUnit.Point);
        public static readonly Font FontOptionTitle = new Font("Segoe UI", 9f, FontStyle.Bold, GraphicsUnit.Point);
        public static readonly Font FontOptionDesc = new Font("Segoe UI", 7.5f, FontStyle.Regular, GraphicsUnit.Point);
        public static readonly Font FontChipTitle = new Font("Segoe UI", 8.5f, FontStyle.Bold, GraphicsUnit.Point);
        public static readonly Font FontChipSub = new Font("Segoe UI", 7.25f, FontStyle.Regular, GraphicsUnit.Point);
        public static readonly Font FontAboutName = new Font("Segoe UI", 14f, FontStyle.Bold, GraphicsUnit.Point);
        public static readonly Font FontDialogTitle = new Font("Segoe UI", 12f, FontStyle.Bold, GraphicsUnit.Point);
        public static readonly Font FontDialogBody = new Font("Segoe UI", 8.75f, FontStyle.Regular, GraphicsUnit.Point);
        public static readonly Font FontDialogSmall = new Font("Segoe UI", 8.25f, FontStyle.Regular, GraphicsUnit.Point);

        public static GraphicsPath RoundRect(RectangleF r, float radius)
        {
            var path = new GraphicsPath();
            float d = Math.Min(radius * 2f, Math.Min(r.Width, r.Height));
            if (d <= 0.01f)
            {
                path.AddRectangle(r);
                return path;
            }
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        public static Label MakeLabel(string text, int x, int y, int w, int h, Font font, Color color, Color back,
            ContentAlignment align = ContentAlignment.MiddleLeft)
        {
            return new Label
            {
                Text = text,
                Location = new Point(x, y),
                Size = new Size(w, h),
                Font = font,
                ForeColor = color,
                BackColor = back,
                AutoSize = false,
                UseMnemonic = false,
                TextAlign = align
            };
        }
    }

    /// <summary>Загрузка иконки приложения из встроенного ресурса (app.ico) с запасными вариантами.</summary>
    public static class AppIcon
    {
        private static byte[] _bytes;

        private static byte[] IconBytes
        {
            get
            {
                if (_bytes != null) return _bytes;
                try
                {
                    var asm = Assembly.GetExecutingAssembly();
                    string name = null;
                    foreach (var n in asm.GetManifestResourceNames())
                    {
                        if (n.EndsWith("app.ico", StringComparison.OrdinalIgnoreCase)) { name = n; break; }
                    }
                    if (name != null)
                    {
                        using (var s = asm.GetManifestResourceStream(name))
                        using (var ms = new MemoryStream())
                        {
                            if (s != null)
                            {
                                s.CopyTo(ms);
                                _bytes = ms.ToArray();
                            }
                        }
                    }
                }
                catch { _bytes = null; }

                if (_bytes == null)
                {
                    try
                    {
                        string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "app.ico");
                        if (File.Exists(path)) _bytes = File.ReadAllBytes(path);
                    }
                    catch { }
                }
                return _bytes;
            }
        }

        public static Icon LoadIcon(int size)
        {
            try
            {
                var bytes = IconBytes;
                if (bytes != null)
                    return new Icon(new MemoryStream(bytes), new Size(size, size));
            }
            catch { }
            try
            {
                var exeIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                if (exeIcon != null) return exeIcon;
            }
            catch { }
            return (Icon)SystemIcons.Application.Clone();
        }

        public static Bitmap LoadBitmap(int size)
        {
            using (var icon = LoadIcon(size))
                return icon.ToBitmap();
        }
    }

    internal static class NativeMethods
    {
        public const int WM_NCLBUTTONDOWN = 0xA1;
        public const int HTCAPTION = 0x2;

        [DllImport("user32.dll")]
        public static extern bool ReleaseCapture();

        [DllImport("user32.dll")]
        public static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern IntPtr FindWindow(string lpClassName, string lpWindowName);

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern bool PostMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern int RegisterWindowMessage(string lpString);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        [DllImport("user32.dll")]
        public static extern short GetAsyncKeyState(int vKey);
    }
}
