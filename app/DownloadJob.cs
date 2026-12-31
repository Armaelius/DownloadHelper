using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace DownloadHelper
{
    internal sealed class DownloadRequest
    {
        public string Url { get; set; }
        public int MaxHeight { get; set; }
        public string OutputDirectory { get; set; }
        public string TempDirectory { get; set; }
        public string CookieBrowser { get; set; }
        public string CookieFile { get; set; }
        public string CookieSourceLabel { get; set; }
    }

    internal sealed class DownloadProgress
    {
        public double Percent { get; set; }
        public string Speed { get; set; }
        public string Eta { get; set; }
        public string FormatId { get; set; }
        public string VideoCodec { get; set; }
        public string AudioCodec { get; set; }
        public string Phase { get; set; }
    }

    internal sealed class DownloadRuntime
    {
        private readonly List<string> _errorLines = new List<string>();
        private readonly List<string> _logLines = new List<string>();

        public string Title { get; set; }
        public string FinalPath { get; set; }
        public string AlreadyDownloadedPath { get; set; }
        public string LastErrorLine { get; private set; }
        public string LastStderrLine { get; private set; }
        public IReadOnlyList<string> LogLines { get { return _logLines; } }
        public bool DownloadStarted { get; set; }
        public int Attempts { get; private set; }

        public DownloadRuntime()
        {
            Title = string.Empty;
            FinalPath = string.Empty;
            AlreadyDownloadedPath = string.Empty;
            LastErrorLine = string.Empty;
            LastStderrLine = string.Empty;
        }

        public void BeginAttempt(int attempt, int maxAttempts)
        {
            Attempts = attempt;
            DownloadStarted = false;
            Title = string.Empty;
            FinalPath = string.Empty;
            AlreadyDownloadedPath = string.Empty;
            LastErrorLine = string.Empty;
            LastStderrLine = string.Empty;
            _errorLines.Clear();
            AddLogLine("----- Попытка " + attempt + " из " + maxAttempts + " -----");
        }

        public void AddLogLine(string line)
        {
            if (string.IsNullOrEmpty(line)) return;
            if (_logLines.Count < 8000) _logLines.Add(line);
            var trimmed = line.Trim();
            if (trimmed.StartsWith("ERROR:", StringComparison.OrdinalIgnoreCase)) LastErrorLine = trimmed;
        }

        public void AddErrorLine(string line)
        {
            if (string.IsNullOrWhiteSpace(line)) return;
            var trimmed = line.Trim();
            LastStderrLine = trimmed;
            if (trimmed.StartsWith("ERROR:", StringComparison.OrdinalIgnoreCase))
            {
                LastErrorLine = trimmed;
            }
            if (_errorLines.Count < 80) _errorLines.Add(trimmed);
        }

        public string EffectiveErrorLine
        {
            get
            {
                return string.IsNullOrWhiteSpace(LastErrorLine) ? (LastStderrLine ?? string.Empty) : LastErrorLine;
            }
        }

        public string ErrorText
        {
            get
            {
                if (_errorLines.Count == 0) return LastErrorLine ?? string.Empty;
                return string.Join("\n", _errorLines.Skip(Math.Max(0, _errorLines.Count - 12)));
            }
        }

        public bool LooksLikeCookieFailure
        {
            get
            {
                var text = EffectiveErrorLine.ToLowerInvariant();
                return text.Contains("cookie database") || text.Contains("decrypt") ||
                       text.Contains("could not copy") || text.Contains("does not look like a netscape") ||
                       text.Contains("cookie file") ||
                       text.Contains("cookies are no longer valid") || text.Contains("invalid cookie") ||
                       text.Contains("expired cookie") || text.Contains("must be netscape");
            }
        }

        public bool LooksLikeLoginRequired
        {
            get
            {
                var text = EffectiveErrorLine.ToLowerInvariant();
                return text.Contains("sign in to confirm") || text.Contains("not a bot") ||
                        text.Contains("login required") || text.Contains("age-restricted") ||
                        text.Contains("confirm your age") || text.Contains("use --cookies") ||
                        text.Contains("login_required") || text.Contains("registered users") ||
                        text.Contains("requires authentication") || text.Contains("authentication required");
            }
        }

        public bool LooksLikeUnavailable
        {
            get
            {
                var text = EffectiveErrorLine.ToLowerInvariant();
                return text.Contains("video unavailable") || text.Contains("this video is unavailable") ||
                       text.Contains("private video") || text.Contains("has been removed") ||
                       text.Contains("removed by the uploader");
            }
        }
    }

    internal static class DownloadRetryPolicy
    {
        public const int MaxAttempts = 3;

        public static bool ShouldRetry(int attempt, int maxAttempts, bool downloadStarted, bool cancelled,
            bool photoFallback, Exception startError, int exitCode)
        {
            if (cancelled || downloadStarted || photoFallback || attempt >= maxAttempts) return false;
            if (startError != null) return true;
            return exitCode != 0;
        }
    }

    internal static class DownloadJobBuilder
    {
        public static List<string> BuildArguments(DownloadRequest request)
        {
            var args = new List<string>();
            args.Add("--ignore-config");
            args.Add("--no-playlist");
            args.Add("--playlist-items");
            args.Add("1");
            args.Add("--newline");
            args.Add("--color");
            args.Add("no_color");
            args.Add("--ffmpeg-location");
            args.Add(AppPaths.ToolsDirectory);
            args.Add("--paths");
            args.Add("temp:" + request.TempDirectory);
            args.Add("--paths");
            args.Add("home:" + request.OutputDirectory);
            args.Add("--windows-filenames");
            args.Add("--no-overwrites");
            args.Add("--merge-output-format");
            args.Add("mp4");
            args.Add("--remux-video");
            args.Add("mp4");
            args.Add("--embed-thumbnail");
            args.Add("--format");
            args.Add(BuildFormatSelector(request.MaxHeight));
            args.Add("--output");
            args.Add("%(title).120s [%(id)s] %(height)sp.%(ext)s");
            args.Add("--print");
            args.Add("before_dl:__TITLE__%(title)s");
            args.Add("--print");
            args.Add("after_move:__FINAL__%(filepath)s");
            args.Add("--progress");
            args.Add("--progress-delta");
            args.Add("0.2");
            args.Add("--progress-template");
            args.Add("download:__PROGRESS__|%(progress._percent_str)s|%(progress._speed_str)s|%(progress._eta_str)s|%(info.format_id)s|%(info.vcodec)s|%(info.acodec)s");
            args.Add("--no-simulate");
            args.Add("--no-quiet");
            AddCookieArguments(args, request);
            args.Add(request.Url);
            return args;
        }

        public static void AddCookieArguments(List<string> args, DownloadRequest request)
        {
            if (args == null || request == null) return;
            if (!string.IsNullOrWhiteSpace(request.CookieFile))
            {
                args.Add("--cookies");
                args.Add(request.CookieFile);
            }
            else if (!string.IsNullOrWhiteSpace(request.CookieBrowser))
            {
                args.Add("--cookies-from-browser");
                args.Add(request.CookieBrowser);
            }
        }

        public static string BuildFormatSelector(int maxHeight)
        {
            var h = maxHeight;
            var w = (int)Math.Ceiling(h * 16.0 / 9.0);
            var horizontal = string.Format(CultureInfo.InvariantCulture, "height<={0}][width<={1}", h, w);
            var vertical = string.Format(CultureInfo.InvariantCulture, "width<={0}][height<={1}", h, w);
            var candidates = new[]
            {
                "bv[" + horizontal + "][vcodec^=avc1]+ba[acodec^=mp4a]",
                "bv[" + vertical + "][vcodec^=avc1]+ba[acodec^=mp4a]",
                "bv[" + horizontal + "]+ba",
                "bv[" + vertical + "]+ba",
                "b[" + horizontal + "]",
                "b[" + vertical + "]"
            };
            return string.Join("/", candidates);
        }

        private const int MaxUrlLength = 4096;
        private static readonly Regex InstagramSharePathPattern = new Regex(@"^/share/([A-Za-z0-9_-]{5,40})/?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static readonly Regex InstagramPathPattern = new Regex(@"^/(p|reel|reels|tv)/([A-Za-z0-9_-]{5,64})/?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static readonly Regex TikTokVideoPathPattern = new Regex(@"^/@([A-Za-z0-9_.-]{2,40})/video/([0-9]{8,30})/?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static readonly Regex TikTokShortPathPattern = new Regex(@"^/t/([A-Za-z0-9_-]{5,40})/?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static readonly Regex VkVideoPathPattern = new Regex(@"^/(video|clip)(-?\d+_\d+)/?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static readonly Regex VkZPattern = new Regex(@"(?:^|[?&])z=video(-?\d+_\d+)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static readonly Regex RutubePathPattern = new Regex(@"^/(video|shorts)/([A-Za-z0-9_-]{8,64})/?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        public static bool TryNormalizeUrl(string input, out string url, out string error)
        {
            url = null;
            error = null;
            var text = (input ?? string.Empty).Trim();
            if (text.Length >= 2 && text[0] == '<' && text[text.Length - 1] == '>')
            {
                text = text.Substring(1, text.Length - 2).Trim();
            }
            if (text.Length == 0)
            {
                error = "Вставьте ссылку на видео или фото.";
                return false;
            }
            if (text.Length > MaxUrlLength)
            {
                error = "Ссылка слишком длинная.";
                return false;
            }
            foreach (var ch in text)
            {
                if (ch < 0x20 || ch == 0x7F || char.IsWhiteSpace(ch) || ch == '\\')
                {
                    error = "Ссылка содержит недопустимые пробелы или управляющие символы. Вставьте обычную ссылку на видео или фото.";
                    return false;
                }
            }
            if (text.IndexOf("://", StringComparison.Ordinal) < 0)
            {
                text = "https://" + text;
            }
            Uri uri;
            if (!Uri.TryCreate(text, UriKind.Absolute, out uri) ||
                (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            {
                error = "Не удалось распознать ссылку. Вставьте полную ссылку на видео или фото.";
                return false;
            }
            if (!string.IsNullOrEmpty(uri.UserInfo))
            {
                error = "Ссылки с логином или паролем внутри адреса не принимаются.";
                return false;
            }
            if (!uri.IsDefaultPort)
            {
                error = "Допускается только стандартный порт для выбранной схемы (80/443).";
                return false;
            }
            var host = NormalizeHost(uri.Host);
            if (IsYouTubeHost(host))
            {
                var videoId = ExtractYouTubeId(uri);
                if (videoId == null)
                {
                    error = "Это ссылка не на отдельное видео YouTube. Плейлисты и каналы не скачиваются — вставьте ссылку на конкретное видео (watch?v=… или youtu.be/…).";
                    return false;
                }
                url = "https://www.youtube.com/watch?v=" + videoId;
                return true;
            }
            if (IsHostOrSubdomain(host, "instagram.com"))
            {
                if (InstagramSharePathPattern.IsMatch(uri.AbsolutePath ?? string.Empty))
                {
                    string resolved;
                    string resolveError;
                    if (!TryResolveInstagramShare(uri, out resolved, out resolveError))
                    {
                        error = resolveError;
                        return false;
                    }
                    return TryNormalizeUrl(resolved, out url, out error);
                }
                var match = InstagramPathPattern.Match(uri.AbsolutePath ?? string.Empty);
                if (!match.Success)
                {
                    error = "Это ссылка не на отдельную публикацию или Reels Instagram. Вставьте ссылку на конкретный пост или Reels.";
                    return false;
                }
                var kind = match.Groups[1].Value.ToLowerInvariant();
                if (kind == "reels") kind = "reel";
                url = "https://www.instagram.com/" + kind + "/" + match.Groups[2].Value + "/";
                return true;
            }
            if (IsHostOrSubdomain(host, "tiktok.com"))
            {
                var path = uri.AbsolutePath ?? string.Empty;
                if (host == "vm.tiktok.com" || host == "vt.tiktok.com")
                {
                    var shortCode = path.Trim('/');
                    if (!Regex.IsMatch(shortCode, "^[A-Za-z0-9_-]{4,40}$"))
                    {
                        error = "Это ссылка не на отдельное видео TikTok. Вставьте ссылку вида tiktok.com/@автор/video/…";
                        return false;
                    }
                    url = "https://" + host + "/" + shortCode;
                    return true;
                }
                var shortPath = TikTokShortPathPattern.Match(path);
                if (shortPath.Success)
                {
                    url = "https://www.tiktok.com/t/" + shortPath.Groups[1].Value + "/";
                    return true;
                }
                var match = TikTokVideoPathPattern.Match(path);
                if (!match.Success)
                {
                    error = "Это ссылка не на отдельное видео TikTok. Вставьте ссылку вида tiktok.com/@автор/video/…";
                    return false;
                }
                url = "https://www.tiktok.com/@" + match.Groups[1].Value + "/video/" + match.Groups[2].Value;
                return true;
            }
            if (IsVkHost(host))
            {
                var pathMatch = VkVideoPathPattern.Match(uri.AbsolutePath ?? string.Empty);
                if (pathMatch.Success)
                {
                    var kind = pathMatch.Groups[1].Value.ToLowerInvariant();
                    var id = pathMatch.Groups[2].Value;
                    url = "https://vk.com/" + kind + id;
                    return true;
                }
                var query = Uri.UnescapeDataString(uri.Query ?? string.Empty);
                var queryMatch = VkZPattern.Match(query);
                if (queryMatch.Success)
                {
                    url = "https://vk.com/video" + queryMatch.Groups[1].Value;
                    return true;
                }
                if (string.Equals(uri.AbsolutePath, "/video_ext.php", StringComparison.OrdinalIgnoreCase))
                {
                    var oid = GetQueryValue(uri.Query, "oid");
                    var id = GetQueryValue(uri.Query, "id");
                    if (!string.IsNullOrWhiteSpace(oid) && !string.IsNullOrWhiteSpace(id))
                    {
                        url = "https://vk.com/video" + oid + "_" + id;
                        return true;
                    }
                }
                error = "Это ссылка не на отдельное видео VK Video. Вставьте ссылку вида vk.com/video… или vkvideo.ru/video…";
                return false;
            }
            if (IsHostOrSubdomain(host, "rutube.ru"))
            {
                var match = RutubePathPattern.Match(uri.AbsolutePath ?? string.Empty);
                if (!match.Success)
                {
                    error = "Это ссылка не на отдельное видео Rutube. Вставьте ссылку вида rutube.ru/video/…";
                    return false;
                }
                url = "https://rutube.ru/" + match.Groups[1].Value.ToLowerInvariant() + "/" + match.Groups[2].Value + "/";
                return true;
            }
            error = "Этот сайт пока не поддерживается. Доступны YouTube, Instagram, TikTok, VK Video и Rutube.";
            return false;
        }

        private static string NormalizeHost(string host)
        {
            try
            {
                var value = (host ?? string.Empty).Trim().TrimEnd('.');
                if (value.Length == 0) return string.Empty;
                return new IdnMapping().GetAscii(value).ToLowerInvariant();
            }
            catch
            {
                return string.Empty;
            }
        }

        private static bool TryResolveInstagramShare(Uri shareUri, out string resolvedUrl, out string error)
        {
            resolvedUrl = null;
            error = null;
            try
            {
                ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
                var endpoint = new Uri("https://www.instagram.com" + (shareUri.AbsolutePath ?? string.Empty).TrimEnd('/'));
                var request = (HttpWebRequest)WebRequest.Create(endpoint);
                request.Method = "GET";
                request.AllowAutoRedirect = false;
                request.UserAgent = "Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/17.0 Safari/605.1.15";
                request.Accept = "text/html,application/xhtml+xml,application/xml;q=0.9,*/*;q=0.8";
                request.Timeout = 8000;
                request.ReadWriteTimeout = 8000;
                request.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
                using (var response = (HttpWebResponse)request.GetResponse())
                {
                    var code = (int)response.StatusCode;
                    var location = response.Headers["Location"];
                    if (code >= 300 && code < 400 && !string.IsNullOrWhiteSpace(location))
                    {
                        Uri target;
                        if (Uri.TryCreate(new Uri("https://www.instagram.com/"), location, out target) &&
                            IsHostOrSubdomain(NormalizeHost(target.Host), "instagram.com"))
                        {
                            resolvedUrl = target.AbsoluteUri;
                            return true;
                        }
                    }
                }
            }
            catch (WebException ex)
            {
                if (ex.Response != null)
                {
                    try { ex.Response.Close(); } catch { }
                }
            }
            catch
            {
            }
            error = "Не удалось открыть короткую ссылку Instagram. Возможно, она устарела или скрыта. Откройте её в браузере и скопируйте адрес вида instagram.com/reel/… или instagram.com/p/…";
            return false;
        }

        private static bool IsHostOrSubdomain(string host, string domain)
        {
            return host == domain || host.EndsWith("." + domain, StringComparison.Ordinal);
        }

        private static bool IsYouTubeHost(string host)
        {
            return host == "youtu.be" || IsHostOrSubdomain(host, "youtube.com") || IsHostOrSubdomain(host, "youtube-nocookie.com");
        }

        private static bool IsVkHost(string host)
        {
            return IsHostOrSubdomain(host, "vk.com") || IsHostOrSubdomain(host, "vk.ru") || IsHostOrSubdomain(host, "vkvideo.ru");
        }

        private static string ExtractYouTubeId(Uri uri)
        {
            if (uri == null) return null;
            var host = NormalizeHost(uri.Host);
            var path = uri.AbsolutePath ?? string.Empty;
            string id = null;
            if (host == "youtu.be")
            {
                id = path.Trim('/').Split('/')[0];
            }
            else if (IsHostOrSubdomain(host, "youtube.com") || IsHostOrSubdomain(host, "youtube-nocookie.com"))
            {
                if (string.Equals(path.TrimEnd('/'), "/watch", StringComparison.OrdinalIgnoreCase))
                {
                    id = GetQueryValue(uri.Query, "v");
                }
                else
                {
                    var prefixes = new[] { "/shorts/", "/live/", "/embed/", "/v/" };
                    foreach (var prefix in prefixes)
                    {
                        if (path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                        {
                            id = path.Substring(prefix.Length).Split('/')[0];
                            break;
                        }
                    }
                }
            }
            if (string.IsNullOrWhiteSpace(id)) return null;
            id = Uri.UnescapeDataString(id).Trim();
            return Regex.IsMatch(id, "^[A-Za-z0-9_-]{11}$") ? id : null;
        }

        public static bool TryGetVideoId(string url, out string videoId)
        {
            videoId = null;
            Uri uri;
            if (!Uri.TryCreate(url ?? string.Empty, UriKind.Absolute, out uri)) return false;
            var host = NormalizeHost(uri.Host);
            var path = uri.AbsolutePath ?? string.Empty;
            if (IsYouTubeHost(host))
            {
                videoId = ExtractYouTubeId(uri);
                return videoId != null;
            }
            if (IsHostOrSubdomain(host, "instagram.com"))
            {
                var match = InstagramPathPattern.Match(path);
                if (!match.Success) return false;
                videoId = match.Groups[2].Value;
                return true;
            }
            if (IsHostOrSubdomain(host, "tiktok.com"))
            {
                if (host == "vm.tiktok.com" || host == "vt.tiktok.com") return false;
                var match = TikTokVideoPathPattern.Match(path);
                if (!match.Success) return false;
                videoId = match.Groups[2].Value;
                return true;
            }
            if (IsHostOrSubdomain(host, "rutube.ru"))
            {
                var match = RutubePathPattern.Match(path);
                if (!match.Success) return false;
                videoId = match.Groups[2].Value;
                return true;
            }
            if (IsVkHost(host))
            {
                var pathMatch = VkVideoPathPattern.Match(path);
                if (pathMatch.Success)
                {
                    videoId = pathMatch.Groups[2].Value;
                    return true;
                }
                var query = Uri.UnescapeDataString(uri.Query ?? string.Empty);
                var queryMatch = VkZPattern.Match(query);
                if (queryMatch.Success)
                {
                    videoId = queryMatch.Groups[1].Value;
                    return true;
                }
            }
            return false;
        }

        public static string GetSiteLabel(string url)
        {
            Uri uri;
            if (!Uri.TryCreate(url ?? string.Empty, UriKind.Absolute, out uri)) return "сайту";
            var host = NormalizeHost(uri.Host);
            if (IsYouTubeHost(host)) return "YouTube";
            if (IsHostOrSubdomain(host, "instagram.com")) return "Instagram";
            if (IsHostOrSubdomain(host, "tiktok.com")) return "TikTok";
            if (IsVkHost(host)) return "VK Video";
            if (IsHostOrSubdomain(host, "rutube.ru")) return "Rutube";
            return string.IsNullOrEmpty(host) ? "сайту" : host;
        }

        private static string GetQueryValue(string query, string key)
        {
            if (string.IsNullOrEmpty(query)) return null;
            foreach (var part in query.TrimStart('?').Split('&'))
            {
                var equals = part.IndexOf('=');
                if (equals <= 0) continue;
                var name = Uri.UnescapeDataString(part.Substring(0, equals));
                if (!string.Equals(name, key, StringComparison.OrdinalIgnoreCase)) continue;
                return Uri.UnescapeDataString(part.Substring(equals + 1).Replace("+", " "));
            }
            return null;
        }

        private const string ProgressPrefix = "__PROGRESS__|";
        private const string TitlePrefix = "__TITLE__";
        private const string FinalPrefix = "__FINAL__";
        private const string AlreadyDownloadedPrefix = "[download] ";
        private const string AlreadyDownloadedSuffix = " has already been downloaded";

        public static bool TryParseProgress(string line, out DownloadProgress progress)
        {
            progress = null;
            if (line == null || !line.StartsWith(ProgressPrefix, StringComparison.Ordinal)) return false;
            var parts = line.Substring(ProgressPrefix.Length).Split('|');
            if (parts.Length < 6) return false;

            double percent;
            var pct = parts[0].Trim().TrimEnd('%').Trim();
            if (!double.TryParse(pct, NumberStyles.Float, CultureInfo.InvariantCulture, out percent)) return false;
            var vcodec = parts[4].Trim();
            var acodec = parts[5].Trim();
            var hasVideo = !string.IsNullOrEmpty(vcodec) && !string.Equals(vcodec, "none", StringComparison.OrdinalIgnoreCase);
            var hasAudio = !string.IsNullOrEmpty(acodec) && !string.Equals(acodec, "none", StringComparison.OrdinalIgnoreCase);

            progress = new DownloadProgress
            {
                Percent = Math.Max(0.0, Math.Min(100.0, percent)),
                Speed = parts[1].Trim(),
                Eta = parts[2].Trim(),
                FormatId = parts[3].Trim(),
                VideoCodec = vcodec,
                AudioCodec = acodec,
                Phase = hasVideo && hasAudio ? "Скачивание" :
                        hasVideo ? "Скачивание видео" :
                        hasAudio ? "Скачивание звука" : "Скачивание"
            };
            return true;
        }

        public static bool TryParseTitle(string line, out string title)
        {
            title = null;
            if (line == null || !line.StartsWith(TitlePrefix, StringComparison.Ordinal)) return false;
            title = line.Substring(TitlePrefix.Length).Trim();
            return title.Length > 0;
        }

        public static bool TryParseFinalPath(string line, out string path)
        {
            path = null;
            if (line == null || !line.StartsWith(FinalPrefix, StringComparison.Ordinal)) return false;
            path = line.Substring(FinalPrefix.Length).Trim();
            return path.Length > 0;
        }

        public static bool TryParseAlreadyDownloaded(string line, out string path)
        {
            path = null;
            if (line == null) return false;
            var text = line.Trim();
            if (!text.StartsWith(AlreadyDownloadedPrefix, StringComparison.Ordinal) ||
                !text.EndsWith(AlreadyDownloadedSuffix, StringComparison.Ordinal))
            {
                return false;
            }
            var start = AlreadyDownloadedPrefix.Length;
            var length = text.Length - AlreadyDownloadedPrefix.Length - AlreadyDownloadedSuffix.Length;
            if (length <= 0) return false;
            var value = text.Substring(start, length).Trim();
            if (value.Length == 0) return false;
            path = value;
            return true;
        }

        public static string BuildFriendlyError(DownloadRuntime state, int exitCode, bool cookiesUsed)
        {
            var raw = state.EffectiveErrorLine ?? string.Empty;
            var text = raw.ToLowerInvariant();

            if (text.Contains("netscape") || text.Contains("must be netscape"))
            {
                return "Файл входа не подходит по формату. Выберите cookies.txt в формате Netscape или JSON-файл входа — Download Helper переведёт его автоматически.";
            }
            if (text.Contains("empty media response"))
            {
                return cookiesUsed
                    ? "Instagram не отдал данные публикации даже с выбранным входом. Проверьте, что вход в браузере актуален, или выберите свежий файл входа."
                    : "Instagram не отдал данные публикации: она приватная или требует входа. Нажмите «Настроить…» в строке «Вход» и подключите расширение, выберите браузер или файл входа.";
            }
            if (state.LooksLikeCookieFailure)
            {
                return "Не удалось прочитать вход из браузера. Закройте браузер и повторите; если не помогает — выберите файл входа или расширение «Интеграция с Download Helper».";
            }
            if (state.LooksLikeLoginRequired)
            {
                return cookiesUsed
                    ? "Сайт всё равно требует подтвердить вход. Откройте страницу в выбранном браузере под своим аккаунтом или выберите свежий файл входа."
                    : "Сайт требует войти или подтвердить, что вы не бот. Нажмите «Настроить…» в строке «Вход» и выберите расширение, браузер или файл входа.";
            }
            if (state.LooksLikeUnavailable)
            {
                return "Видео недоступно: удалено, приватное или заблокировано автором.";
            }
            if (text.Contains("drm"))
            {
                return "Видео защищено DRM — такие ролики скачать нельзя.";
            }
            if (text.Contains("not available in your country") || text.Contains("not available in your region") ||
                text.Contains("geo-restricted") || text.Contains("blocked it in your country"))
            {
                return "Видео недоступно в вашем регионе.";
            }
            if (text.Contains("rate limit") || text.Contains("too many requests") || text.Contains("captcha"))
            {
                return "Сайт временно ограничил загрузку или требует проверку. Попробуйте позже; может помочь вход через браузер или расширение.";
            }
            if (text.Contains("premieres in") || text.Contains("live event will begin") ||
                text.Contains("is not yet available"))
            {
                return "Видео ещё не вышло или трансляция ещё не началась.";
            }
            if (text.Contains("unsupported url") || text.Contains("is not a valid url"))
            {
                return "Не удалось распознать ссылку. Проверьте ссылку.";
            }
            if (text.Contains("requested format is not available") || text.Contains("no video formats found"))
            {
                return "Не удалось найти подходящий формат до выбранного качества. Попробуйте качество ниже.";
            }
            if (text.Contains("unable to download webpage") || text.Contains("failed to resolve") ||
                text.Contains("timed out") || text.Contains("getaddrinfo") || text.Contains("connection"))
            {
                return "Не удалось подключиться к сайту. Проверьте интернет и повторите.";
            }
            if (text.Contains("ffmpeg") || text.Contains("ffprobe"))
            {
                return "Не сработала сборка через FFmpeg. Переустановите приложение — компоненты идут в комплекте.";
            }
            if (text.Contains("permission denied") || text.Contains("access is denied"))
            {
                return "Нет доступа к папке сохранения. Выберите другую папку.";
            }
            if (text.Contains("no space left") || text.Contains("not enough space"))
            {
                return "На диске недостаточно места для загрузки.";
            }
            return "Не удалось скачать видео. Нажмите «Подробности», чтобы увидеть журнал.";
        }
    }
}
