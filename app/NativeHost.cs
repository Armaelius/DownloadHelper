using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace DownloadHelper
{
    internal static class NativeHost
    {
        public const string HostName = "com.armael.downloadhelper";
        private const int MaxMessageBytes = 8 * 1024 * 1024;

        public static bool IsHostInvocation(string[] args)
        {
            if (args != null)
            {
                for (var i = 0; i < args.Length; i++)
                {
                    var argument = args[i];
                    if (string.IsNullOrEmpty(argument)) continue;
                    if (string.Equals(argument, "--native-host", StringComparison.OrdinalIgnoreCase) ||
                        argument.StartsWith("chrome-extension://", StringComparison.OrdinalIgnoreCase))
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        public static int Run(string[] args)
        {
            try
            {
                var integrationDirectory = Path.Combine(AppPaths.GetDownloadsDirectory(), "DownloadHelper-Integration");
                if (args != null)
                {
                    foreach (var argument in args)
                    {
                        if (argument != null && argument.StartsWith("--integration-dir=", StringComparison.OrdinalIgnoreCase))
                        {
                            var value = argument.Substring("--integration-dir=".Length);
                            if (!string.IsNullOrWhiteSpace(value)) integrationDirectory = value;
                        }
                    }
                }
                var input = Console.OpenStandardInput();
                var output = Console.OpenStandardOutput();
                while (true)
                {
                    var length = ReadLength(input);
                    if (length < 0) break;
                    if (length == 0) continue;
                    if (length > MaxMessageBytes)
                    {
                        WriteResponse(output, Error("Слишком большое сообщение."));
                        break;
                    }
                    var bytes = new byte[length];
                    if (!ReadExactly(input, bytes, length)) break;
                    var json = Encoding.UTF8.GetString(bytes);
                    var response = HandleMessage(json, integrationDirectory);
                    try
                    {
                        WriteResponse(output, response);
                    }
                    catch
                    {
                        break;
                    }
                }
                return 0;
            }
            catch (Exception ex)
            {
                Log("fatal " + ex.Message);
                return 1;
            }
        }

        public static string HandleMessage(string json, string integrationDirectory)
        {
            string action = null;
            try
            {
                var root = new JavaScriptSerializer().DeserializeObject(json) as Dictionary<string, object>;
                if (root == null)
                {
                    Log("message rejected: invalid json");
                    return Error("Некорректное сообщение.");
                }
                object actionValue;
                if (root.TryGetValue("action", out actionValue)) action = actionValue as string;
                if (string.Equals(action, "ping", StringComparison.Ordinal))
                {
                    return Serialize(new Dictionary<string, object>
                    {
                        { "ok", true },
                        { "version", AppInfo.Version },
                        { "host", HostName }
                    });
                }
                if (string.Equals(action, "download", StringComparison.Ordinal))
                {
                    object urlValue;
                    var rawUrl = root.TryGetValue("url", out urlValue) ? urlValue as string : null;
                    string normalized;
                    string normalizeError;
                    if (!DownloadJobBuilder.TryNormalizeUrl(rawUrl, out normalized, out normalizeError))
                    {
                        Log("download rejected: invalid url");
                        return Error(normalizeError ?? "Ссылка не поддерживается.");
                    }
                    return ForwardDownload(normalized);
                }
                if (!string.Equals(action, "writeIntegration", StringComparison.Ordinal))
                {
                    Log("message rejected: unknown action");
                    return Error("Неизвестное действие.");
                }
                object textValue;
                if (!root.TryGetValue("text", out textValue)) return Error("Нет данных входа.");
                var text = textValue as string;
                if (string.IsNullOrWhiteSpace(text)) return Error("Пустые данные входа.");
                if (text.Length > MaxMessageBytes / 4) return Error("Слишком большой объём данных входа.");
                if (!text.StartsWith("# Netscape HTTP Cookie File", StringComparison.Ordinal))
                {
                    Log("write rejected: invalid format");
                    return Error("Некорректный формат данных входа.");
                }
                var count = CountCookieLines(text);
                if (count <= 0)
                {
                    Log("write rejected: no cookies");
                    return Error("Нет данных входа для сохранения.");
                }
                WriteAtomically(integrationDirectory, text);
                Log("writeIntegration ok count=" + count + " bytes=" + Encoding.UTF8.GetByteCount(text));
                return Serialize(new Dictionary<string, object>
                {
                    { "ok", true },
                    { "count", count },
                    { "time", DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() }
                });
            }
            catch (Exception ex)
            {
                Log("error action=" + (action ?? "?") + ": " + ex.Message);
                return Error("Не удалось сохранить вход: " + ex.Message);
            }
        }

        private static string ForwardDownload(string url)
        {
            var first = DownloadIpc.TrySend(url, 700, 15000);
            if (first.Connected)
            {
                if (first.Ok)
                {
                    Log("download ok");
                    return Serialize(new Dictionary<string, object> { { "ok", true } });
                }
                Log("download rejected by app");
                return Error(first.Message ?? "Не удалось поставить ссылку в очередь.");
            }

            try
            {
                var exePath = Process.GetCurrentProcess().MainModule.FileName;
                var workingDirectory = Path.GetDirectoryName(exePath);
                var psi = new ProcessStartInfo
                {
                    FileName = exePath,
                    WorkingDirectory = string.IsNullOrEmpty(workingDirectory) ? AppPaths.BaseDirectory : workingDirectory,
                    UseShellExecute = false
                };
                using (var launched = Process.Start(psi))
                {
                }
            }
            catch (Exception ex)
            {
                Log("download launch failed: " + ex.Message);
                return Error("Не удалось запустить Download Helper. Откройте приложение вручную и повторите.");
            }

            var deadline = DateTime.UtcNow.AddSeconds(25);
            DownloadSendResult last = null;
            while (DateTime.UtcNow < deadline)
            {
                Thread.Sleep(250);
                last = DownloadIpc.TrySend(url, 500, 15000);
                if (last.Connected) break;
            }
            if (last == null || !last.Connected)
            {
                Log("download failed: app did not start");
                return Error("Download Helper не запустился. Откройте приложение вручную и повторите.");
            }
            if (last.Ok)
            {
                Log("download ok");
                return Serialize(new Dictionary<string, object> { { "ok", true } });
            }
            Log("download rejected by app");
            return Error(last.Message ?? "Не удалось поставить ссылку в очередь.");
        }

        private static int CountCookieLines(string text)
        {
            var count = 0;
            foreach (var raw in text.Split('\n'))
            {
                var line = raw.TrimEnd('\r');
                if (line.Length == 0 || line[0] == '#') continue;
                if (line.IndexOf('\t') >= 0) count++;
            }
            return count;
        }

        private static void WriteAtomically(string directory, string text)
        {
            Directory.CreateDirectory(directory);
            var target = Path.Combine(directory, "login.txt");
            var temp = target + ".tmp-" + Process.GetCurrentProcess().Id;
            try
            {
                File.WriteAllText(temp, text, new UTF8Encoding(false));
                try
                {
                    if (File.Exists(target)) File.Replace(temp, target, null);
                    else File.Move(temp, target);
                }
                catch (IOException)
                {
                    if (File.Exists(target)) File.Delete(target);
                    File.Move(temp, target);
                }
            }
            finally
            {
                try
                {
                    if (File.Exists(temp)) File.Delete(temp);
                }
                catch
                {
                }
            }
        }

        private static int ReadLength(Stream stream)
        {
            var header = new byte[4];
            if (!ReadExactly(stream, header, 4)) return -1;
            return BitConverter.ToInt32(header, 0);
        }

        private static bool ReadExactly(Stream stream, byte[] buffer, int count)
        {
            var offset = 0;
            while (offset < count)
            {
                int read;
                try
                {
                    read = stream.Read(buffer, offset, count - offset);
                }
                catch
                {
                    return false;
                }
                if (read <= 0) return false;
                offset += read;
            }
            return true;
        }

        private static void WriteResponse(Stream stream, string json)
        {
            var payload = Encoding.UTF8.GetBytes(json);
            var header = BitConverter.GetBytes(payload.Length);
            stream.Write(header, 0, 4);
            stream.Write(payload, 0, payload.Length);
            stream.Flush();
        }

        private static string Error(string message)
        {
            return Serialize(new Dictionary<string, object>
            {
                { "ok", false },
                { "message", message }
            });
        }

        private static string Serialize(Dictionary<string, object> map)
        {
            return new JavaScriptSerializer().Serialize(map);
        }

        private static void Log(string message)
        {
            try
            {
                Directory.CreateDirectory(AppPaths.LogsDirectory);
                File.AppendAllText(Path.Combine(AppPaths.LogsDirectory, "native-host.log"),
                    DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " " + message + Environment.NewLine,
                    new UTF8Encoding(false));
            }
            catch
            {
            }
        }
    }
}
