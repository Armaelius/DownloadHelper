using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

internal static class DownloadHelperTests
{
    private static int _passed;
    private static int _failed;
    private static Assembly _assembly;
    private static Type _builderType;
    private static string _assemblyPath;

    private static void Check(bool condition, string name)
    {
        if (condition)
        {
            _passed++;
        }
        else
        {
            _failed++;
            Console.WriteLine("FAIL: " + name);
        }
    }

    private static bool Normalize(string input, out string url, out string error)
    {
        var method = _builderType.GetMethod("TryNormalizeUrl", BindingFlags.Public | BindingFlags.Static);
        var args = new object[] { input, null, null };
        var result = (bool)method.Invoke(null, args);
        url = args[1] as string;
        error = args[2] as string;
        return result;
    }

    private static void Accept(string input, string expected)
    {
        string url, error;
        var ok = Normalize(input, out url, out error);
        Check(ok && string.Equals(url, expected, StringComparison.Ordinal),
            "accept " + input + " => " + url + " (" + error + ")");
    }

    private static void Reject(string input, string errorPart)
    {
        string url, error;
        var ok = Normalize(input, out url, out error);
        Check(!ok && !string.IsNullOrEmpty(error) &&
              (string.IsNullOrEmpty(errorPart) || error.IndexOf(errorPart, StringComparison.OrdinalIgnoreCase) >= 0),
            "reject " + (input ?? "<null>") + " => " + ok + " / " + error);
    }

    private static void TestUrls()
    {
        Accept("https://youtu.be/808tkeJb3rg?si=y_0M7CSy5002Kbvp", "https://www.youtube.com/watch?v=808tkeJb3rg");
        Accept("https://www.youtube.com/watch?v=808tkeJb3rg&list=RD808tkeJb3rg&index=2", "https://www.youtube.com/watch?v=808tkeJb3rg");
        Accept("https://m.youtube.com/watch?list=RD808tkeJb3rg&v=808tkeJb3rg&index=3", "https://www.youtube.com/watch?v=808tkeJb3rg");
        Accept("https://music.youtube.com/watch?v=808tkeJb3rg&list=RD808tkeJb3rg", "https://www.youtube.com/watch?v=808tkeJb3rg");
        Accept("https://www.youtube.com/shorts/808tkeJb3rg?feature=share", "https://www.youtube.com/watch?v=808tkeJb3rg");
        Accept("https://www.youtube.com/live/808tkeJb3rg", "https://www.youtube.com/watch?v=808tkeJb3rg");
        Accept("https://www.youtube-nocookie.com/embed/808tkeJb3rg", "https://www.youtube.com/watch?v=808tkeJb3rg");
        Accept("  <https://youtu.be/808tkeJb3rg?si=x>  ", "https://www.youtube.com/watch?v=808tkeJb3rg");
        Accept("youtu.be/808tkeJb3rg", "https://www.youtube.com/watch?v=808tkeJb3rg");

        Accept("https://www.instagram.com/reel/CxYzAbC1234/?igsh=abc#frag", "https://www.instagram.com/reel/CxYzAbC1234/");
        Accept("https://instagram.com/reels/CxYzAbC1234/", "https://www.instagram.com/reel/CxYzAbC1234/");
        Accept("https://m.instagram.com/p/CxYzAbC1234/", "https://www.instagram.com/p/CxYzAbC1234/");
        Accept("https://www.instagram.com/tv/CxYzAbC1234/", "https://www.instagram.com/tv/CxYzAbC1234/");

        Accept("https://www.tiktok.com/@author.name/video/7312345678901234567?_t=abc#frag", "https://www.tiktok.com/@author.name/video/7312345678901234567");
        Accept("https://vm.tiktok.com/ZMabc123/", "https://vm.tiktok.com/ZMabc123");
        Accept("https://www.tiktok.com/t/ZTabc123/?_t=x", "https://www.tiktok.com/t/ZTabc123/");

        Accept("https://vk.com/video-123456_789012?list=abc#frag", "https://vk.com/video-123456_789012");
        Accept("https://vkvideo.ru/video-123_456", "https://vk.com/video-123_456");
        Accept("https://m.vk.com/video-123_456", "https://vk.com/video-123_456");
        Accept("https://vk.com/video?z=video-123_456", "https://vk.com/video-123_456");
        Accept("https://vk.com/video_ext.php?oid=-123&id=456", "https://vk.com/video-123_456");
        Accept("https://vk.com/clip-123_456", "https://vk.com/clip-123_456");

        Accept("https://rutube.ru/video/a1b2c3d4e5f60718293a4b5c6d7e8f90/?t=1#frag", "https://rutube.ru/video/a1b2c3d4e5f60718293a4b5c6d7e8f90/");
        Accept("https://rutube.ru/shorts/abcdef1234567890/", "https://rutube.ru/shorts/abcdef1234567890/");

        Reject("https://www.youtube.com/playlist?list=RD808tkeJb3rg", "не на отдельное видео YouTube");
        Reject("https://www.youtube.com/watch?v=short", "не на отдельное видео YouTube");
        Reject("https://www.instagram.com/author/", "не на отдельную публикацию");
        Reject("https://www.instagram.com/stories/author/123/", "не на отдельную публикацию");
        Reject("https://www.tiktok.com/@author", "не на отдельное видео TikTok");
        Reject("https://www.tiktok.com/tag/cats", "не на отдельное видео TikTok");
        Reject("https://vk.com/durov", "не на отдельное видео VK");
        Reject("https://vk.com/video", "не на отдельное видео VK");
        Reject("https://rutube.ru/channel/123/", "не на отдельное видео Rutube");
        Reject("https://rutube.ru/video/", "не на отдельное видео Rutube");
        Reject("https://example.com/video", "пока не поддерживается");
        Reject("https://www.facebook.com/watch/?v=123", "пока не поддерживается");
        Reject("https://dailymotion.com/video/x123", "пока не поддерживается");

        Reject("", "Вставьте ссылку");
        Reject("javascript:alert(1)", "распознать ссылку");
        Reject("ftp://youtube.com/watch?v=808tkeJb3rg", "распознать ссылку");
        Reject("https://user:pass@youtube.com/watch?v=808tkeJb3rg", "логином или паролем");
        Reject("https://youtube.com@evil.example/watch?v=808tkeJb3rg", "логином или паролем");
        Reject("https://youtube.com:8443/watch?v=808tkeJb3rg", "стандартный порт");
        Reject("https://youtube.com:80/watch?v=808tkeJb3rg", "стандартный порт");
        Reject("https://youtube.com/watch?v=808tkeJb3rg\\..\\x", "недопустимые");
        Reject("https://youtube.com/watch?v=808tkeJb3rg\nhttps://example.com", "недопустимые");
        Reject("https://youtube.com/watch?v=808tkeJb3rg" + new string('a', 5000), "слишком длинная");
        Reject("http://localhost/video", "пока не поддерживается");
        Reject("https://youtube.com.evil.example/watch?v=808tkeJb3rg", "пока не поддерживается");
        Reject("https://example.com/video", "пока не поддерживается");
    }

