using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace DownloadHelper
{
    internal sealed class InstagramPhotoResult
    {
        public bool Success { get; set; }
        public bool AlreadyExists { get; set; }
        public bool Carousel { get; set; }
        public string FinalPath { get; set; }
        public string Error { get; set; }
        public long Bytes { get; set; }
        public int SavedCount { get; set; }
        public int ExistingCount { get; set; }
        public int TotalCount { get; set; }
        public List<string> Files { get; set; } = new List<string>();
    }

    internal static class InstagramPhotoDownloader
    {
        private const string SafariUserAgent =
            "Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/17.0 Safari/605.1.15";
        private static readonly Regex PhotoPathPattern = new Regex(@"^/p/([A-Za-z0-9_-]{5,64})/?$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        public static bool TryGetPhotoShortcode(string url, out string shortcode)
        {
            shortcode = null;
            Uri uri;
            if (!Uri.TryCreate(url ?? string.Empty, UriKind.Absolute, out uri)) return false;
            var host = (uri.Host ?? string.Empty).TrimEnd('.').ToLowerInvariant();
            if (host != "instagram.com" && !host.EndsWith(".instagram.com", StringComparison.Ordinal)) return false;
            var match = PhotoPathPattern.Match(uri.AbsolutePath ?? string.Empty);
            if (!match.Success) return false;
            shortcode = match.Groups[1].Value;
            return true;
        }

        public static bool IsPhotoFallbackError(string line)
        {
            if (string.IsNullOrWhiteSpace(line)) return false;
            return line.IndexOf("no video in this post", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   line.IndexOf("no video formats found", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   line.IndexOf("empty media response", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        public static string GetTargetPath(string outputDirectory, string shortcode)
        {
            return Path.Combine(outputDirectory, "Instagram_" + shortcode + ".jpg");
        }

        public static string GetCarouselTargetPath(string outputDirectory, string shortcode, int index)
        {
            var width = index >= 100 ? 3 : 2;
            return Path.Combine(outputDirectory, "Instagram_" + shortcode + "_" +
                index.ToString("D" + width.ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture) + ".jpg");
        }

        public static InstagramPhotoResult Download(DownloadRequest request)
        {
            var result = new InstagramPhotoResult();
            string shortcode;
            if (request == null || !TryGetPhotoShortcode(request.Url, out shortcode))
            {
                result.Error = "Это не ссылка на публикацию Instagram.";
                return result;
            }

            var outputDirectory = request.OutputDirectory ?? string.Empty;
            try
            {
                Directory.CreateDirectory(outputDirectory);
            }
            catch (Exception ex)
            {
                result.Error = "Нет доступа к папке сохранения: " + ex.Message;
                return result;
            }

            var singleTarget = GetTargetPath(outputDirectory, shortcode);
            try
            {
                if (File.Exists(singleTarget) && new FileInfo(singleTarget).Length > 0)
                {
                    result.Success = true;
                    result.AlreadyExists = true;
                    result.FinalPath = singleTarget;
                    result.Bytes = new FileInfo(singleTarget).Length;
                    result.TotalCount = 1;
                    result.ExistingCount = 1;
                    result.Files.Add(singleTarget);
                    return result;
                }
            }
            catch
            {
            }

            List<string> imageUrls;
            bool carousel;
            string metadataError;
            if (!FetchPhotoMetadata(request, out imageUrls, out carousel, out metadataError))
            {
                result.Error = metadataError;
                return result;
            }
            if (imageUrls.Count == 0)
            {
                result.Error = "В этой публикации не найдено фото для скачивания.";
                return result;
            }
            if (imageUrls.Count > 100)
            {
                result.Error = "В публикации слишком много вложений для скачивания.";
                return result;
            }

            result.Carousel = carousel;
            result.TotalCount = imageUrls.Count;
            var targets = new List<string>();
            for (var i = 0; i < imageUrls.Count; i++)
            {
                targets.Add(carousel
                    ? GetCarouselTargetPath(outputDirectory, shortcode, i + 1)
                    : singleTarget);
            }
            result.Files = targets;

            var missing = new HashSet<int>();
            long knownBytes = 0;
            for (var i = 0; i < targets.Count; i++)
            {
                try
                {
                    if (File.Exists(targets[i]) && new FileInfo(targets[i]).Length > 0)
                    {
                        result.ExistingCount++;
                        knownBytes += new FileInfo(targets[i]).Length;
                    }
                    else
                    {
                        missing.Add(i);
                    }
                }
                catch
                {
                    missing.Add(i);
                }
            }

            result.FinalPath = targets[0];
            result.Bytes = knownBytes;
            if (missing.Count == 0)
            {
                result.Success = true;
                result.AlreadyExists = true;
                return result;
            }

            var tempDirectory = Path.Combine(AppPaths.TempDirectory, "photo-" + Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(tempDirectory);
                foreach (var index in missing)
                {
                    var tempPath = Path.Combine(tempDirectory, index.ToString(CultureInfo.InvariantCulture) + ".jpg");
                    try
                    {
                        DownloadImage(imageUrls[index], tempPath);
                    }
                    catch (Exception ex)
                    {
                        result.Error = "Не удалось скачать фото " + (index + 1).ToString(CultureInfo.InvariantCulture) +
                                       " из " + imageUrls.Count.ToString(CultureInfo.InvariantCulture) + ": " + ex.Message;
                        return result;
                    }
                }

                var saved = 0;
                foreach (var index in missing)
                {
                    var target = targets[index];
                    var tempPath = Path.Combine(tempDirectory, index.ToString(CultureInfo.InvariantCulture) + ".jpg");
                    try
                    {
                        if (File.Exists(target) && new FileInfo(target).Length > 0)
                        {
                            result.ExistingCount++;
                            result.Bytes += new FileInfo(target).Length;
                            continue;
                        }
                        if (File.Exists(target)) File.Delete(target);
                        File.Move(tempPath, target);
                        saved++;
                        result.Bytes += new FileInfo(target).Length;
                    }
                    catch (Exception ex)
                    {
                        result.Error = "Не удалось сохранить фото " + (index + 1).ToString(CultureInfo.InvariantCulture) +
                                       " из " + imageUrls.Count.ToString(CultureInfo.InvariantCulture) + ": " + ex.Message;
                        return result;
                    }
                }

                result.SavedCount = saved;
                result.Success = true;
                result.AlreadyExists = saved == 0;
                return result;
            }
            catch (Exception ex)
            {
                result.Error = "Не удалось сохранить фото в папку назначения: " + ex.Message;
                return result;
            }
            finally
            {
                TryDeleteDirectory(tempDirectory);
            }
        }

        private static bool FetchPhotoMetadata(DownloadRequest request, out List<string> imageUrls,
            out bool carousel, out string error)
        {
            imageUrls = new List<string>();
            carousel = false;
            error = null;
            var args = new List<string>
            {
                "--ignore-config",
                "--no-warnings",
                "--socket-timeout", "20",
                "--extractor-retries", "1",
                "--ignore-no-formats-error",
                "--flat-playlist",
                "--dump-single-json"
            };
            DownloadJobBuilder.AddCookieArguments(args, request);
            args.Add(request.Url);

            string stdout, stderr;
            int exitCode;
            if (!RunYtDlp(args, out stdout, out stderr, out exitCode, out error)) return false;
            if (exitCode != 0)
            {
                error = BuildMetadataError(stderr);
                return false;
            }

            try
            {
                var serializer = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
                var root = serializer.DeserializeObject(stdout) as Dictionary<string, object>;
                if (root == null)
                {
                    error = "Instagram не вернул данные публикации.";
                    return false;
                }

                object entriesObject;
                var entries = root.TryGetValue("entries", out entriesObject) ? entriesObject as object[] : null;
                if (entries != null)
                {
                    if (entries.Length == 0)
                    {
                        error = "В этой публикации не найдено фото для скачивания.";
                        return false;
                    }
                    carousel = entries.Length > 1;
                    foreach (var entry in entries)
                    {
                        string imageUrl;
                        string entryError;
                        if (!TryReadPhotoEntry(entry as Dictionary<string, object>, carousel, out imageUrl, out entryError))
                        {
                            error = entryError;
                            return false;
                        }
                        imageUrls.Add(imageUrl);
                    }
                    return true;
                }

                string singleUrl;
                string singleError;
                if (!TryReadPhotoEntry(root, false, out singleUrl, out singleError))
                {
                    error = singleError;
                    return false;
                }
                imageUrls.Add(singleUrl);
                return true;
            }
            catch (Exception ex)
            {
                error = "Не удалось разобрать данные публикации Instagram: " + ex.Message;
                return false;
            }
        }

        private static bool TryReadPhotoEntry(Dictionary<string, object> entry, bool carousel,
            out string imageUrl, out string error)
        {
            imageUrl = null;
            error = null;
            if (entry == null)
            {
                error = "Instagram вернул пустые данные публикации.";
                return false;
            }

            object formatsObject;
            if (entry.TryGetValue("formats", out formatsObject))
            {
                var formats = formatsObject as object[];
                if (formats != null && formats.Length > 0)
                {
                    error = carousel
                        ? "В этой карусели есть видео — скачивание смешанных каруселей пока не поддерживается."
                        : "В публикации есть видео — такой формат пока не поддерживается.";
                    return false;
                }
            }

            object thumbnailsObject;
            var thumbnails = entry.TryGetValue("thumbnails", out thumbnailsObject) ? thumbnailsObject as object[] : null;
            if (thumbnails == null || thumbnails.Length == 0)
            {
                error = "В этой публикации не найдено фото для скачивания.";
                return false;
            }

            imageUrl = SelectBestThumbnailUrl(thumbnails);
            if (string.IsNullOrWhiteSpace(imageUrl))
            {
                error = "Не удалось найти ссылку на фото в публикации Instagram.";
                return false;
            }
            return true;
        }

        private static string SelectBestThumbnailUrl(object[] thumbnails)
        {
            string last = null;
            string preferred = null;
            foreach (var item in thumbnails)
            {
                var thumbnail = item as Dictionary<string, object>;
                if (thumbnail == null) continue;
                object urlObject;
                var url = thumbnail.TryGetValue("url", out urlObject) ? urlObject as string : null;
                if (string.IsNullOrWhiteSpace(url)) continue;
                last = url;
                if (url.IndexOf("stp=dst-jpg_e35_tt6", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    preferred = url;
                }
            }
            return string.IsNullOrWhiteSpace(preferred) ? last : preferred;
        }

        private static bool RunYtDlp(List<string> args, out string stdout, out string stderr, out int exitCode, out string error)
        {
            stdout = string.Empty;
            stderr = string.Empty;
            exitCode = -1;
            error = null;
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = Path.Combine(AppPaths.ToolsDirectory, "yt-dlp.exe"),
                    Arguments = string.Join(" ", args.Select(QuoteArgument)),
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    StandardOutputEncoding = Encoding.UTF8,
                    StandardErrorEncoding = Encoding.UTF8,
                    WorkingDirectory = AppPaths.ToolsDirectory
                };
                psi.EnvironmentVariables["PYTHONIOENCODING"] = "utf-8";
                psi.EnvironmentVariables["PYTHONUTF8"] = "1";
                var oldPath = psi.EnvironmentVariables["PATH"] ?? string.Empty;
                psi.EnvironmentVariables["PATH"] = AppPaths.ToolsDirectory + ";" + oldPath;

                using (var process = new Process { StartInfo = psi })
                {
                    if (!process.Start())
                    {
                        error = "Не удалось запустить компонент загрузки.";
                        return false;
                    }
                    var stdoutTask = process.StandardOutput.ReadToEndAsync();
                    var stderrTask = process.StandardError.ReadToEndAsync();
                    if (!process.WaitForExit(60000))
                    {
                        try { process.Kill(); } catch { }
                        error = "Instagram слишком долго отвечает. Попробуйте ещё раз позже.";
                        return false;
                    }
                    Task.WaitAll(stdoutTask, stderrTask);
                    stdout = stdoutTask.Result ?? string.Empty;
                    stderr = stderrTask.Result ?? string.Empty;
                    exitCode = process.ExitCode;
                    return true;
                }
            }
            catch (Exception ex)
            {
                error = "Не удалось получить данные публикации Instagram: " + ex.Message;
                return false;
            }
        }

        private static string BuildMetadataError(string stderr)
        {
            var line = FindErrorLine(stderr);
            var text = (line ?? string.Empty).ToLowerInvariant();
            if (text.Contains("netscape") || text.Contains("must be netscape"))
            {
                return "Файл входа не подходит по формату. Выберите cookies.txt в формате Netscape или JSON-файл входа — Download Helper переведёт его автоматически.";
            }
            if (text.Contains("could not copy") || text.Contains("cookie database") || text.Contains("decrypt") ||
                text.Contains("does not look like a netscape") || text.Contains("invalid cookie") ||
                text.Contains("expired cookie") || text.Contains("cookies are no longer valid"))
            {
                return "Не удалось прочитать вход из браузера. Закройте браузер и повторите; если не помогает — выберите файл входа или расширение «Интеграция с Download Helper».";
            }
            if (text.Contains("empty media response") || text.Contains("login") || text.Contains("authentication") ||
                text.Contains("use --cookies") || text.Contains("registered users"))
            {
                return "Instagram не отдал данные публикации. Возможно, публикация приватная или требует входа в Instagram. Нажмите «Настроить…» в строке «Вход» и подключите расширение, выберите браузер или файл входа для Instagram, либо откройте ссылку в браузере.";
            }
            return "Не удалось получить данные публикации Instagram." +
                   (string.IsNullOrWhiteSpace(line) ? string.Empty : " " + line);
        }

        private static string FindErrorLine(string stderr)
        {
            string lastError = null;
            string lastLine = null;
            if (string.IsNullOrWhiteSpace(stderr)) return null;
            foreach (var raw in stderr.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var line = raw.Trim();
                if (line.Length == 0) continue;
                lastLine = line;
                if (line.IndexOf("ERROR:", StringComparison.OrdinalIgnoreCase) >= 0) lastError = line;
            }
            return lastError ?? lastLine;
        }

        private static void DownloadImage(string url, string path)
        {
            var request = CreateRequest(url, "image/jpeg,image/*;q=0.8");
            using (var response = (HttpWebResponse)request.GetResponse())
            {
                var contentType = response.ContentType ?? string.Empty;
                if (!contentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidOperationException("сервер вернул не изображение");
                }
                using (var input = response.GetResponseStream())
                using (var output = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    input.CopyTo(output);
                }
            }
            if (!File.Exists(path) || new FileInfo(path).Length <= 0)
            {
                throw new InvalidOperationException("получен пустой файл");
            }
        }

        private static HttpWebRequest CreateRequest(string url, string accept)
        {
            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
            var request = (HttpWebRequest)WebRequest.Create(url);
            request.Method = "GET";
            request.UserAgent = SafariUserAgent;
            request.Accept = accept;
            request.AllowAutoRedirect = true;
            request.Timeout = 15000;
            request.ReadWriteTimeout = 15000;
            request.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
            return request;
        }

        private static string QuoteArgument(string arg)
        {
            arg = arg ?? string.Empty;
            if (arg.Length > 0 && arg.IndexOfAny(new[] { ' ', '\t', '\n', '\v', '"' }) < 0) return arg;
            var sb = new StringBuilder();
            sb.Append('"');
            var backslashes = 0;
            foreach (var ch in arg)
            {
                if (ch == '\\')
                {
                    backslashes++;
                    continue;
                }
                if (ch == '"')
                {
                    sb.Append('\\', backslashes * 2 + 1);
                    sb.Append('"');
                    backslashes = 0;
                    continue;
                }
                if (backslashes > 0) sb.Append('\\', backslashes);
                backslashes = 0;
                sb.Append(ch);
            }
            if (backslashes > 0) sb.Append('\\', backslashes * 2);
            sb.Append('"');
            return sb.ToString();
        }

        private static void TryDeleteDirectory(string path)
        {
            try
            {
                if (Directory.Exists(path)) Directory.Delete(path, true);
            }
            catch
            {
            }
        }
    }
}
