using System;
using System.Collections.Generic;
using System.IO;

namespace DownloadHelper
{
    internal sealed class BrowserInfo
    {
        public BrowserInfo(string id, string displayName)
        {
            Id = id;
            DisplayName = displayName;
        }

        public string Id { get; private set; }
        public string DisplayName { get; private set; }

        public override string ToString()
        {
            return DisplayName;
        }
    }

    internal static class BrowserDetector
    {
        public static string GetDisplayName(string id)
        {
            switch ((id ?? string.Empty).ToLowerInvariant())
            {
                case "chrome": return "Google Chrome";
                case "edge": return "Microsoft Edge";
                case "firefox": return "Mozilla Firefox";
                case "brave": return "Brave";
                case "opera": return "Opera";
                case "vivaldi": return "Vivaldi";
                case "chromium": return "Chromium";
                default: return id ?? string.Empty;
            }
        }

        public static List<BrowserInfo> Detect()
        {
            var result = new List<BrowserInfo>();
            var pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            var pf86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
            var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);

            AddIfFound(result, "chrome", "Google Chrome",
                Path.Combine(pf, @"Google\Chrome\Application\chrome.exe"),
                Path.Combine(pf86, @"Google\Chrome\Application\chrome.exe"),
                Path.Combine(local, @"Google\Chrome\Application\chrome.exe"));

            AddIfFound(result, "edge", "Microsoft Edge",
                Path.Combine(pf86, @"Microsoft\Edge\Application\msedge.exe"),
                Path.Combine(pf, @"Microsoft\Edge\Application\msedge.exe"),
                Path.Combine(local, @"Microsoft\Edge\Application\msedge.exe"));

            AddIfFound(result, "firefox", "Mozilla Firefox",
                Path.Combine(pf, @"Mozilla Firefox\firefox.exe"),
                Path.Combine(pf86, @"Mozilla Firefox\firefox.exe"),
                Path.Combine(local, @"Mozilla Firefox\firefox.exe"));

            AddIfFound(result, "brave", "Brave",
                Path.Combine(pf, @"BraveSoftware\Brave-Browser\Application\brave.exe"),
                Path.Combine(pf86, @"BraveSoftware\Brave-Browser\Application\brave.exe"),
                Path.Combine(local, @"BraveSoftware\Brave-Browser\Application\brave.exe"));

            AddIfFound(result, "opera", "Opera",
                Path.Combine(local, @"Programs\Opera\launcher.exe"),
                Path.Combine(pf, @"Opera\launcher.exe"),
                Path.Combine(pf86, @"Opera\launcher.exe"));

            AddIfFound(result, "vivaldi", "Vivaldi",
                Path.Combine(local, @"Vivaldi\Application\vivaldi.exe"),
                Path.Combine(pf, @"Vivaldi\Application\vivaldi.exe"),
                Path.Combine(pf86, @"Vivaldi\Application\vivaldi.exe"));

            return result;
        }

        public static string FindExecutable(string id)
        {
            var pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            var pf86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
            var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            switch ((id ?? string.Empty).ToLowerInvariant())
            {
                case "chrome":
                    return FirstExisting(
                        Path.Combine(pf, @"Google\Chrome\Application\chrome.exe"),
                        Path.Combine(pf86, @"Google\Chrome\Application\chrome.exe"),
                        Path.Combine(local, @"Google\Chrome\Application\chrome.exe"));
                case "edge":
                    return FirstExisting(
                        Path.Combine(pf86, @"Microsoft\Edge\Application\msedge.exe"),
                        Path.Combine(pf, @"Microsoft\Edge\Application\msedge.exe"),
                        Path.Combine(local, @"Microsoft\Edge\Application\msedge.exe"));
                case "brave":
                    return FirstExisting(
                        Path.Combine(pf, @"BraveSoftware\Brave-Browser\Application\brave.exe"),
                        Path.Combine(pf86, @"BraveSoftware\Brave-Browser\Application\brave.exe"),
                        Path.Combine(local, @"BraveSoftware\Brave-Browser\Application\brave.exe"));
                case "chromium":
                    return FirstExisting(
                        Path.Combine(pf, @"Chromium\Application\chrome.exe"),
                        Path.Combine(pf86, @"Chromium\Application\chrome.exe"),
                        Path.Combine(local, @"Chromium\Application\chrome.exe"));
                default:
                    return null;
            }
        }

        private static string FirstExisting(params string[] paths)
        {
            foreach (var path in paths)
            {
                try
                {
                    if (!string.IsNullOrEmpty(path) && File.Exists(path)) return path;
                }
                catch
                {
                }
            }
            return null;
        }

        private static void AddIfFound(List<BrowserInfo> result, string id, string displayName, params string[] paths)
        {
            foreach (var path in paths)
            {
                try
                {
                    if (!string.IsNullOrEmpty(path) && File.Exists(path))
                    {
                        result.Add(new BrowserInfo(id, displayName));
                        return;
                    }
                }
                catch
                {
                }
            }
        }
    }
}