    private static void TestIdsAndLabels()
    {
        var getId = _builderType.GetMethod("TryGetVideoId", BindingFlags.Public | BindingFlags.Static);
        var getLabel = _builderType.GetMethod("GetSiteLabel", BindingFlags.Public | BindingFlags.Static);
        foreach (var pair in new[]
        {
            new[] { "https://www.youtube.com/watch?v=2XCSjan_4Rc", "2XCSjan_4Rc" },
            new[] { "https://www.instagram.com/reel/CxYzAbC1234/", "CxYzAbC1234" },
            new[] { "https://www.tiktok.com/@author/video/7312345678901234567", "7312345678901234567" },
            new[] { "https://rutube.ru/video/a1b2c3d4e5f60718293a4b5c6d7e8f90/", "a1b2c3d4e5f60718293a4b5c6d7e8f90" },
            new[] { "https://vk.com/video-123456_789012", "-123456_789012" },
            new[] { "https://vk.com/clip-123_456", "-123_456" }
        })
        {
            var args = new object[] { pair[0], null };
            var ok = (bool)getId.Invoke(null, args);
            Check(ok && string.Equals(args[1] as string, pair[1], StringComparison.Ordinal), "id " + pair[0] + " => " + args[1]);
        }
        foreach (var raw in new[]
        {
            "https://vm.tiktok.com/ZMabc123",
            "https://www.tiktok.com/t/ZTabc123/"
        })
        {
            var args = new object[] { raw, null };
            var ok = (bool)getId.Invoke(null, args);
            Check(!ok, "unstable id rejected " + raw);
        }
        foreach (var pair in new[]
        {
            new[] { "https://youtu.be/2XCSjan_4Rc", "YouTube" },
            new[] { "https://www.instagram.com/reel/CxYzAbC1234/", "Instagram" },
            new[] { "https://vm.tiktok.com/ZMabc123", "TikTok" },
            new[] { "https://vkvideo.ru/video-123_456", "VK Video" },
            new[] { "https://rutube.ru/video/a1b2c3d4e5f60718293a4b5c6d7e8f90/", "Rutube" }
        })
        {
            Check(string.Equals(getLabel.Invoke(null, new object[] { pair[0] }) as string, pair[1], StringComparison.Ordinal),
                "label " + pair[0]);
        }
    }

    private static void TestArguments()
    {
        var requestType = _assembly.GetType("DownloadHelper.DownloadRequest", true);
        var request = Activator.CreateInstance(requestType, true);
        requestType.GetProperty("Url").SetValue(request, "https://www.instagram.com/reel/CxYzAbC1234/", null);
        requestType.GetProperty("MaxHeight").SetValue(request, 720, null);
        requestType.GetProperty("OutputDirectory").SetValue(request, @"C:\Temp\out", null);
        requestType.GetProperty("TempDirectory").SetValue(request, @"C:\Temp\job", null);
        requestType.GetProperty("CookieBrowser").SetValue(request, string.Empty, null);
        requestType.GetProperty("CookieFile").SetValue(request, string.Empty, null);
        var build = _builderType.GetMethod("BuildArguments", BindingFlags.Public | BindingFlags.Static);
        var args = ((IEnumerable)build.Invoke(null, new[] { request })).Cast<string>().ToList();
        Check(args.Contains("--no-playlist"), "playlist disabled");
        var playlistIndex = args.IndexOf("--playlist-items");
        Check(playlistIndex >= 0 && playlistIndex + 1 < args.Count && args[playlistIndex + 1] == "1", "playlist items 1");
        Check(args.Contains("--no-overwrites"), "no overwrites");
        Check(args.Contains("--no-quiet"), "no quiet for skip detection");
        var formatIndex = args.IndexOf("--format");
        Check(formatIndex >= 0 && args[formatIndex + 1].Contains("height<=720") && args[formatIndex + 1].Contains("width<=720"), "format selector 720");
        Check(args.Count > 0 && args[args.Count - 1] == "https://www.instagram.com/reel/CxYzAbC1234/", "url at end");

        var cookieFileRequest = Activator.CreateInstance(requestType, true);
        requestType.GetProperty("Url").SetValue(cookieFileRequest, "https://www.instagram.com/p/DhVyew1ts8p/", null);
        requestType.GetProperty("CookieFile").SetValue(cookieFileRequest, @"C:\Temp\cookies.txt", null);
        requestType.GetProperty("CookieBrowser").SetValue(cookieFileRequest, "firefox", null);
        var cookieArgs = ((IEnumerable)build.Invoke(null, new[] { cookieFileRequest })).Cast<string>().ToList();
        var cookiesIndex = cookieArgs.IndexOf("--cookies");
        Check(cookiesIndex >= 0 && cookiesIndex + 1 < cookieArgs.Count && cookieArgs[cookiesIndex + 1] == @"C:\Temp\cookies.txt", "cookie file argument");
        Check(!cookieArgs.Contains("--cookies-from-browser"), "cookie file has priority");

        var browserRequest = Activator.CreateInstance(requestType, true);
        requestType.GetProperty("Url").SetValue(browserRequest, "https://www.instagram.com/p/DhVyew1ts8p/", null);
        requestType.GetProperty("CookieBrowser").SetValue(browserRequest, "chrome", null);
        var browserArgs = ((IEnumerable)build.Invoke(null, new[] { browserRequest })).Cast<string>().ToList();
        var browserIndex = browserArgs.IndexOf("--cookies-from-browser");
        Check(browserIndex >= 0 && browserIndex + 1 < browserArgs.Count && browserArgs[browserIndex + 1] == "chrome", "cookie browser argument");
    }

