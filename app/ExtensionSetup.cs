using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace DownloadHelper
{
    internal static class ExtensionSetup
    {
        public static bool Activated { get; set; }

        public static bool TryConnect(IWin32Window owner)
        {
            string error;
            var target = EnsureExtensionFiles(out error);
            if (target == null)
            {
                MessageBox.Show(owner, error, "Интеграция с Download Helper",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }

            string browserId = null;
            string browserExe = null;
            foreach (var id in new[] { "chrome", "edge", "brave", "chromium" })
            {
                var found = BrowserDetector.FindExecutable(id);
                if (string.IsNullOrEmpty(found)) continue;
                browserId = id;
                browserExe = found;
                break;
            }

            if (string.IsNullOrEmpty(browserExe))
            {
                ShowIntegrationWizard(owner, target, null);
                EnableIntegration();
                return true;
            }

            var browserName = BrowserDetector.GetDisplayName(browserId);
            if (RequiresManualLoad(browserId, browserExe))
            {
                ShowIntegrationWizard(owner, target, browserExe);
                EnableIntegration();
                return true;
            }
            var processName = Path.GetFileNameWithoutExtension(browserExe);
            var restoreSession = false;
            if (IsProcessRunning(processName))
            {
                var choice = MessageBox.Show(owner,
                    browserName + " сейчас запущен. Чтобы подключить расширение автоматически, браузер нужно закрыть и запустить заново. Открытые вкладки обычно восстанавливаются.\n\n" +
                    "Да — закрыть " + browserName + " и запустить с интеграцией.\n" +
                    "Нет — открыть инструкцию для ручного подключения.\n" +
                    "Отмена — ничего не делать.",
                    "Интеграция с Download Helper",
                    MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
                if (choice == DialogResult.Cancel) return false;
                if (choice == DialogResult.No)
                {
                    ShowIntegrationWizard(owner, target, browserExe);
                    EnableIntegration();
                    return true;
                }
                if (!CloseBrowserProcesses(processName))
                {
                    MessageBox.Show(owner,
                        "Не удалось закрыть " + browserName + ". Закройте его вручную и нажмите «Подключить Chrome…» ещё раз.",
                        "Интеграция с Download Helper", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return false;
                }
                restoreSession = true;
            }

            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = browserExe,
                    Arguments = BuildBrowserArguments(target, restoreSession),
                    UseShellExecute = true
                });
            }
            catch (Exception ex)
            {
                MessageBox.Show(owner, "Не удалось автоматически запустить " + browserName + ": " + ex.Message,
                    "Интеграция с Download Helper", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                ShowIntegrationWizard(owner, target, browserExe);
                EnableIntegration();
                return true;
            }

            EnableIntegration();

            MessageBox.Show(owner,
                "Готово: " + browserName + " запущен с расширением «Интеграция с Download Helper».\n\n" +
                "Войдите на нужные сайты в браузере. Вход сохранится в «Загрузки\\DownloadHelper-Integration\\login.txt», а Download Helper сам подхватит его при следующей загрузке.\n\n" +
                "Остальные расширения и профиль браузера сохранены.",
                "Интеграция с Download Helper", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return true;
        }

        public static void EnableIntegration()
        {
            Activated = true;
            try
            {
                var settings = AppSettings.Load();
                ApplyIntegrationSettings(settings);
                settings.Save();
            }
            catch
            {
            }
        }

        public static void ApplyIntegrationSettings(AppSettings settings)
        {
            if (settings == null) return;
            settings.CookieBrowser = string.Empty;
            settings.CookieFile = string.Empty;
            settings.UseIntegration = true;
        }

        public static string BuildBrowserArguments(string extensionDirectory, bool restoreSession)
        {
            var path = (extensionDirectory ?? string.Empty).Replace("\"", string.Empty);
            var args = "--load-extension=\"" + path + "\"";
            if (restoreSession) args += " --restore-last-session";
            return args;
        }

        public static bool RequiresManualLoad(string browserId, string browserExe)
        {
            if (!string.Equals(browserId, "chrome", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
            try
            {
                var product = FileVersionInfo.GetVersionInfo(browserExe).ProductName ?? string.Empty;
                if (product.IndexOf("for Testing", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return false;
                }
            }
            catch
            {
            }
            return true;
        }

        public static string EnsureExtensionFiles(out string error)
        {
            error = null;
            var source = Path.Combine(AppPaths.BaseDirectory, "extension");
            if (!Directory.Exists(source))
            {
                error = "В комплекте не найдена папка extension. Переустановите Download Helper.";
                return null;
            }
            try
            {
                var target = AppPaths.ExtensionDirectory;
                Directory.CreateDirectory(target);
                foreach (var file in Directory.GetFiles(source, "*", SearchOption.AllDirectories))
                {
                    var relative = file.Substring(source.Length).TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                    var destination = Path.Combine(target, relative);
                    var directory = Path.GetDirectoryName(destination);
                    if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
                    File.Copy(file, destination, true);
                }
                try
                {
                    NativeHostRegistration.Ensure();
                }
                catch
                {
                }
                return target;
            }
            catch (Exception ex)
            {
                error = "Не удалось подготовить расширение: " + ex.Message;
                return null;
            }
        }

        private static bool IsProcessRunning(string processName)
        {
            try
            {
                return Process.GetProcessesByName(processName).Length > 0;
            }
            catch
            {
                return false;
            }
        }

        private static bool CloseBrowserProcesses(string processName)
        {
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = "taskkill.exe",
                    Arguments = "/IM \"" + processName + ".exe\" /T /F",
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                };
                using (var killer = Process.Start(psi))
                {
                    if (killer != null)
                    {
                        killer.StandardOutput.ReadToEnd();
                        killer.StandardError.ReadToEnd();
                        killer.WaitForExit(10000);
                    }
                }
            }
            catch
            {
            }
            for (var i = 0; i < 20; i++)
            {
                if (!IsProcessRunning(processName)) return true;
                Thread.Sleep(250);
            }
            return !IsProcessRunning(processName);
        }

        private static void ShowIntegrationWizard(IWin32Window owner, string target, string browserExe)
        {
            using (var wizard = new IntegrationWizardForm(browserExe, target))
            {
                wizard.ShowDialog(owner);
            }
        }
    }
}
