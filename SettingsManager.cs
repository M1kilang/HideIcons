using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

public class AppSettings
{
    public uint HotkeyModifiers { get; set; } = 0x0002 | 0x0001; // Ctrl + Alt
    public uint HotkeyKey { get; set; } = 0x44;                  // D
    public bool HideTaskbar { get; set; } = false;
    public bool ShowTrayIcon { get; set; } = true;

    // Автозапуск: 0 — выключен, 1 — обычный (реестр текущего пользователя), 2 — высокий приоритет (планировщик Windows).
    public int StartupMode { get; set; } = 0;

    // Мониторы, на которых скрываются значки и панель задач (DeviceName из Screen.AllScreens).
    // null или пустой массив — все мониторы.
    public string[] HiddenMonitors { get; set; } = null;

    // Текущее состояние рабочего стола (не редактируется в окне настроек).
    public bool IconsHidden { get; set; } = false;
    public bool TaskbarHidden { get; set; } = false;

    public AppSettings Clone()
    {
        var copy = (AppSettings)MemberwiseClone();
        copy.HiddenMonitors = HiddenMonitors == null ? null : (string[])HiddenMonitors.Clone();
        return copy;
    }
}

public static class SettingsManager
{
    private const string AppFolder = "DesktopIconToggle";
    private const string FileName = "settings.json";

    private static readonly JsonSerializerOptions WriteOptions = new JsonSerializerOptions
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    /// <summary>Папка с настройками в профиле пользователя (%APPDATA%\DesktopIconToggle).</summary>
    public static string ConfigDirectory
    {
        get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), AppFolder); }
    }

    public static string ConfigPath
    {
        get { return Path.Combine(ConfigDirectory, FileName); }
    }

    private static string LegacyPath
    {
        get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, FileName); }
    }

    public static AppSettings Load()
    {
        AppSettings settings = TryLoad(ConfigPath);
        if (settings != null) return Sanitize(settings);

        // Однократный перенос настроек из старого места (рядом с exe).
        if (!PathsEqual(ConfigPath, LegacyPath) && File.Exists(LegacyPath))
        {
            settings = TryLoad(LegacyPath);
            if (settings != null)
            {
                settings = Sanitize(settings);
                try { Save(settings); } catch { }
                return settings;
            }
        }
        return new AppSettings();
    }

    public static void Save(AppSettings settings)
    {
        Directory.CreateDirectory(ConfigDirectory);
        string json = JsonSerializer.Serialize(settings, WriteOptions);
        string tempPath = ConfigPath + ".tmp";
        File.WriteAllText(tempPath, json, new UTF8Encoding(false));
        try
        {
            if (File.Exists(ConfigPath)) File.Replace(tempPath, ConfigPath, null);
            else File.Move(tempPath, ConfigPath);
        }
        catch
        {
            try
            {
                if (File.Exists(ConfigPath)) File.Delete(ConfigPath);
                File.Move(tempPath, ConfigPath);
            }
            finally
            {
                try { if (File.Exists(tempPath)) File.Delete(tempPath); } catch { }
            }
        }
    }

    private static AppSettings TryLoad(string path)
    {
        if (!File.Exists(path)) return null;
        try
        {
            string json = File.ReadAllText(path);
            AppSettings settings = null;
            bool hasStartupMode = false;
            bool legacyRunAtStartup = false;

            using (var doc = JsonDocument.Parse(json))
            {
                if (doc.RootElement.ValueKind != JsonValueKind.Object) return new AppSettings();
                JsonElement value;
                hasStartupMode = doc.RootElement.TryGetProperty("StartupMode", out value);
                if (doc.RootElement.TryGetProperty("RunAtWindowsStartup", out value) && value.ValueKind == JsonValueKind.True)
                    legacyRunAtStartup = true;
            }

            settings = JsonSerializer.Deserialize<AppSettings>(json) ?? new AppSettings();

            // Миграция со старых версий: булев RunAtWindowsStartup -> StartupMode = 1 (обычный автозапуск).
            // Старое поле LaunchPriority (приоритет процесса) больше не используется и просто игнорируется.
            if (!hasStartupMode && legacyRunAtStartup) settings.StartupMode = 1;
            return settings;
        }
        catch
        {
            // Сохраняем копию повреждённого файла, чтобы не потерять данные пользователя.
            try { File.Copy(path, path + ".bak-" + DateTime.Now.ToString("yyyyMMdd-HHmmss"), true); } catch { }
            return null;
        }
    }

    private static AppSettings Sanitize(AppSettings s)
    {
        if (s.HotkeyModifiers == 0 || (s.HotkeyModifiers & ~0x000Fu) != 0 || s.HotkeyKey == 0 || s.HotkeyKey > 0xFF)
        {
            s.HotkeyModifiers = 0x0003;
            s.HotkeyKey = 0x44;
        }
        if (s.StartupMode < 0 || s.StartupMode > 2) s.StartupMode = 0;

        // Список мониторов: убираем пустые и повторяющиеся имена; пустой список означает «все мониторы».
        if (s.HiddenMonitors != null)
        {
            var clean = new List<string>();
            foreach (string raw in s.HiddenMonitors)
            {
                if (string.IsNullOrWhiteSpace(raw)) continue;
                string name = raw.Trim();
                bool exists = false;
                foreach (string item in clean)
                    if (string.Equals(item, name, StringComparison.OrdinalIgnoreCase)) { exists = true; break; }
                if (!exists && clean.Count < 64) clean.Add(name);
            }
            s.HiddenMonitors = clean.Count == 0 ? null : clean.ToArray();
        }

        if (!s.IconsHidden) s.TaskbarHidden = false;
        if (!s.HideTaskbar) s.TaskbarHidden = false;
        return s;
    }

    private static bool PathsEqual(string a, string b)
    {
        try
        {
            return string.Equals(Path.GetFullPath(a), Path.GetFullPath(b), StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }
}