    private static void TestInstagramPhotos()
    {
        var photoType = _assembly.GetType("DownloadHelper.InstagramPhotoDownloader", true);
        var getShortcode = photoType.GetMethod("TryGetPhotoShortcode", BindingFlags.Public | BindingFlags.Static);
        foreach (var pair in new[]
        {
            new[] { "https://www.instagram.com/p/DhVyew1ts8p/", "DhVyew1ts8p" },
            new[] { "https://m.instagram.com/p/DgzdT_Xof8u/?img_index=1", "DgzdT_Xof8u" }
        })
        {
            var args = new object[] { pair[0], null };
            var ok = (bool)getShortcode.Invoke(null, args);
            Check(ok && string.Equals(args[1] as string, pair[1], StringComparison.Ordinal), "photo shortcode " + pair[0] + " => " + args[1]);
        }
        foreach (var raw in new[]
        {
            "https://www.instagram.com/reel/DhEZB7PKtWO/",
            "https://www.instagram.com/share/GGpMsIZb1",
            "https://www.instagram.com.evil.example/p/DhVyew1ts8p/"
        })
        {
            var args = new object[] { raw, null };
            Check(!(bool)getShortcode.Invoke(null, args), "photo shortcode rejected " + raw);
        }

        var getTarget = photoType.GetMethod("GetTargetPath", BindingFlags.Public | BindingFlags.Static);
        var getCarouselTarget = photoType.GetMethod("GetCarouselTargetPath", BindingFlags.Public | BindingFlags.Static);
        Check(string.Equals(Path.GetFileName((string)getTarget.Invoke(null, new object[] { @"C:\Temp\out", "DhVyew1ts8p" })),
            "Instagram_DhVyew1ts8p.jpg", StringComparison.Ordinal), "single photo filename");
        Check(string.Equals(Path.GetFileName((string)getCarouselTarget.Invoke(null, new object[] { @"C:\Temp\out", "DcmEsC2H8LF", 1 })),
            "Instagram_DcmEsC2H8LF_01.jpg", StringComparison.Ordinal), "carousel first filename");
        Check(string.Equals(Path.GetFileName((string)getCarouselTarget.Invoke(null, new object[] { @"C:\Temp\out", "DcmEsC2H8LF", 9 })),
            "Instagram_DcmEsC2H8LF_09.jpg", StringComparison.Ordinal), "carousel ninth filename");
        Check(string.Equals(Path.GetFileName((string)getCarouselTarget.Invoke(null, new object[] { @"C:\Temp\out", "DcmEsC2H8LF", 100 })),
            "Instagram_DcmEsC2H8LF_100.jpg", StringComparison.Ordinal), "carousel three-digit filename");

        var isFallback = photoType.GetMethod("IsPhotoFallbackError", BindingFlags.Public | BindingFlags.Static);
        foreach (var line in new[]
        {
            "ERROR: [Instagram] DhVyew1ts8p: There is no video in this post",
            "ERROR: [Instagram] DcmEmhyn1uS: No video formats found!",
            "ERROR: [Instagram] DgzdT_Xof8u: Instagram sent an empty media response."
        })
        {
            Check((bool)isFallback.Invoke(null, new object[] { line }), "photo fallback " + line);
        }
        foreach (var line in new[] { null, string.Empty, "ERROR: Unable to download webpage", "ERROR: Unsupported URL" })
        {
            Check(!(bool)isFallback.Invoke(null, new object[] { line }), "photo fallback rejected " + (line ?? "<null>"));
        }
    }

