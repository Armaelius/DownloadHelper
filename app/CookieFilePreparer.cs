using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;

namespace DownloadHelper
{
    internal static class CookieFilePreparer
    {
        public static bool TryPrepare(string sourcePath, bool snapshot, out string preparedPath, out string error)
        {
            preparedPath = null;
            error = null;
            if (string.IsNullOrWhiteSpace(sourcePath))
            {
                error = "Файл входа не выбран.";
                return false;
            }

            byte[] sourceBytes;
            try
            {
                using (var input = new FileStream(sourcePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                using (var buffer = new MemoryStream())
                {
                    input.CopyTo(buffer);
                    sourceBytes = buffer.ToArray();
                }
            }
            catch (Exception ex)
            {
                error = "Не удалось прочитать файл входа: " + ex.Message;
                return false;
            }

            string text;
            try
            {
                using (var memory = new MemoryStream(sourceBytes))
                using (var reader = new StreamReader(memory, Encoding.UTF8, true))
                {
                    text = reader.ReadToEnd();
                }
            }
            catch (Exception ex)
            {
                error = "Не удалось прочитать файл входа: " + ex.Message;
                return false;
            }

            var trimmed = (text ?? string.Empty).TrimStart('\uFEFF', ' ', '\t', '\r', '\n');
            if (trimmed.Length == 0)
            {
                error = "Файл входа пуст.";
                return false;
            }

            var isJson = trimmed[0] == '{' || trimmed[0] == '[';
            byte[] outputBytes;
            if (isJson)
            {
                string netscape;
                if (!TryConvertJson(trimmed, out netscape, out error)) return false;
                outputBytes = new UTF8Encoding(false).GetBytes(netscape);
            }
            else
            {
                if (!snapshot)
                {
                    preparedPath = Path.GetFullPath(sourcePath);
                    return true;
                }
                outputBytes = sourceBytes;
            }

            try
            {
                Directory.CreateDirectory(AppPaths.CookieCacheDirectory);
                var hash = ComputeHash(sourceBytes, isJson ? "json" : "snapshot");
                var destination = Path.Combine(AppPaths.CookieCacheDirectory, "login-" + hash + ".txt");
                if (!File.Exists(destination) || new FileInfo(destination).Length <= 0)
                {
                    var temp = destination + ".tmp-" + Guid.NewGuid().ToString("N");
                    File.WriteAllBytes(temp, outputBytes);
                    try
                    {
                        File.Move(temp, destination);
                    }
                    catch
                    {
                        if (!File.Exists(destination))
                        {
                            try { File.Delete(temp); } catch { }
                            throw;
                        }
                        try { File.Delete(temp); } catch { }
                    }
                }
                preparedPath = destination;
                return true;
            }
            catch (Exception ex)
            {
                error = "Не удалось подготовить файл входа: " + ex.Message;
                return false;
            }
        }

        private static bool TryConvertJson(string json, out string netscape, out string error)
        {
            netscape = null;
            error = null;
            try
            {
                var serializer = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
                var root = serializer.DeserializeObject(json);
                var cookies = ExtractCookies(root);
                if (cookies == null)
                {
                    error = "В JSON-файле входа не найден список записей.";
                    return false;
                }
                if (cookies.Count == 0)
                {
                    error = "В JSON-файле входа нет записей.";
                    return false;
                }

                var lines = new List<string>();
                foreach (var cookie in cookies)
                {
                    string line;
                    if (TryBuildLine(cookie, out line)) lines.Add(line);
                }
                if (lines.Count == 0)
                {
                    error = "В JSON-файле входа не найдено подходящих записей.";
                    return false;
                }

                var sb = new StringBuilder();
                sb.Append("# Netscape HTTP Cookie File\n");
                sb.Append("# Generated by Download Helper\n\n");
                foreach (var line in lines) sb.Append(line).Append('\n');
                netscape = sb.ToString();
                return true;
            }
            catch
            {
                error = "Не удалось разобрать JSON-файл входа. Экспортируйте его заново или выберите cookies.txt.";
                return false;
            }
        }

        private static List<Dictionary<string, object>> ExtractCookies(object root)
        {
            var rootArray = root as object[];
            if (rootArray != null) return ToCookieList(rootArray);

            var rootObject = root as Dictionary<string, object>;
            if (rootObject == null) return null;

            foreach (var key in new[] { "cookies", "Cookies", "data", "Data" })
            {
                object value;
                if (!rootObject.TryGetValue(key, out value)) continue;
                var array = value as object[];
                if (array != null) return ToCookieList(array);
                var nested = value as Dictionary<string, object>;
                if (nested != null)
                {
                    object inner;
                    if (nested.TryGetValue("cookies", out inner) || nested.TryGetValue("Cookies", out inner))
                    {
                        var innerArray = inner as object[];
                        if (innerArray != null) return ToCookieList(innerArray);
                    }
                }
            }

            if (rootObject.ContainsKey("name") && rootObject.ContainsKey("value"))
            {
                return new List<Dictionary<string, object>> { rootObject };
            }

            var mapped = new List<Dictionary<string, object>>();
            foreach (var pair in rootObject)
            {
                var cookie = pair.Value as Dictionary<string, object>;
                if (cookie != null && cookie.ContainsKey("name") && cookie.ContainsKey("value")) mapped.Add(cookie);
            }
            if (mapped.Count > 0) return mapped;
            return null;
        }

        private static List<Dictionary<string, object>> ToCookieList(object[] items)
        {
            var result = new List<Dictionary<string, object>>();
            if (items == null) return result;
            foreach (var item in items)
            {
                var cookie = item as Dictionary<string, object>;
                if (cookie != null) result.Add(cookie);
            }
            return result;
        }

        private static bool TryBuildLine(Dictionary<string, object> cookie, out string line)
        {
            line = null;
            var name = GetString(cookie, "name");
            var value = GetString(cookie, "value") ?? string.Empty;
            var domain = GetString(cookie, "domain");
            var path = GetString(cookie, "path");
            if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(domain)) return false;
            if (string.IsNullOrWhiteSpace(path)) path = "/";
            if (ContainsUnsafeCharacter(name) || ContainsUnsafeCharacter(value) ||
                ContainsUnsafeCharacter(domain) || ContainsUnsafeCharacter(path)) return false;

            bool hostOnly;
            if (!TryGetBool(cookie, "hostOnly", out hostOnly))
            {
                hostOnly = !domain.StartsWith(".", StringComparison.Ordinal);
            }
            domain = domain.Trim();
            string includeSubdomains;
            if (hostOnly)
            {
                domain = domain.TrimStart('.');
                includeSubdomains = "FALSE";
            }
            else
            {
                if (!domain.StartsWith(".", StringComparison.Ordinal)) domain = "." + domain;
                includeSubdomains = "TRUE";
            }
            if (domain.Length == 0 || domain == ".") return false;

            var secure = GetBool(cookie, "secure");
            var expires = GetExpiry(cookie);
            line = string.Join("\t",
                domain,
                includeSubdomains,
                path,
                secure ? "TRUE" : "FALSE",
                expires.ToString(CultureInfo.InvariantCulture),
                name,
                value);
            return true;
        }

        private static bool ContainsUnsafeCharacter(string value)
        {
            return value != null && value.IndexOfAny(new[] { '\t', '\r', '\n' }) >= 0;
        }

        private static bool TryGetValue(Dictionary<string, object> dict, string key, out object value)
        {
            if (dict == null)
            {
                value = null;
                return false;
            }
            if (dict.TryGetValue(key, out value)) return true;
            foreach (var pair in dict)
            {
                if (string.Equals(pair.Key, key, StringComparison.OrdinalIgnoreCase))
                {
                    value = pair.Value;
                    return true;
                }
            }
            value = null;
            return false;
        }

        private static string GetString(Dictionary<string, object> dict, string key)
        {
            object value;
            if (!TryGetValue(dict, key, out value) || value == null) return null;
            return Convert.ToString(value, CultureInfo.InvariantCulture);
        }

        private static bool TryGetBool(Dictionary<string, object> dict, string key, out bool value)
        {
            object raw;
            if (!TryGetValue(dict, key, out raw) || raw == null)
            {
                value = false;
                return false;
            }
            if (raw is bool)
            {
                value = (bool)raw;
                return true;
            }
            var text = Convert.ToString(raw, CultureInfo.InvariantCulture);
            if (string.Equals(text, "true", StringComparison.OrdinalIgnoreCase) || text == "1")
            {
                value = true;
                return true;
            }
            if (string.Equals(text, "false", StringComparison.OrdinalIgnoreCase) || text == "0")
            {
                value = false;
                return true;
            }
            value = false;
            return false;
        }

        private static bool GetBool(Dictionary<string, object> dict, string key)
        {
            bool value;
            return TryGetBool(dict, key, out value) && value;
        }

        private static long GetExpiry(Dictionary<string, object> cookie)
        {
            bool session;
            if (TryGetBool(cookie, "session", out session) && session) return 0;
            foreach (var key in new[] { "expirationDate", "expires", "expiration", "expiry", "expireTime" })
            {
                object raw;
                if (!TryGetValue(cookie, key, out raw) || raw == null) continue;
                double seconds;
                if (raw is DateTime)
                {
                    seconds = new DateTimeOffset((DateTime)raw).ToUnixTimeSeconds();
                }
                else if (raw is string)
                {
                    var text = ((string)raw).Trim();
                    if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out seconds))
                    {
                        DateTimeOffset parsed;
                        if (!DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture,
                                DateTimeStyles.AssumeUniversal, out parsed)) continue;
                        seconds = parsed.ToUnixTimeSeconds();
                    }
                }
                else
                {
                    try
                    {
                        seconds = Convert.ToDouble(raw, CultureInfo.InvariantCulture);
                    }
                    catch
                    {
                        continue;
                    }
                }
                if (seconds <= 0) return 0;
                if (seconds > 100000000000.0) seconds /= 1000.0;
                return (long)Math.Floor(seconds);
            }
            return 0;
        }

        private static string ComputeHash(byte[] sourceBytes, string tag)
        {
            var tagBytes = Encoding.UTF8.GetBytes(tag + "\n");
            var combined = new byte[tagBytes.Length + sourceBytes.Length];
            Buffer.BlockCopy(tagBytes, 0, combined, 0, tagBytes.Length);
            Buffer.BlockCopy(sourceBytes, 0, combined, tagBytes.Length, sourceBytes.Length);
            using (var sha = SHA256.Create())
            {
                var hash = sha.ComputeHash(combined);
                var sb = new StringBuilder(hash.Length * 2);
                foreach (var b in hash) sb.Append(b.ToString("x2", CultureInfo.InvariantCulture));
                return sb.ToString();
            }
        }
    }
}
