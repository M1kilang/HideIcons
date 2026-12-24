using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Security;
using System.Security.Principal;
using System.Text;
using System.Xml.Linq;
using Microsoft.Win32;

namespace DesktopIconToggle
{
    public enum StartupMode
    {
        Disabled = 0,
        Normal = 1,
        HighPriority = 2
    }

    /// <summary>
    /// Автозапуск HideIcons вместе с Windows в двух режимах:
    /// 1) обычный — значение в разделе автозагрузки реестра текущего пользователя (HKCU\...\Run);
    /// 2) высокий приоритет — задание планировщика Windows с приоритетом процесса «Высокий»,
    ///    запускаемое при входе любой учётной записи компьютера (как «высокий приоритет» в Wallpaper Engine).
    /// Режимы взаимоисключающие.
    /// </summary>
    public static class StartupManager
    {
        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string RunValueName = "HideIcons";

        public const string TaskName = "HideIcons";
        private const string UsersGroupSid = "S-1-5-32-545"; // BUILTIN\Users
        private const int TaskPriorityHigh = 1;              // в планировщике: 1 — High, 4 — Normal

        private const string InstallSwitch = "--task-install";
        private const string DeleteSwitch = "--task-delete";

        private static string CurrentExePath
        {
            get { return Assembly.GetExecutingAssembly().Location; }
        }

        private static string CurrentExeDirectory
        {
            get { return Path.GetDirectoryName(CurrentExePath); }
        }

        private static string ErrorFilePath
        {
            get { return Path.Combine(Path.GetTempPath(), "HideIcons-task-error.txt"); }
        }

        private static Encoding OemEncoding
        {
            get
            {
                try { return Encoding.GetEncoding(CultureInfo.CurrentCulture.TextInfo.OEMCodePage); }
                catch { return Encoding.Default; }
            }
        }

        /// <summary>Добавляет точку в конце предложения, если её ещё нет.</summary>
        internal static string WithPeriod(string text)
        {
            if (string.IsNullOrEmpty(text)) return text;
            text = text.TrimEnd();
            if (text.Length == 0) return text;
            char last = text[text.Length - 1];
            if (last == '.' || last == '!' || last == '?' || last == '…') return text;
            return text + ".";
        }

        // ------------------------------------------------------------------
        //  Определение и применение режима
        // ------------------------------------------------------------------

        public static StartupMode GetMode()
        {
            if (IsHighPriorityInstalled()) return StartupMode.HighPriority;
            if (IsNormalEnabled()) return StartupMode.Normal;
            return StartupMode.Disabled;
        }

        public static bool IsHighPriorityInstalled()
        {
            XDocument doc = TryQueryTaskXml();
            return TaskXmlMatches(doc);
        }

        /// <summary>Нужно ли что-то менять в системе, чтобы получить выбранный режим.</summary>
        public static bool NeedsChange(StartupMode desired)
        {
            switch (desired)
            {
                case StartupMode.Disabled:
                    return IsNormalEnabled() || IsTaskPresent();
                case StartupMode.Normal:
                    return !IsNormalEnabled() || IsTaskPresent();
                case StartupMode.HighPriority:
                    return !IsHighPriorityInstalled() || IsNormalEnabled();
                default:
                    return false;
            }
        }

        /// <summary>Приводит автозапуск к выбранному режиму. Возвращает false и текст ошибки при неудаче.</summary>
        public static bool ApplyMode(StartupMode mode, out string error)
        {
            error = null;
            switch (mode)
            {
                case StartupMode.HighPriority:
                {
                    if (!IsHighPriorityInstalled())
                    {
                        if (!InstallTask(out error)) return false;
                    }
                    try
                    {
                        SetNormalEnabled(false);
                    }
                    catch (Exception ex)
                    {
                        string ignored;
                        DeleteTask(out ignored);
                        error = "Не удалось убрать обычный автозапуск из реестра: " + WithPeriod(ex.Message);
                        return false;
                    }
                    return true;
                }

                case StartupMode.Normal:
                {
                    try
                    {
                        SetNormalEnabled(true);
                    }
                    catch (Exception ex)
                    {
                        error = "Не удалось включить автозапуск в реестре: " + WithPeriod(ex.Message);
                        return false;
                    }
                    if (IsTaskPresent())
                    {
                        if (!DeleteTask(out error))
                        {
                            try { SetNormalEnabled(false); } catch { }
                            return false;
                        }
                    }
                    return true;
                }

                default:
                {
                    bool ok = true;
                    if (IsTaskPresent()) ok = DeleteTask(out error);
                    try
                    {
                        SetNormalEnabled(false);
                    }
                    catch (Exception ex)
                    {
                        if (ok) { error = "Не удалось отключить автозапуск в реестре: " + WithPeriod(ex.Message); ok = false; }
                    }
                    return ok;
                }
            }
        }