    private static void TestCookiePreparerAndIntegration()
    {
        var temp = Path.Combine(Path.GetTempPath(), "dh-unit-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temp);
        try
        {
            var preparerType = _assembly.GetType("DownloadHelper.CookieFilePreparer", true);
            var prepare = preparerType.GetMethod("TryPrepare", BindingFlags.Public | BindingFlags.Static);
            var jsonPath = Path.Combine(temp, "login.json");
            File.WriteAllText(jsonPath,
                "[{\"name\":\"sessionid\",\"value\":\"abc123\",\"domain\":\"instagram.com\",\"path\":\"/\",\"hostOnly\":true,\"secure\":true,\"session\":true}," +
                "{\"name\":\"csrftoken\",\"value\":\"token\",\"domain\":\".instagram.com\",\"path\":\"/\",\"hostOnly\":false,\"secure\":true,\"expirationDate\":1893456000}," +
                "{\"name\":\"bad\",\"value\":\"line1\\nline2\",\"domain\":\".instagram.com\",\"path\":\"/\"}]",
                new System.Text.UTF8Encoding(false));
            var args = new object[] { jsonPath, false, null, null };
            var ok = (bool)prepare.Invoke(null, args);
            Check(ok, "json cookies converted");
            var prepared = args[2] as string;
            var error = args[3] as string;
            Check(!string.IsNullOrEmpty(prepared) && File.Exists(prepared), "prepared cookie file exists " + error);
            var converted = File.ReadAllText(prepared);
            Check(converted.StartsWith("# Netscape HTTP Cookie File\n"), "prepared file has Netscape header");
            Check(converted.Contains("instagram.com\tFALSE\t/\tTRUE\t0\tsessionid\tabc123\n"), "host-only session cookie converted");
            Check(converted.Contains(".instagram.com\tTRUE\t/\tTRUE\t1893456000\tcsrftoken\ttoken\n"), "domain expiry cookie converted");
            Check(!converted.Contains("line1") && !converted.Contains("bad\t"), "unsafe cookie skipped");

            var argsAgain = new object[] { jsonPath, false, null, null };
            Check((bool)prepare.Invoke(null, argsAgain) && string.Equals(prepared, argsAgain[2] as string, StringComparison.Ordinal),
                "prepared cookie file cached by content");

            var playwrightPath = Path.Combine(temp, "storage.json");
            File.WriteAllText(playwrightPath,
                "{\"cookies\":[{\"name\":\"ms\",\"value\":\"v\",\"domain\":\".youtube.com\",\"path\":\"/\",\"hostOnly\":false,\"secure\":true,\"expirationDate\":1893456000000}],\"origins\":[]}",
                new System.Text.UTF8Encoding(false));
            var pwArgs = new object[] { playwrightPath, false, null, null };
            Check((bool)prepare.Invoke(null, pwArgs), "playwright json converted");
            var pwText = File.ReadAllText(pwArgs[2] as string);
            Check(pwText.Contains(".youtube.com\tTRUE\t/\tTRUE\t1893456000\tms\tv\n"), "millisecond expiry converted");

            var badPath = Path.Combine(temp, "bad.json");
            File.WriteAllText(badPath, "{\"cookies\":[{\"name\":\"x\"", new System.Text.UTF8Encoding(false));
            var badArgs = new object[] { badPath, false, null, null };
            Check(!(bool)prepare.Invoke(null, badArgs) && !string.IsNullOrEmpty(badArgs[3] as string), "bad json rejected with message");
            var emptyArgs = new object[] { Path.Combine(temp, "empty.json"), false, null, null };
            File.WriteAllText(Path.Combine(temp, "empty.json"), "[]", new System.Text.UTF8Encoding(false));
            Check(!(bool)prepare.Invoke(null, emptyArgs) && (emptyArgs[3] as string).IndexOf("нет записей", StringComparison.OrdinalIgnoreCase) >= 0,
                "empty json rejected");

            var netscapePath = Path.Combine(temp, "cookies.txt");
            File.WriteAllText(netscapePath, "# Netscape HTTP Cookie File\n.example.com\tTRUE\t/\tTRUE\t0\tn\tv\n", new System.Text.UTF8Encoding(false));
            var nsArgs = new object[] { netscapePath, false, null, null };
            Check((bool)prepare.Invoke(null, nsArgs) && string.Equals(Path.GetFullPath(netscapePath), nsArgs[2] as string, StringComparison.Ordinal),
                "netscape file used directly");
            var snapArgs = new object[] { netscapePath, true, null, null };
            Check((bool)prepare.Invoke(null, snapArgs) && !string.Equals(Path.GetFullPath(netscapePath), snapArgs[2] as string, StringComparison.Ordinal),
                "netscape snapshot copied to cache");

            var integrationType = _assembly.GetType("DownloadHelper.CookieIntegration", true);
            var getFile = integrationType.GetMethod("GetIntegrationFile", BindingFlags.Public | BindingFlags.Static);
            var trySynced = integrationType.GetMethod("TryGetSyncedFile", BindingFlags.Public | BindingFlags.Static);
            var integrationPath = (string)getFile.Invoke(null, new object[] { temp });
            Check(integrationPath.EndsWith(Path.Combine("DownloadHelper-Integration", "login.txt"), StringComparison.Ordinal), "integration file path");
            var syncArgs = new object[] { null, DateTime.MinValue, temp };
            Check(!(bool)trySynced.Invoke(null, syncArgs), "integration missing reported");
            Directory.CreateDirectory(Path.GetDirectoryName(integrationPath));
            File.WriteAllText(integrationPath, "# Netscape HTTP Cookie File\n\n", new System.Text.UTF8Encoding(false));
            var syncArgs2 = new object[] { null, DateTime.MinValue, temp };
            Check((bool)trySynced.Invoke(null, syncArgs2) && string.Equals(integrationPath, syncArgs2[0] as string, StringComparison.Ordinal) &&
                  ((DateTime)syncArgs2[1]) > DateTime.MinValue, "integration file detected");

            var extensionSetupType = _assembly.GetType("DownloadHelper.ExtensionSetup", true);
            var buildArgs = extensionSetupType.GetMethod("BuildBrowserArguments", BindingFlags.Public | BindingFlags.Static);
            var normalArgs = (string)buildArgs.Invoke(null, new object[] { @"C:\Temp\Extension", false });
            Check(string.Equals(normalArgs, "--load-extension=\"C:\\Temp\\Extension\"", StringComparison.Ordinal), "browser load-extension arguments");
            Check(normalArgs.IndexOf("disable-extensions-except", StringComparison.OrdinalIgnoreCase) < 0, "other browser extensions stay enabled");
            var restoreArgs = (string)buildArgs.Invoke(null, new object[] { @"C:\Temp\Extension", true });
            Check(restoreArgs.EndsWith(" --restore-last-session", StringComparison.Ordinal), "browser restart restores session");
            var sanitizedArgs = (string)buildArgs.Invoke(null, new object[] { "bad\"path", false });
            Check(string.Equals(sanitizedArgs, "--load-extension=\"badpath\"", StringComparison.Ordinal), "browser path quote sanitized");
            var requiresManual = extensionSetupType.GetMethod("RequiresManualLoad", BindingFlags.Public | BindingFlags.Static);
            Check((bool)requiresManual.Invoke(null, new object[] { "chrome", @"C:\Temp\chrome.exe" }), "branded chrome uses manual extension load");
            Check(!(bool)requiresManual.Invoke(null, new object[] { "edge", @"C:\Temp\msedge.exe" }), "edge keeps command-line extension launch");
            var settingsType = _assembly.GetType("DownloadHelper.AppSettings", true);
            var modeSettings = Activator.CreateInstance(settingsType, true);
            settingsType.GetProperty("CookieBrowser").SetValue(modeSettings, "chrome", null);
            settingsType.GetProperty("CookieFile").SetValue(modeSettings, @"C:\cookies.txt", null);
            settingsType.GetProperty("UseIntegration").SetValue(modeSettings, false, null);
            var applyIntegration = extensionSetupType.GetMethod("ApplyIntegrationSettings", BindingFlags.Public | BindingFlags.Static);
            applyIntegration.Invoke(null, new object[] { modeSettings });
            Check((bool)settingsType.GetProperty("UseIntegration").GetValue(modeSettings, null), "manual extension load enables integration mode");
            Check(string.Equals(settingsType.GetProperty("CookieBrowser").GetValue(modeSettings, null) as string, string.Empty, StringComparison.Ordinal), "integration mode clears browser choice");
            Check(string.Equals(settingsType.GetProperty("CookieFile").GetValue(modeSettings, null) as string, string.Empty, StringComparison.Ordinal), "integration mode clears file choice");
        }
        finally
        {
            try { Directory.Delete(temp, true); } catch { }
        }
    }

    private static void TestErrors()
    {
        var runtimeType = _assembly.GetType("DownloadHelper.DownloadRuntime", true);
        var runtime = Activator.CreateInstance(runtimeType, true);
        var addLine = runtimeType.GetMethod("AddErrorLine", BindingFlags.Public | BindingFlags.Instance);
        var friendly = _builderType.GetMethod("BuildFriendlyError", BindingFlags.Public | BindingFlags.Static);
        foreach (var pair in new[]
        {
            new[] { "ERROR: Sign in to confirm you're not a bot", "требует войти" },
            new[] { "ERROR: DRM protected content", "DRM" },
            new[] { "ERROR: HTTP Error 429: Too Many Requests", "ограничил" },
            new[] { "ERROR: Unsupported URL: https://example.com", "Не удалось распознать" },
            new[] { "ERROR: Unable to download webpage: connection reset", "подключиться к сайту" },
            new[] { "ERROR: Video unavailable", "недоступно" },
            new[] { "ERROR: [Instagram] DhEZB7PKtWO: Instagram sent an empty media response. Use --cookies-from-browser for authentication.", "Instagram не отдал данные" },
            new[] { "ERROR: Cookies file must be Netscape formatted, not JSON.", "Netscape" }
        })
        {
            var fresh = Activator.CreateInstance(runtimeType, true);
            addLine.Invoke(fresh, new object[] { pair[0] });
            var message = friendly.Invoke(null, new object[] { fresh, 1, false }) as string;
            Check(!string.IsNullOrEmpty(message) && message.IndexOf(pair[1], StringComparison.OrdinalIgnoreCase) >= 0,
                "error " + pair[0] + " => " + message);
        }
        var emptyRuntime = Activator.CreateInstance(runtimeType, true);
        addLine.Invoke(emptyRuntime, new object[] { "ERROR: [Instagram] DhEZB7PKtWO: Instagram sent an empty media response. Use --cookies-from-browser for authentication." });
        var emptyMessage = (string)friendly.Invoke(null, new object[] { emptyRuntime, 1, false });
        Check(emptyMessage.IndexOf("прочитать cookies", StringComparison.OrdinalIgnoreCase) < 0, "empty media response is not cookie read failure");
    }

    private static string BuildManifest(string version, string minVersion, string installerUrl, string sha, long size, string name, string channel, int schema)
    {
        return "{\"schema\":" + schema + ",\"channel\":\"" + channel + "\",\"version\":\"" + version +
            "\",\"min_version\":\"" + minVersion + "\",\"published_at\":\"2026-12-30T02:46:59Z\",\"notes\":[\"Важное изменение\"]," +
            "\"installer\":{\"key\":\"installer\",\"name\":\"" + name + "\",\"url\":\"" + installerUrl + "\",\"sha256\":\"" + sha +
            "\",\"size\":" + size + "},\"update_endpoint\":\"https://downloadhelper.armael.ru/updates/stable.json\"}";
    }

    private static bool TryParseUpdate(MethodInfo parse, string json, Version current, out object info)
    {
        var args = new object[] { json, current, null };
        var ok = (bool)parse.Invoke(null, args);
        info = args[2];
        return ok;
    }

    private static object GetUpdateProperty(object instance, string name)
    {
        return instance.GetType().GetProperty(name, BindingFlags.Public | BindingFlags.Instance).GetValue(instance, null);
    }

    private static string HttpResponse(string body, int status, string reason)
    {
        var length = Encoding.UTF8.GetByteCount(body);
        return "HTTP/1.1 " + status + " " + reason + "\r\nContent-Type: application/json; charset=utf-8\r\nContent-Length: " +
            length + "\r\nConnection: close\r\n\r\n" + body;
    }

    private static int GetFreePort()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }

