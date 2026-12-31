using System;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;
using Microsoft.Win32;

namespace DownloadHelper
{
    internal static class AppPaths
    {
        public static string BaseDirectory
        {
            get { return AppDomain.CurrentDomain.BaseDirectory; }
        }

        public static string ToolsDirectory
        {
            get { return Path.Combine(BaseDirectory, "bin"); }
        }

        public static string DataDirectory
        {
            get
            {
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DownloadHelper");
            }
        }

        public static string SettingsFile
        {
            get { return Path.Combine(DataDirectory, "settings.json"); }
        }

        public static string LogsDirectory
        {
            get { return Path.Combine(DataDirectory, "logs"); }
        }

        public static string TempDirectory
        {
            get { return Path.Combine(DataDirectory, "temp"); }
        }

        public static string CookieCacheDirectory
        {
            get { return Path.Combine(DataDirectory, "cookie-cache"); }
        }

        public static string ExtensionDirectory
        {
            get { return Path.Combine(DataDirectory, "extension"); }
        }

        public static void EnsureDataDirectories()
        {
            Directory.CreateDirectory(DataDirectory);
            Directory.CreateDirectory(LogsDirectory);
            Directory.CreateDirectory(TempDirectory);
            Directory.CreateDirectory(CookieCacheDirectory);
        }

        public static string GetDownloadsDirectory()
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(
                    @"Software\Microsoft\Windows\CurrentVersion\Explorer\User Shell Folders"))
                {
                    var raw = key == null ? null : key.GetValue("{374DE290-123F-4565-9164-39C4925E467B}") as string;
                    if (!string.IsNullOrWhiteSpace(raw))
                    {
                        return Environment.ExpandEnvironmentVariables(raw);
                    }
                }
            }
            catch
            {
            }

            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
        }

        public static string GetDefaultDownloadDirectory()
        {
            return Path.Combine(GetDownloadsDirectory(), "DownloadHelper");
        }
    }

    internal sealed class AppSettings
    {
        public string DownloadDirectory { get; set; }
        public int MaxHeight { get; set; }
        public string CookieBrowser { get; set; }
        public string CookieFile { get; set; }
        public bool UseIntegration { get; set; }
        public bool DarkTheme { get; set; }
        public bool QueuePositionSaved { get; set; }
        public int QueueOffsetX { get; set; }
        public int QueueOffsetY { get; set; }

        public AppSettings()
        {
            DownloadDirectory = AppPaths.GetDefaultDownloadDirectory();
            MaxHeight = 1080;
            CookieBrowser = string.Empty;
            CookieFile = string.Empty;
            UseIntegration = true;
            DarkTheme = false;
            QueuePositionSaved = false;
            QueueOffsetX = 0;
            QueueOffsetY = 0;
        }

        public static AppSettings Load()
        {
            try
            {
                if (File.Exists(AppPaths.SettingsFile))
                {
                    var json = File.ReadAllText(AppPaths.SettingsFile, Encoding.UTF8);
                    var loaded = new JavaScriptSerializer().Deserialize<AppSettings>(json);
                    if (loaded != null)
                    {
                        loaded.Normalize();
                        return loaded;
                    }
                }
            }
            catch
            {
            }

            return new AppSettings();
        }

        public void Normalize()
        {
            if (string.IsNullOrWhiteSpace(DownloadDirectory)) DownloadDirectory = AppPaths.GetDefaultDownloadDirectory();
            if (MaxHeight != 1080 && MaxHeight != 720 && MaxHeight != 480) MaxHeight = 1080;
            CookieBrowser = (CookieBrowser ?? string.Empty).Trim().ToLowerInvariant();
            CookieFile = (CookieFile ?? string.Empty).Trim();
            if (!string.IsNullOrEmpty(CookieFile)) CookieBrowser = string.Empty;
            if (!string.IsNullOrEmpty(CookieFile) || !string.IsNullOrEmpty(CookieBrowser)) UseIntegration = false;
            if (QueueOffsetX < -10000 || QueueOffsetX > 10000 || QueueOffsetY < -10000 || QueueOffsetY > 10000)
            {
                QueuePositionSaved = false;
                QueueOffsetX = 0;
                QueueOffsetY = 0;
            }
        }

        public void Save()
        {
            AppPaths.EnsureDataDirectories();
            var json = new JavaScriptSerializer().Serialize(this);
            File.WriteAllText(AppPaths.SettingsFile, json, new UTF8Encoding(false));
        }
    }
}
