using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Cache;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;

namespace DownloadHelper
{
    internal sealed class UpdateInfo
    {
        public string VersionText { get; set; }
        public string InstallerUrl { get; set; }
        public string InstallerName { get; set; }
        public string Sha256 { get; set; }
        public long Size { get; set; }
        public string[] Notes { get; set; }
    }

    internal static class UpdateChecker
    {
#if UPDATE_TEST
        public const string ManifestUrl = "http://127.0.0.1:8765/stable.json";
#else
        public const string ManifestUrl = "https://downloadhelper.armael.ru/updates/stable.json";
#endif
        public const string SiteUrl = "https://downloadhelper.armael.ru/";
        public const int TimeoutMilliseconds = 30000;
        private const int MaxManifestBytes = 65536;
        private const long MaxInstallerBytes = 314572800L;
        private const string UpdateHost = "downloadhelper.armael.ru";
        private static readonly Regex VersionPattern = new Regex(@"^[0-9]{1,5}\.[0-9]{1,5}\.[0-9]{1,5}$", RegexOptions.CultureInvariant);
        private static readonly Regex Sha256Pattern = new Regex(@"^[0-9a-fA-F]{64}$", RegexOptions.CultureInvariant);

        public static UpdateInfo Check()
        {
            try
            {
                return CheckAt(ManifestUrl, new Version(AppInfo.Version), TimeoutMilliseconds);
            }
            catch
            {
                return null;
            }
        }