    private sealed class LocalUpdateServer : IDisposable
    {
        private readonly TcpListener _listener;
        private readonly Thread _thread;
        private readonly string _response;
        private readonly int _delayMs;

        public int Port { get; private set; }

        public LocalUpdateServer(string response, int delayMs)
        {
            _response = response;
            _delayMs = delayMs;
            _listener = new TcpListener(IPAddress.Loopback, 0);
            _listener.Start();
            Port = ((IPEndPoint)_listener.LocalEndpoint).Port;
            _thread = new Thread(Serve);
            _thread.IsBackground = true;
            _thread.Start();
        }

        private void Serve()
        {
            try
            {
                using (var client = _listener.AcceptTcpClient())
                using (var stream = client.GetStream())
                {
                    client.ReceiveTimeout = 2000;
                    var buffer = new byte[4096];
                    var request = new StringBuilder();
                    while (request.ToString().IndexOf("\r\n\r\n", StringComparison.Ordinal) < 0)
                    {
                        var read = stream.Read(buffer, 0, buffer.Length);
                        if (read <= 0)
                        {
                            break;
                        }
                        request.Append(Encoding.ASCII.GetString(buffer, 0, read));
                    }
                    if (_delayMs > 0)
                    {
                        Thread.Sleep(_delayMs);
                    }
                    if (_response != null)
                    {
                        var bytes = Encoding.UTF8.GetBytes(_response);
                        stream.Write(bytes, 0, bytes.Length);
                        stream.Flush();
                    }
                }
            }
            catch
            {
            }
            finally
            {
                try
                {
                    _listener.Stop();
                }
                catch
                {
                }
            }
        }

        public void Dispose()
        {
            try
            {
                _listener.Stop();
            }
            catch
            {
            }
        }
    }

    private sealed class LocalFileServer : IDisposable
    {
        private readonly TcpListener _listener;
        private readonly Thread _thread;
        private readonly byte[] _body;

        public int Port { get; private set; }

        public LocalFileServer(byte[] body)
        {
            _body = body;
            _listener = new TcpListener(IPAddress.Loopback, 0);
            _listener.Start();
            Port = ((IPEndPoint)_listener.LocalEndpoint).Port;
            _thread = new Thread(Serve);
            _thread.IsBackground = true;
            _thread.Start();
        }

        private void Serve()
        {
            try
            {
                using (var client = _listener.AcceptTcpClient())
                using (var stream = client.GetStream())
                {
                    client.ReceiveTimeout = 3000;
                    var buffer = new byte[4096];
                    var request = new StringBuilder();
                    while (request.ToString().IndexOf("\r\n\r\n", StringComparison.Ordinal) < 0)
                    {
                        var read = stream.Read(buffer, 0, buffer.Length);
                        if (read <= 0) break;
                        request.Append(Encoding.ASCII.GetString(buffer, 0, read));
                    }
                    var header = Encoding.ASCII.GetBytes(
                        "HTTP/1.1 200 OK\r\nContent-Type: application/octet-stream\r\nContent-Length: " +
                        _body.Length + "\r\nConnection: close\r\n\r\n");
                    stream.Write(header, 0, header.Length);
                    stream.Write(_body, 0, _body.Length);
                    stream.Flush();
                }
            }
            catch
            {
            }
            finally
            {
                try { _listener.Stop(); } catch { }
            }
        }

        public void Dispose()
        {
            try { _listener.Stop(); } catch { }
        }
    }

