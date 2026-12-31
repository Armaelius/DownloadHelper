using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;
using Microsoft.Win32;

namespace DownloadHelper
{
    internal static class NativeHostRegistration
    {
        public const string HostName = NativeHost.HostName;
        public const string ExtensionId = "cdacnjofajgfikfbbldcpfainmdngnke";

        public static string ManifestPath
        {
            get { return Path.Combine(AppPaths.DataDirectory, "native-host", HostName + ".json"); }
        }

        public static string HostExecutablePath
        {
            get { return Path.Combine(AppPaths.BaseDirectory, "DownloadHelper.exe"); }
        }

        public static void Ensure()
        {
            var directory = Path.GetDirectoryName(ManifestPath);
            if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
            var manifest = new Dictionary<string, object>
            {
                { "name", HostName },
                { "description", "Download Helper native messaging host" },
                { "path", HostExecutablePath },
                { "type", "stdio" },
                { "allowed_origins", new[] { "chrome-extension://" + ExtensionId + "/" } }
            };
            var json = new JavaScriptSerializer().Serialize(manifest);
            File.WriteAllText(ManifestPath, json, new UTF8Encoding(false));
            foreach (var subkey in new[]
            {
                @"Software\Google\Chrome\NativeMessagingHosts\" + HostName,
                @"Software\Microsoft\Edge\NativeMessagingHosts\" + HostName
            })
            {
                using (var key = Registry.CurrentUser.CreateSubKey(subkey))
                {
                    if (key != null) key.SetValue(string.Empty, ManifestPath, RegistryValueKind.String);
                }
            }
        }
    }
}