        public static UpdateInfo CheckAt(string manifestUrl, Version currentVersion, int timeoutMilliseconds)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(manifestUrl) || currentVersion == null || timeoutMilliseconds <= 0)
                {
                    return null;
                }
                var json = DownloadManifest(manifestUrl, timeoutMilliseconds);
                if (json == null)
                {
                    return null;
                }
                UpdateInfo update;
                return TryParseManifest(json, currentVersion, out update) ? update : null;
            }
            catch
            {
                return null;
            }
        }

        public static bool TryParseManifest(string json, Version currentVersion, out UpdateInfo update)
        {
            update = null;
            try
            {
                if (string.IsNullOrWhiteSpace(json) || currentVersion == null || Encoding.UTF8.GetByteCount(json) > MaxManifestBytes)
                {
                    return false;
                }
                var root = new JavaScriptSerializer().DeserializeObject(json) as Dictionary<string, object>;
                if (root == null)
                {
                    return false;
                }
                long schema;
                if (!TryReadInteger(ReadValue(root, "schema"), out schema) || schema != 1)
                {
                    return false;
                }
                if (!string.Equals(ReadString(root, "channel"), "stable", StringComparison.Ordinal))
                {
                    return false;
                }
                Version version;
                if (!TryParseVersion(ReadString(root, "version"), out version))
                {
                    return false;
                }
                Version minVersion;
                if (!TryParseVersion(ReadString(root, "min_version"), out minVersion))
                {
                    return false;
                }
                if (minVersion > version || currentVersion < minVersion || version <= currentVersion)
                {
                    return false;
                }
                var installer = ReadValue(root, "installer") as Dictionary<string, object>;
                if (installer == null)
                {
                    return false;
                }
                var installerUrl = (ReadString(installer, "url") ?? string.Empty).Trim();
                Uri uri;
#if UPDATE_TEST
                if (!Uri.TryCreate(installerUrl, UriKind.Absolute, out uri) || !IsAllowedManifestUri(uri))
                {
                    return false;
                }
#else
                if (!Uri.TryCreate(installerUrl, UriKind.Absolute, out uri) ||
                    !string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase) ||
                    !string.Equals(uri.Host, UpdateHost, StringComparison.OrdinalIgnoreCase) ||
                    uri.Port != 443 || !string.IsNullOrEmpty(uri.UserInfo))
                {
                    return false;
                }
#endif
                var sha256 = (ReadString(installer, "sha256") ?? string.Empty).Trim();
                if (!Sha256Pattern.IsMatch(sha256))
                {
                    return false;
                }
                long size;
                if (!TryReadInteger(ReadValue(installer, "size"), out size) || size <= 0 || size > MaxInstallerBytes)
                {
                    return false;
                }
                var name = (ReadString(installer, "name") ?? string.Empty).Trim();
                if (!IsSafeInstallerName(name))
                {
                    return false;
                }
                update = new UpdateInfo
                {
                    VersionText = FormatVersion(version),
                    InstallerUrl = uri.AbsoluteUri,
                    InstallerName = name,
                    Sha256 = sha256.ToLowerInvariant(),
                    Size = size,
                    Notes = ReadNotes(root)
                };
                return true;
            }
            catch
            {
                update = null;
                return false;
            }
        }

        private static string DownloadManifest(string manifestUrl, int timeoutMilliseconds)
        {
            HttpWebRequest request = null;
            Timer timer = null;
            try
            {
                Uri uri;
                if (!Uri.TryCreate(manifestUrl, UriKind.Absolute, out uri) || !IsAllowedManifestUri(uri))
                {
                    return null;
                }
                ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
                request = (HttpWebRequest)WebRequest.Create(uri);
                request.Method = "GET";
                request.Timeout = timeoutMilliseconds;
                request.ReadWriteTimeout = timeoutMilliseconds;
                request.AllowAutoRedirect = false;
                request.Accept = "application/json";
                request.UserAgent = "DownloadHelper/" + AppInfo.Version;
                request.CachePolicy = new RequestCachePolicy(RequestCacheLevel.NoCacheNoStore);
                var pending = request;
                timer = new Timer(delegate
                {
                    try
                    {
                        pending.Abort();
                    }
                    catch
                    {
                    }
                }, null, timeoutMilliseconds, Timeout.Infinite);
                using (var response = (HttpWebResponse)request.GetResponse())
                {
                    if (response.StatusCode != HttpStatusCode.OK)
                    {
                        return null;
                    }
                    if (response.ContentLength > MaxManifestBytes)
                    {
                        return null;
                    }
                    using (var stream = response.GetResponseStream())
                    {
                        if (stream == null)
                        {
                            return null;
                        }
                        using (var memory = new MemoryStream())
                        {
                            var buffer = new byte[4096];
                            int read;
                            while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
                            {
                                if (memory.Length + read > MaxManifestBytes)
                                {
                                    return null;
                                }
                                memory.Write(buffer, 0, read);
                            }
                            return Encoding.UTF8.GetString(memory.ToArray());
                        }
                    }
                }
            }
            catch
            {
                return null;
            }
            finally
            {
                if (timer != null)
                {
                    try
                    {
                        timer.Dispose();
                    }
                    catch
                    {
                    }
                }
                if (request != null)
                {
                    try
                    {
                        request.Abort();
                    }
                    catch
                    {
                    }
                }
            }
        }

        private static bool IsAllowedManifestUri(Uri uri)
        {
            if (uri == null || !uri.IsAbsoluteUri || !string.IsNullOrEmpty(uri.UserInfo))
            {
                return false;
            }
            if (string.Equals(uri.Host, UpdateHost, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase) &&
                uri.Port == 443)
            {
                return true;
            }
            return uri.IsLoopback &&
                (string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase) ||
                 string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase));
        }

        public static bool IsAllowedDownloadUri(Uri uri)
        {
            return IsAllowedManifestUri(uri);
        }

        private static bool TryParseVersion(string raw, out Version version)
        {
            version = null;
            if (raw == null)
            {
                return false;
            }
            var text = raw.Trim();
            if (!VersionPattern.IsMatch(text))
            {
                return false;
            }
            Version parsed;
            if (!Version.TryParse(text, out parsed))
            {
                return false;
            }
            if (parsed.Major < 0 || parsed.Minor < 0 || parsed.Build < 0)
            {
                return false;
            }
            version = new Version(parsed.Major, parsed.Minor, parsed.Build);
            return true;
        }

        private static string FormatVersion(Version version)
        {
            return version.Major + "." + version.Minor + "." + version.Build;
        }

        private static bool IsSafeInstallerName(string name)
        {
            if (string.IsNullOrEmpty(name) || name == "." || name == "..")
            {
                return false;
            }
            if (!string.Equals(name, Path.GetFileName(name), StringComparison.Ordinal))
            {
                return false;
            }
            if (name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            {
                return false;
            }
            return name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase);
        }

        private static string[] ReadNotes(Dictionary<string, object> root)
        {
            var list = new List<string>();
            var items = ReadValue(root, "notes") as object[];
            if (items != null)
            {
                foreach (var item in items)
                {
                    var text = item as string;
                    if (string.IsNullOrWhiteSpace(text))
                    {
                        continue;
                    }
                    text = text.Trim();
                    if (text.Length > 240)
                    {
                        text = text.Substring(0, 240) + "…";
                    }
                    list.Add(text);
                    if (list.Count >= 6)
                    {
                        break;
                    }
                }
            }
            return list.ToArray();
        }

        private static object ReadValue(Dictionary<string, object> map, string key)
        {
            object value;
            return map != null && map.TryGetValue(key, out value) ? value : null;
        }

        private static string ReadString(Dictionary<string, object> map, string key)
        {
            return ReadValue(map, key) as string;
        }

        private static bool TryReadInteger(object value, out long result)
        {
            result = 0;
            if (value is int)
            {
                result = (int)value;
                return true;
            }
            if (value is long)
            {
                result = (long)value;
                return true;
            }
            if (value is decimal)
            {
                var number = (decimal)value;
                if (number != decimal.Truncate(number) || number < long.MinValue || number > long.MaxValue)
                {
                    return false;
                }
                result = (long)number;
                return true;
            }
            if (value is double)
            {
                var number = (double)value;
                if (double.IsNaN(number) || double.IsInfinity(number) ||
                    Math.Truncate(number) != number || number < long.MinValue || number > long.MaxValue)
                {
                    return false;
                }
                result = (long)number;
                return true;
            }
            return false;
        }
    }
}