    private static void TestUpdates()
    {
        var checkerType = _assembly.GetType("DownloadHelper.UpdateChecker", true);
        var parse = checkerType.GetMethod("TryParseManifest", BindingFlags.Public | BindingFlags.Static);
        var checkAt = checkerType.GetMethod("CheckAt", BindingFlags.Public | BindingFlags.Static);
        var manifestField = checkerType.GetField("ManifestUrl", BindingFlags.Public | BindingFlags.Static);
        var timeoutField = checkerType.GetField("TimeoutMilliseconds", BindingFlags.Public | BindingFlags.Static);
        Check(string.Equals(manifestField.GetValue(null) as string, "https://downloadhelper.armael.ru/updates/stable.json", StringComparison.Ordinal), "update manifest endpoint");
        Check((int)timeoutField.GetValue(null) == 30000, "update timeout 30 seconds");

        var current = new Version(1, 6, 1);
        var installerUrl = "https://downloadhelper.armael.ru/download.php?file=installer";
        var sha = new string('a', 64);
        var valid = BuildManifest("9.9.9", "1.5.0", installerUrl, sha, 123456789L, "DownloadHelper-Setup-9.9.9.exe", "stable", 1);
        object info;
        Check(TryParseUpdate(parse, valid, current, out info) && info != null, "update manifest accepted");
        Check(info != null && string.Equals(GetUpdateProperty(info, "VersionText") as string, "9.9.9", StringComparison.Ordinal), "update version parsed");
        Check(info != null && string.Equals(GetUpdateProperty(info, "InstallerUrl") as string, installerUrl, StringComparison.Ordinal), "update installer url parsed");
        Check(info != null && string.Equals(GetUpdateProperty(info, "Sha256") as string, sha, StringComparison.Ordinal), "update sha parsed");
        Check(info != null && (long)GetUpdateProperty(info, "Size") == 123456789L, "update size parsed");
        var notes = info == null ? null : GetUpdateProperty(info, "Notes") as string[];
        Check(notes != null && notes.Length == 1 && notes[0] == "Важное изменение", "update notes parsed");
        Check(info != null && string.Equals(GetUpdateProperty(info, "InstallerName") as string, "DownloadHelper-Setup-9.9.9.exe", StringComparison.Ordinal), "update installer name parsed");

        Check(!TryParseUpdate(parse, valid, new Version(9, 9, 9), out info), "same version is not an update");
        Check(!TryParseUpdate(parse, valid, new Version(10, 0, 0), out info), "older manifest is ignored");
        var numeric = BuildManifest("1.7.10", "1.5.0", installerUrl, sha, 1000L, "DownloadHelper-Setup-1.7.10.exe", "stable", 1);
        Check(TryParseUpdate(parse, numeric, new Version(1, 7, 9), out info), "numeric version comparison");
        var uppercase = BuildManifest("9.9.9", "1.5.0", installerUrl, new string('A', 64), 123456789L, "DownloadHelper-Setup-9.9.9.exe", "stable", 1);
        Check(TryParseUpdate(parse, uppercase, current, out info) && string.Equals(GetUpdateProperty(info, "Sha256") as string, new string('a', 64), StringComparison.Ordinal), "sha normalized to lowercase");
        Check(!TryParseUpdate(parse, BuildManifest("9.9.9", "1.5.0", installerUrl, sha, 123456789L, "DownloadHelper-Setup-9.9.9.exe", "beta", 1), current, out info), "beta channel ignored");
        Check(!TryParseUpdate(parse, BuildManifest("9.9.9", "1.5.0", installerUrl, sha, 123456789L, "DownloadHelper-Setup-9.9.9.exe", "stable", 2), current, out info), "unknown manifest schema ignored");
        Check(!TryParseUpdate(parse, BuildManifest("9.9.9", "9.0.0", installerUrl, sha, 123456789L, "DownloadHelper-Setup-9.9.9.exe", "stable", 1), current, out info), "min version above current ignored");
        Check(TryParseUpdate(parse, BuildManifest("9.9.9", "1.6.1", installerUrl, sha, 123456789L, "DownloadHelper-Setup-9.9.9.exe", "stable", 1), current, out info), "min version equal current accepted");
        Check(!TryParseUpdate(parse, BuildManifest("9.9.9", "1.5.0", "https://evil.example/setup.exe", sha, 123456789L, "DownloadHelper-Setup-9.9.9.exe", "stable", 1), current, out info), "foreign installer host rejected");
        Check(!TryParseUpdate(parse, BuildManifest("9.9.9", "1.5.0", "http://downloadhelper.armael.ru/download.php?file=installer", sha, 123456789L, "DownloadHelper-Setup-9.9.9.exe", "stable", 1), current, out info), "insecure installer url rejected");
        Check(!TryParseUpdate(parse, BuildManifest("9.9.9", "1.5.0", installerUrl, new string('a', 63), 123456789L, "DownloadHelper-Setup-9.9.9.exe", "stable", 1), current, out info), "short sha rejected");
        Check(!TryParseUpdate(parse, BuildManifest("9.9.9", "1.5.0", installerUrl, new string('z', 64), 123456789L, "DownloadHelper-Setup-9.9.9.exe", "stable", 1), current, out info), "non hex sha rejected");
        Check(!TryParseUpdate(parse, BuildManifest("9.9.9", "1.5.0", installerUrl, sha, 0L, "DownloadHelper-Setup-9.9.9.exe", "stable", 1), current, out info), "zero installer size rejected");
        Check(!TryParseUpdate(parse, BuildManifest("9.9.9", "1.5.0", installerUrl, sha, 400L * 1024L * 1024L, "DownloadHelper-Setup-9.9.9.exe", "stable", 1), current, out info), "oversized installer rejected");
        Check(!TryParseUpdate(parse, BuildManifest("9.9.9", "1.5.0", installerUrl, sha, 123456789L, "..\\\\evil.exe", "stable", 1), current, out info), "unsafe installer name rejected");
        Check(!TryParseUpdate(parse, "{", current, out info), "broken json ignored");
        Check(!TryParseUpdate(parse, "[]", current, out info), "non object manifest ignored");
        Check(!TryParseUpdate(parse, "{\"schema\":1,\"channel\":\"stable\",\"version\":\"9.9.9\",\"min_version\":\"1.5.0\"}", current, out info), "manifest without installer ignored");

        using (var server = new LocalUpdateServer(HttpResponse(valid, 200, "OK"), 0))
        {
            var url = "http://127.0.0.1:" + server.Port + "/stable.json";
            var watch = Stopwatch.StartNew();
            var result = checkAt.Invoke(null, new object[] { url, current, 3000 });
            watch.Stop();
            Check(result != null && string.Equals(GetUpdateProperty(result, "VersionText") as string, "9.9.9", StringComparison.Ordinal), "update available via local manifest");
            Check(watch.ElapsedMilliseconds < 3000, "local manifest check completes in time");
        }
        using (var server = new LocalUpdateServer(HttpResponse(string.Empty, 503, "Service Unavailable"), 0))
        {
            var url = "http://127.0.0.1:" + server.Port + "/stable.json";
            var result = checkAt.Invoke(null, new object[] { url, current, 3000 });
            Check(result == null, "manifest http error is silent");
        }
        using (var server = new LocalUpdateServer(HttpResponse(valid, 200, "OK"), 5000))
        {
            var url = "http://127.0.0.1:" + server.Port + "/stable.json";
            var watch = Stopwatch.StartNew();
            var result = checkAt.Invoke(null, new object[] { url, current, 700 });
            watch.Stop();
            Check(result == null, "manifest timeout is silent");
            Check(watch.ElapsedMilliseconds < 4000, "manifest timeout is bounded");
        }
        var closedPort = GetFreePort();
        var refused = checkAt.Invoke(null, new object[] { "http://127.0.0.1:" + closedPort + "/stable.json", current, 3000 });
        Check(refused == null, "unavailable site is silent");
        Check(checkAt.Invoke(null, new object[] { "https://evil.example/stable.json", current, 1000 }) == null, "foreign manifest host rejected");
        Check(checkAt.Invoke(null, new object[] { "http://downloadhelper.armael.ru/updates/stable.json", current, 1000 }) == null, "insecure manifest url rejected");
    }

