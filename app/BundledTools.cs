using System;
using System.Collections.Generic;
using System.IO;

namespace DownloadHelper
{
    internal static class BundledTools
    {
        public static readonly string[] RequiredFiles =
        {
            "yt-dlp.exe", "ffmpeg.exe", "ffprobe.exe", "deno.exe"
        };

        public static string FindMissing()
        {
            var missing = new List<string>();
            foreach (var name in RequiredFiles)
            {
                if (!File.Exists(Path.Combine(AppPaths.ToolsDirectory, name))) missing.Add(name);
            }
            return missing.Count == 0 ? null : string.Join(", ", missing);
        }

        public const string VersionSummary = "yt-dlp 2026.12.12 · FFmpeg 9.1 · Deno 2.9.10";
    }
}
