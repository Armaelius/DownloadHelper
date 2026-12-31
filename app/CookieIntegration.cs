using System;
using System.IO;

namespace DownloadHelper
{
    internal static class CookieIntegration
    {
        public const string FolderName = "DownloadHelper-Integration";
        public const string FileName = "login.txt";

        public static string GetIntegrationFile(string downloadsDirectory = null)
        {
            var root = string.IsNullOrWhiteSpace(downloadsDirectory)
                ? AppPaths.GetDownloadsDirectory()
                : downloadsDirectory;
            return Path.Combine(root, FolderName, FileName);
        }

        public static bool TryGetSyncedFile(out string path, out DateTime updatedUtc, string downloadsDirectory = null)
        {
            path = null;
            updatedUtc = DateTime.MinValue;
            try
            {
                var candidate = GetIntegrationFile(downloadsDirectory);
                var info = new FileInfo(candidate);
                if (!info.Exists || info.Length <= 0) return false;
                path = info.FullName;
                updatedUtc = info.LastWriteTimeUtc;
                return true;
            }
            catch
            {
                return false;
            }
        }
    }
}