    private static void TestUpdateDownload()
    {
        var infoType = _assembly.GetType("DownloadHelper.UpdateInfo", true);
        var installerType = _assembly.GetType("DownloadHelper.UpdateInstaller", true);
        var download = installerType.GetMethod("DownloadInstaller", BindingFlags.Public | BindingFlags.Static);
        var verify = installerType.GetMethod("VerifyDownloadedFile", BindingFlags.Public | BindingFlags.Static);
        var temp = Path.Combine(Path.GetTempPath(), "dh-update-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temp);
        try
        {
            var body = new byte[200000];
            for (var i = 0; i < body.Length; i++) body[i] = (byte)(i * 31 + 7);
            string sha;
            using (var hash = SHA256.Create())
            {
                sha = BitConverter.ToString(hash.ComputeHash(body)).Replace("-", "").ToLowerInvariant();
            }
            const string name = "DownloadHelper-Setup-9.9.9.exe";
            object info;
            using (var server = new LocalFileServer(body))
            {
                info = MakeUpdateInfo(infoType, name, "http://127.0.0.1:" + server.Port + "/" + name, body.Length, sha);
                var lastDone = -1L;
                var lastTotal = -1L;
                Action<long, long> progress = (done, total) => { lastDone = done; lastTotal = total; };
                var downloaded = (string)download.Invoke(null, new object[] { info, temp, progress, CancellationToken.None });
                Check(!string.IsNullOrEmpty(downloaded) && File.Exists(downloaded), "update installer downloaded");
                Check(File.Exists(downloaded) && File.ReadAllBytes(downloaded).SequenceEqual(body), "downloaded update bytes match");
                Check(lastDone == body.Length && lastTotal == body.Length, "download progress reports completion");
            }
            Check((bool)verify.Invoke(null, new object[] { Path.Combine(temp, name), (long)body.Length, sha }), "downloaded update verifies");
            Check(!(bool)verify.Invoke(null, new object[] { Path.Combine(temp, name), (long)body.Length, new string('0', 64) }), "wrong update hash rejected");
            Check(!(bool)verify.Invoke(null, new object[] { Path.Combine(temp, name), (long)body.Length + 1, sha }), "wrong update size rejected");
            Check(!(bool)verify.Invoke(null, new object[] { Path.Combine(temp, "missing.exe"), (long)body.Length, sha }), "missing update file rejected");

            Exception badHashError = null;
            using (var server = new LocalFileServer(body))
            {
                var bad = MakeUpdateInfo(infoType, "bad-hash.exe", "http://127.0.0.1:" + server.Port + "/bad-hash.exe", body.Length, new string('0', 64));
                try { download.Invoke(null, new object[] { bad, temp, null, CancellationToken.None }); }
                catch (TargetInvocationException ex) { badHashError = ex.InnerException; }
            }
            Check(badHashError is InvalidDataException, "tampered update hash rejected during download");
            Check(!File.Exists(Path.Combine(temp, "bad-hash.exe")) && !File.Exists(Path.Combine(temp, "bad-hash.exe.part")), "failed update download leaves no installer");

            Exception sizeError = null;
            using (var server = new LocalFileServer(body))
            {
                var bad = MakeUpdateInfo(infoType, "bad-size.exe", "http://127.0.0.1:" + server.Port + "/bad-size.exe", body.Length + 1, sha);
                try { download.Invoke(null, new object[] { bad, temp, null, CancellationToken.None }); }
                catch (TargetInvocationException ex) { sizeError = ex.InnerException; }
            }
            Check(sizeError is InvalidDataException, "mismatched update size rejected during download");

            Exception hostError = null;
            var foreign = MakeUpdateInfo(infoType, name, "https://evil.example/" + name, body.Length, sha);
            try { download.Invoke(null, new object[] { foreign, temp, null, CancellationToken.None }); }
            catch (TargetInvocationException ex) { hostError = ex.InnerException; }
            Check(hostError is InvalidDataException, "foreign update installer host rejected");
        }
        finally
        {
            try { Directory.Delete(temp, true); } catch { }
        }
    }

    private static object MakeUpdateInfo(Type infoType, string name, string url, long size, string sha)
    {
        var info = Activator.CreateInstance(infoType, true);
        infoType.GetProperty("VersionText").SetValue(info, "9.9.9", null);
        infoType.GetProperty("InstallerName").SetValue(info, name, null);
        infoType.GetProperty("InstallerUrl").SetValue(info, url, null);
        infoType.GetProperty("Size").SetValue(info, size, null);
        infoType.GetProperty("Sha256").SetValue(info, sha, null);
        return info;
    }

    private static void SendNativeMessage(Stream stream, string json)
    {
        var bytes = Encoding.UTF8.GetBytes(json);
        var header = BitConverter.GetBytes(bytes.Length);
        stream.Write(header, 0, 4);
        stream.Write(bytes, 0, bytes.Length);
        stream.Flush();
    }

    private static string ReadNativeMessage(Stream stream)
    {
        var header = new byte[4];
        var offset = 0;
        while (offset < 4)
        {
            var read = stream.Read(header, offset, 4 - offset);
            if (read <= 0) return null;
            offset += read;
        }
        var length = BitConverter.ToInt32(header, 0);
        if (length <= 0 || length > 1024 * 1024) return null;
        var payload = new byte[length];
        offset = 0;
        while (offset < length)
        {
            var read = stream.Read(payload, offset, length - offset);
            if (read <= 0) return null;
            offset += read;
        }
        return Encoding.UTF8.GetString(payload);
    }

    private static void TestNativeHost()
    {
        var hostType = _assembly.GetType("DownloadHelper.NativeHost", true);
        var isHost = hostType.GetMethod("IsHostInvocation", BindingFlags.Public | BindingFlags.Static);
        Check((bool)isHost.Invoke(null, new object[] { new[] { "--native-host" } }), "native host explicit argument detected");
        Check((bool)isHost.Invoke(null, new object[] { new[] { "chrome-extension://abcdef/" } }), "native host chrome origin argument detected");
        Check(!(bool)isHost.Invoke(null, new object[] { new[] { "--register-native-host" } }), "normal application switches are not host mode");
        var registrationType = _assembly.GetType("DownloadHelper.NativeHostRegistration", true);
        Check(string.Equals(registrationType.GetField("HostName", BindingFlags.Public | BindingFlags.Static).GetValue(null) as string,
            "com.armael.downloadhelper", StringComparison.Ordinal), "native host name constant");
        Check(string.Equals(registrationType.GetField("ExtensionId", BindingFlags.Public | BindingFlags.Static).GetValue(null) as string,
            "cdacnjofajgfikfbbldcpfainmdngnke", StringComparison.Ordinal), "native host extension id constant");
        var manifestPath = registrationType.GetProperty("ManifestPath", BindingFlags.Public | BindingFlags.Static).GetValue(null, null) as string;
        Check(manifestPath != null && manifestPath.EndsWith(Path.Combine("native-host", "com.armael.downloadhelper.json"), StringComparison.Ordinal),
            "native host manifest path");

        var temp = Path.Combine(Path.GetTempPath(), "dh-native-host-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temp);
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = _assemblyPath,
                Arguments = "--native-host --integration-dir=\"" + temp + "\"",
                UseShellExecute = false,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };
            using (var host = Process.Start(psi))
            {
                Check(host != null, "native host process starts");
                var input = host.StandardInput.BaseStream;
                var output = host.StandardOutput.BaseStream;
                var loginText = "# Netscape HTTP Cookie File\n.example.com\tTRUE\t/\tTRUE\t0\tn\tv\n";
                SendNativeMessage(input, "{\"action\":\"writeIntegration\",\"text\":\"# Netscape HTTP Cookie File\\n.example.com\\tTRUE\\t/\\tTRUE\\t0\\tn\\tv\\n\"}");
                var writeResponse = ReadNativeMessage(output);
                Check(writeResponse != null && writeResponse.Contains("\"ok\":true") && writeResponse.Contains("\"count\":1"),
                    "native host writes integration message");
                var loginPath = Path.Combine(temp, "login.txt");
                Check(File.Exists(loginPath) && string.Equals(File.ReadAllText(loginPath), loginText, StringComparison.Ordinal),
                    "native host writes login file");
                SendNativeMessage(input, "{\"action\":\"ping\"}");
                var pingResponse = ReadNativeMessage(output);
                Check(pingResponse != null && pingResponse.Contains("\"ok\":true") && pingResponse.Contains("1.7.10"),
                    "native host ping returns version");
                SendNativeMessage(input, "{\"action\":\"download\",\"url\":\"https://example.com/video\"}");
                var badDownload = ReadNativeMessage(output);
                Check(badDownload != null && badDownload.Contains("\"ok\":false"), "native host rejects unsupported download url");
                SendNativeMessage(input, "{\"action\":\"download\"}");
                var emptyDownload = ReadNativeMessage(output);
                Check(emptyDownload != null && emptyDownload.Contains("\"ok\":false"), "native host rejects download without url");
                SendNativeMessage(input, "{\"action\":\"writeIntegration\",\"text\":\"bad\"}");
                var badResponse = ReadNativeMessage(output);
                Check(badResponse != null && badResponse.Contains("\"ok\":false"), "native host rejects invalid login data");
                host.StandardInput.Close();
                Check(host.WaitForExit(5000), "native host exits when stdin closes");
            }
        }
        finally
        {
            try { Directory.Delete(temp, true); } catch { }
        }
    }