        // ------------------------------------------------------------------
        //  Обычный режим: HKCU\Software\Microsoft\Windows\CurrentVersion\Run
        // ------------------------------------------------------------------

        public static bool IsNormalEnabled()
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(RunKey, false))
                {
                    if (key == null) return false;
                    string value = key.GetValue(RunValueName) as string;
                    if (string.IsNullOrEmpty(value)) return false;

                    string registered = value.Trim();
                    if (registered.Length >= 2 && registered[0] == '"' && registered[registered.Length - 1] == '"')
                        registered = registered.Substring(1, registered.Length - 2);

                    return string.Equals(Path.GetFullPath(registered), Path.GetFullPath(CurrentExePath),
                        StringComparison.OrdinalIgnoreCase);
                }
            }
            catch
            {
                return false;
            }
        }

        private static void SetNormalEnabled(bool enabled)
        {
            using (var key = Registry.CurrentUser.CreateSubKey(RunKey))
            {
                if (key == null)
                    throw new InvalidOperationException("Не удалось открыть раздел автозагрузки реестра.");
                if (enabled)
                {
                    key.SetValue(RunValueName, "\"" + CurrentExePath + "\"", RegistryValueKind.String);
                }
                else
                {
                    if (key.GetValue(RunValueName) != null)
                        key.DeleteValue(RunValueName, false);
                }
            }
        }

        // ------------------------------------------------------------------
        //  Высокий приоритет: задание планировщика Windows
        // ------------------------------------------------------------------

        private static bool IsTaskPresent()
        {
            return TryQueryTaskXml() != null;
        }

        private static XDocument TryQueryTaskXml()
        {
            try
            {
                string stdout, stderr;
                int code = RunSchtasks("/Query /TN \"" + TaskName + "\" /XML", out stdout, out stderr);
                if (code != 0 || string.IsNullOrWhiteSpace(stdout)) return null;
                return XDocument.Parse(stdout);
            }
            catch
            {
                return null;
            }
        }

        private static bool TaskXmlMatches(XDocument doc)
        {
            if (doc == null || doc.Root == null) return false;
            try
            {
                XNamespace ns = doc.Root.Name.Namespace;
                foreach (var command in doc.Root.Descendants(ns + "Command"))
                {
                    string value = (command.Value ?? "").Trim().Trim('"');
                    if (string.Equals(value, CurrentExePath, StringComparison.OrdinalIgnoreCase)) return true;
                }
            }
            catch { }
            return false;
        }

        private static string BuildTaskXml()
        {
            string command = "\"" + CurrentExePath + "\"";
            string directory = CurrentExeDirectory;
            return
                "<?xml version=\"1.0\" encoding=\"UTF-16\"?>\r\n" +
                "<Task version=\"1.2\" xmlns=\"http://schemas.microsoft.com/windows/2004/02/mit/task\">\r\n" +
                "  <RegistrationInfo>\r\n" +
                "    <Author>HideIcons</Author>\r\n" +
                "    <Description>HideIcons — автозапуск с высоким приоритетом при входе в Windows</Description>\r\n" +
                "  </RegistrationInfo>\r\n" +
                "  <Triggers>\r\n" +
                "    <LogonTrigger>\r\n" +
                "      <Enabled>true</Enabled>\r\n" +
                "    </LogonTrigger>\r\n" +
                "  </Triggers>\r\n" +
                "  <Principals>\r\n" +
                "    <Principal id=\"Author\">\r\n" +
                "      <GroupId>" + UsersGroupSid + "</GroupId>\r\n" +
                "    </Principal>\r\n" +
                "  </Principals>\r\n" +
                "  <Settings>\r\n" +
                "    <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>\r\n" +
                "    <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>\r\n" +
                "    <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>\r\n" +
                "    <AllowHardTerminate>true</AllowHardTerminate>\r\n" +
                "    <StartWhenAvailable>false</StartWhenAvailable>\r\n" +
                "    <RunOnlyIfNetworkAvailable>false</RunOnlyIfNetworkAvailable>\r\n" +
                "    <IdleSettings>\r\n" +
                "      <StopOnIdleEnd>false</StopOnIdleEnd>\r\n" +
                "      <RestartOnIdle>false</RestartOnIdle>\r\n" +
                "    </IdleSettings>\r\n" +
                "    <AllowStartOnDemand>true</AllowStartOnDemand>\r\n" +
                "    <Enabled>true</Enabled>\r\n" +
                "    <Hidden>false</Hidden>\r\n" +
                "    <RunOnlyIfIdle>false</RunOnlyIfIdle>\r\n" +
                "    <WakeToRun>false</WakeToRun>\r\n" +
                "    <ExecutionTimeLimit>PT0S</ExecutionTimeLimit>\r\n" +
                "    <Priority>" + TaskPriorityHigh + "</Priority>\r\n" +
                "  </Settings>\r\n" +
                "  <Actions Context=\"Author\">\r\n" +
                "    <Exec>\r\n" +
                "      <Command>" + SecurityElement.Escape(command) + "</Command>\r\n" +
                "      <WorkingDirectory>" + SecurityElement.Escape(directory) + "</WorkingDirectory>\r\n" +
                "    </Exec>\r\n" +
                "  </Actions>\r\n" +
                "</Task>\r\n";
        }

        private static bool IsElevated()
        {
            try
            {
                using (var identity = WindowsIdentity.GetCurrent())
                    return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
            }
            catch
            {
                return false;
            }
        }

        private static int RunSchtasks(string arguments, out string stdout, out string stderr)
        {
            stdout = "";
            stderr = "";
            var psi = new ProcessStartInfo
            {
                FileName = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "schtasks.exe"),
                Arguments = arguments,
                UseShellExecute = false,
                CreateNoWindow = true,
                WindowStyle = ProcessWindowStyle.Hidden,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = OemEncoding,
                StandardErrorEncoding = OemEncoding
            };
            using (var process = Process.Start(psi))
            {
                if (process == null) return -1;
                string o = process.StandardOutput.ReadToEnd();
                string e = process.StandardError.ReadToEnd();
                if (!process.WaitForExit(30000))
                {
                    try { process.Kill(); } catch { }
                    stdout = o;
                    stderr = e;
                    return -1;
                }
                stdout = o;
                stderr = e;
                return process.ExitCode;
            }
        }

        private static string CleanSchtasksError(string stderr, string stdout)
        {
            var parts = new List<string>();
            foreach (string chunk in new[] { stderr, stdout })
            {
                if (string.IsNullOrWhiteSpace(chunk)) continue;
                foreach (string raw in chunk.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    string line = raw.Trim();
                    if (line.Length == 0) continue;
                    if (line.StartsWith("ERROR:", StringComparison.OrdinalIgnoreCase) ||
                        line.StartsWith("ОШИБКА:", StringComparison.OrdinalIgnoreCase))
                        line = line.Substring(line.IndexOf(':') + 1).Trim();
                    if (line.Length > 0) parts.Add(line);
                }
            }
            string text = string.Join(" ", parts.ToArray());
            if (text.Length == 0) return "планировщик задач отклонил операцию.";
            if (text.Length > 400) return text.Substring(0, 400) + "…";
            return WithPeriod(text);
        }

        /// <summary>Создаёт (пересоздаёт) задание планировщика. Требует прав администратора.</summary>
        private static bool TryCreateTaskDirect(out string error)
        {
            error = null;
            string xmlPath = Path.Combine(Path.GetTempPath(), "HideIcons-task-" + Guid.NewGuid().ToString("N") + ".xml");
            try
            {
                File.WriteAllText(xmlPath, BuildTaskXml(), Encoding.Unicode);
                string stdout, stderr;
                int code = RunSchtasks("/Create /TN \"" + TaskName + "\" /XML \"" + xmlPath + "\" /F", out stdout, out stderr);
                if (code == 0) return true;
                error = CleanSchtasksError(stderr, stdout);
                return false;
            }
            catch (Exception ex)
            {
                error = WithPeriod(ex.Message);
                return false;
            }
            finally
            {
                try { if (File.Exists(xmlPath)) File.Delete(xmlPath); } catch { }
            }
        }

        /// <summary>Удаляет задание планировщика. Требует прав администратора (если задание создано от администратора).</summary>
        private static bool TryDeleteTaskDirect(out string error)
        {
            error = null;
            string stdout, stderr;
            int code = RunSchtasks("/Delete /TN \"" + TaskName + "\" /F", out stdout, out stderr);
            if (code == 0) return true;
            if (!IsTaskPresent()) return true; // задания уже нет
            error = CleanSchtasksError(stderr, stdout);
            return false;
        }

        /// <summary>Устанавливает задание; при нехватке прав запускает вспомогательный экземпляр с повышением прав (UAC).</summary>
        private static bool InstallTask(out string error)
        {
            error = null;
            if (TryCreateTaskDirect(out error)) return true;
            if (IsElevated()) return false;
            return RunElevatedHelper(InstallSwitch, out error);
        }

        private static bool DeleteTask(out string error)
        {
            error = null;
            if (TryDeleteTaskDirect(out error)) return true;
            if (IsElevated()) return false;
            return RunElevatedHelper(DeleteSwitch, out error);
        }

        private static bool RunElevatedHelper(string argument, out string error)
        {
            error = null;
            try { if (File.Exists(ErrorFilePath)) File.Delete(ErrorFilePath); } catch { }

            var psi = new ProcessStartInfo
            {
                FileName = CurrentExePath,
                Arguments = argument,
                UseShellExecute = true,
                Verb = "runas",
                WindowStyle = ProcessWindowStyle.Hidden
            };
            try
            {
                using (var process = Process.Start(psi))
                {
                    if (process == null)
                    {
                        error = "Не удалось запустить запрос прав администратора.";
                        return false;
                    }
                    if (!process.WaitForExit(180000))
                    {
                        error = "Превышено время ожидания подтверждения прав администратора.";
                        return false;
                    }
                    if (process.ExitCode == 0) return true;

                    string details = null;
                    try
                    {
                        if (File.Exists(ErrorFilePath))
                        {
                            details = File.ReadAllText(ErrorFilePath, Encoding.UTF8).Trim();
                            File.Delete(ErrorFilePath);
                        }
                    }
                    catch { }
                    error = string.IsNullOrEmpty(details)
                        ? "Не удалось изменить задание планировщика Windows (код " + process.ExitCode + ")."
                        : WithPeriod(details);
                    return false;
                }
            }
            catch (Win32Exception ex)
            {
                if (ex.NativeErrorCode == 1223)
                    error = "Операция отменена: для изменения задания планировщика Windows нужны права администратора.";
                else
                    error = "Не удалось запросить права администратора: " + WithPeriod(ex.Message);
                return false;
            }
            catch (Exception ex)
            {
                error = WithPeriod(ex.Message);
                return false;
            }
        }

        /// <summary>
        /// Точка входа вспомогательного режима (HideIcons.exe --task-install / --task-delete).
        /// Вызывается из Program.Main до проверки одиночного экземпляра.
        /// </summary>
        public static bool IsTaskHelperArgument(string arg)
        {
            return string.Equals(arg, InstallSwitch, StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(arg, DeleteSwitch, StringComparison.OrdinalIgnoreCase);
        }

        public static int RunTaskHelper(string argument)
        {
            string error;
            bool ok = string.Equals(argument, DeleteSwitch, StringComparison.OrdinalIgnoreCase)
                ? TryDeleteTaskDirect(out error)
                : TryCreateTaskDirect(out error);

            if (ok)
            {
                try { if (File.Exists(ErrorFilePath)) File.Delete(ErrorFilePath); } catch { }
                return 0;
            }

            try
            {
                File.WriteAllText(ErrorFilePath,
                    "Не удалось изменить задание планировщика Windows: " + WithPeriod(error), Encoding.UTF8);
            }
            catch { }
            return 2;
        }
    }
}