    private static void TestRetryPolicyAndDownloadIpc()
    {
        var policyType = _assembly.GetType("DownloadHelper.DownloadRetryPolicy", true);
        var maxAttempts = (int)policyType.GetField("MaxAttempts", BindingFlags.Public | BindingFlags.Static).GetValue(null);
        Check(maxAttempts == 3, "download retry limit is three attempts");
        var shouldRetry = policyType.GetMethod("ShouldRetry", BindingFlags.Public | BindingFlags.Static);
        Func<int, int, bool, bool, bool, Exception, int, bool> retry =
            (attempt, limit, started, cancelled, photo, error, code) =>
                (bool)shouldRetry.Invoke(null, new object[] { attempt, limit, started, cancelled, photo, error, code });
        Check(retry(1, 3, false, false, false, null, 1), "failed launch before download is retried");
        Check(retry(2, 3, false, false, false, null, 1), "second failed launch before download is retried");
        Check(retry(1, 3, false, false, false, new Exception("start"), -1), "process start error is retried");
        Check(!retry(3, 3, false, false, false, null, 1), "third failure stops retries");
        Check(!retry(3, 3, false, false, false, new Exception("start"), -1), "third start error stops retries");
        Check(!retry(1, 3, true, false, false, null, 1), "download interrupted after start is not retried");
        Check(!retry(1, 3, false, true, false, null, 1), "cancelled download is not retried");
        Check(!retry(1, 3, false, false, true, null, 1), "photo fallback skips retries");
        Check(!retry(1, 3, false, false, false, null, 0), "successful launch is not retried");

        var ipcType = _assembly.GetType("DownloadHelper.DownloadIpc", true);
        var request = (string)ipcType.GetMethod("BuildDownloadRequest", BindingFlags.Public | BindingFlags.Static)
            .Invoke(null, new object[] { "https://www.youtube.com/watch?v=D-tjkwZ32MA" });
        var parseArgs = new object[] { request, null, null };
        var parsed = (bool)ipcType.GetMethod("TryParseDownloadRequest", BindingFlags.Public | BindingFlags.Static)
            .Invoke(null, parseArgs);
        Check(parsed && Equals(parseArgs[1], "https://www.youtube.com/watch?v=D-tjkwZ32MA"), "download ipc request roundtrip");
        var wrongArgs = new object[] { "{\"action\":\"other\",\"url\":\"https://youtube.com\"}", null, null };
        Check(!(bool)ipcType.GetMethod("TryParseDownloadRequest", BindingFlags.Public | BindingFlags.Static).Invoke(null, wrongArgs),
            "download ipc rejects wrong action");
        var response = (string)ipcType.GetMethod("BuildResponse", BindingFlags.Public | BindingFlags.Static)
            .Invoke(null, new object[] { false, "test message" });
        var responseArgs = new object[] { response, false, null };
        var responseParsed = (bool)ipcType.GetMethod("TryParseResponse", BindingFlags.Public | BindingFlags.Static)
            .Invoke(null, responseArgs);
        Check(responseParsed && (bool)responseArgs[1] == false && Equals(responseArgs[2], "test message"),
            "download ipc response roundtrip");

        var pipeName = "dh-ipc-test-" + Guid.NewGuid().ToString("N");
        var sendMethod = ipcType.GetMethod("TrySendToPipe", BindingFlags.Public | BindingFlags.Static);
        using (var server = new NamedPipeServerStream(pipeName, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.None))
        {
            string serverRequest = null;
            Exception serverError = null;
            var thread = new Thread(() =>
            {
                try
                {
                    server.WaitForConnection();
                    using (var reader = new StreamReader(server, Encoding.UTF8, false, 4096, true))
                    using (var writer = new StreamWriter(server, new UTF8Encoding(false), 4096, true))
                    {
                        serverRequest = reader.ReadLine();
                        writer.AutoFlush = true;
                        writer.WriteLine("{\"ok\":true}");
                    }
                }
                catch (Exception ex)
                {
                    serverError = ex;
                }
            });
            thread.IsBackground = true;
            thread.Start();
            var result = sendMethod.Invoke(null, new object[] { pipeName, "https://www.youtube.com/watch?v=D-tjkwZ32MA", 3000, 3000 });
            thread.Join(5000);
            var resultType = result.GetType();
            var connected = (bool)resultType.GetProperty("Connected").GetValue(result, null);
            var ok = (bool)resultType.GetProperty("Ok").GetValue(result, null);
            Check(serverError == null && connected && ok, "download ipc pipe roundtrip succeeds");
            var serverParseArgs = new object[] { serverRequest, null, null };
            var serverParsed = (bool)ipcType.GetMethod("TryParseDownloadRequest", BindingFlags.Public | BindingFlags.Static)
                .Invoke(null, serverParseArgs);
            Check(serverParsed && Equals(serverParseArgs[1], "https://www.youtube.com/watch?v=D-tjkwZ32MA"),
                "download ipc server receives normalized request");
        }
        var missing = sendMethod.Invoke(null, new object[] { "dh-missing-" + Guid.NewGuid().ToString("N"), "https://vk.com/video-1_2", 100, 200 });
        Check(!(bool)missing.GetType().GetProperty("Connected").GetValue(missing, null), "download ipc reports absent app");
    }

    private static int Main(string[] args)
    {
        if (args.Length < 1)
        {
            Console.Error.WriteLine("Usage: DownloadHelper.Tests.exe <DownloadHelper.exe>");
            return 2;
        }
        _assembly = Assembly.LoadFrom(args[0]);
        _assemblyPath = args[0];
        _builderType = _assembly.GetType("DownloadHelper.DownloadJobBuilder", true);
        TestUrls();
        TestIdsAndLabels();
        TestArguments();
        TestInstagramPhotos();
        TestCookiePreparerAndIntegration();
        TestErrors();
        TestUpdates();
        TestUpdateDownload();
        TestNativeHost();
        TestRetryPolicyAndDownloadIpc();
        Console.WriteLine("Passed: " + _passed + ", failed: " + _failed);
        return _failed == 0 ? 0 : 1;
    }
}
