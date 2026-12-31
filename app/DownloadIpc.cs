using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Pipes;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace DownloadHelper
{
    internal sealed class DownloadSendResult
    {
        public bool Connected { get; set; }
        public bool Ok { get; set; }
        public string Message { get; set; }
    }

    internal static class DownloadIpc
    {
        private static readonly string CurrentPipeName = BuildPipeName();

        public static string PipeName
        {
            get { return CurrentPipeName; }
        }

        private static string BuildPipeName()
        {
            string identity;
            try
            {
                var user = WindowsIdentity.GetCurrent().User;
                identity = user == null ? Environment.UserDomainName + "\\" + Environment.UserName : user.Value;
            }
            catch
            {
                identity = Environment.UserDomainName + "\\" + Environment.UserName;
            }
            using (var sha = SHA256.Create())
            {
                var hash = sha.ComputeHash(Encoding.UTF8.GetBytes(identity));
                var sb = new StringBuilder();
                for (var i = 0; i < 8; i++) sb.Append(hash[i].ToString("x2"));
                return "DownloadHelper.Download." + sb;
            }
        }

        public static string BuildDownloadRequest(string url)
        {
            return Serialize(new Dictionary<string, object>
            {
                { "action", "download" },
                { "url", url }
            });
        }

        public static bool TryParseDownloadRequest(string json, out string url, out string error)
        {
            url = null;
            error = null;
            if (string.IsNullOrWhiteSpace(json))
            {
                error = "Пустой запрос.";
                return false;
            }
            try
            {
                var root = new JavaScriptSerializer().DeserializeObject(json) as Dictionary<string, object>;
                if (root == null)
                {
                    error = "Некорректный запрос.";
                    return false;
                }
                object action;
                if (!root.TryGetValue("action", out action) || !string.Equals(action as string, "download", StringComparison.Ordinal))
                {
                    error = "Неизвестное действие.";
                    return false;
                }
                object value;
                if (!root.TryGetValue("url", out value) || string.IsNullOrWhiteSpace(value as string))
                {
                    error = "В запросе нет ссылки.";
                    return false;
                }
                url = (value as string).Trim();
                if (url.Length > 4096)
                {
                    error = "Ссылка слишком длинная.";
                    url = null;
                    return false;
                }
                return true;
            }
            catch
            {
                error = "Некорректный запрос.";
                return false;
            }
        }

        public static string BuildResponse(bool ok, string message)
        {
            var map = new Dictionary<string, object> { { "ok", ok } };
            if (!ok && !string.IsNullOrWhiteSpace(message)) map["message"] = message;
            return Serialize(map);
        }

        public static bool TryParseResponse(string json, out bool ok, out string message)
        {
            ok = false;
            message = null;
            if (string.IsNullOrWhiteSpace(json)) return false;
            try
            {
                var root = new JavaScriptSerializer().DeserializeObject(json) as Dictionary<string, object>;
                if (root == null) return false;
                object okValue;
                if (!root.TryGetValue("ok", out okValue) || !(okValue is bool)) return false;
                ok = (bool)okValue;
                object messageValue;
                if (root.TryGetValue("message", out messageValue)) message = messageValue as string;
                return true;
            }
            catch
            {
                return false;
            }
        }

        public static DownloadSendResult TrySend(string url, int connectTimeoutMs, int responseTimeoutMs)
        {
            return TrySendToPipe(PipeName, url, connectTimeoutMs, responseTimeoutMs);
        }

        public static DownloadSendResult TrySendToPipe(string pipeName, string url, int connectTimeoutMs, int responseTimeoutMs)
        {
            var result = new DownloadSendResult();
            try
            {
                using (var client = new NamedPipeClientStream(".", pipeName, PipeDirection.InOut, PipeOptions.None))
                {
                    try
                    {
                        client.Connect(connectTimeoutMs);
                    }
                    catch (TimeoutException)
                    {
                        result.Message = "Приложение не отвечает.";
                        return result;
                    }
                    catch (IOException)
                    {
                        result.Message = "Приложение не запущено.";
                        return result;
                    }
                    result.Connected = true;
                    using (var writer = new StreamWriter(client, new UTF8Encoding(false), 4096, true))
                    using (var reader = new StreamReader(client, Encoding.UTF8, false, 4096, true))
                    {
                        writer.AutoFlush = true;
                        writer.WriteLine(BuildDownloadRequest(url));
                        var readTask = Task.Run(() => reader.ReadLine());
                        if (!readTask.Wait(responseTimeoutMs))
                        {
                            result.Message = "Приложение не ответило вовремя.";
                            return result;
                        }
                        bool ok;
                        string message;
                        if (!TryParseResponse(readTask.Result, out ok, out message))
                        {
                            result.Message = "Приложение вернуло некорректный ответ.";
                            return result;
                        }
                        result.Ok = ok;
                        result.Message = message;
                        return result;
                    }
                }
            }
            catch (IOException)
            {
                result.Connected = false;
                result.Message = "Приложение не запущено.";
                return result;
            }
            catch (Exception ex)
            {
                result.Connected = false;
                result.Message = ex.Message;
                return result;
            }
        }

        private static string Serialize(Dictionary<string, object> map)
        {
            return new JavaScriptSerializer().Serialize(map);
        }
    }

    internal sealed class DownloadPipeServer : IDisposable
    {
        private readonly Action<string, Action<bool, string>> _handler;
        private readonly object _sync = new object();
        private NamedPipeServerStream _current;
        private volatile bool _disposed;
        private Thread _thread;

        public DownloadPipeServer(Action<string, Action<bool, string>> handler)
        {
            _handler = handler;
        }

        public void Start()
        {
            if (_thread != null) return;
            _thread = new Thread(ListenLoop);
            _thread.IsBackground = true;
            _thread.Name = "DownloadHelper download pipe";
            _thread.Start();
        }

        private void ListenLoop()
        {
            while (!_disposed)
            {
                NamedPipeServerStream pipe = null;
                try
                {
                    pipe = new NamedPipeServerStream(DownloadIpc.PipeName, PipeDirection.InOut, 8,
                        PipeTransmissionMode.Byte, PipeOptions.None);
                    lock (_sync)
                    {
                        if (_disposed)
                        {
                            pipe.Dispose();
                            break;
                        }
                        _current = pipe;
                    }
                    pipe.WaitForConnection();
                    string request;
                    using (var reader = new StreamReader(pipe, Encoding.UTF8, false, 4096, true))
                    {
                        request = reader.ReadLine();
                    }
                    string response;
                    string url;
                    string error;
                    if (!DownloadIpc.TryParseDownloadRequest(request, out url, out error))
                    {
                        response = DownloadIpc.BuildResponse(false, error);
                    }
                    else
                    {
                        var completed = new ManualResetEventSlim(false);
                        var ok = false;
                        string message = null;
                        try
                        {
                            _handler(url, delegate(bool success, string failure)
                            {
                                ok = success;
                                message = failure;
                                completed.Set();
                            });
                        }
                        catch (Exception ex)
                        {
                            message = ex.Message;
                            completed.Set();
                        }
                        if (!completed.Wait(15000))
                        {
                            response = DownloadIpc.BuildResponse(false, "Приложение не ответило вовремя.");
                        }
                        else
                        {
                            response = DownloadIpc.BuildResponse(ok, message);
                        }
                    }
                    using (var writer = new StreamWriter(pipe, new UTF8Encoding(false), 4096, true))
                    {
                        writer.AutoFlush = true;
                        writer.WriteLine(response);
                        try { pipe.WaitForPipeDrain(); } catch { }
                    }
                }
                catch
                {
                    if (!_disposed) Thread.Sleep(200);
                }
                finally
                {
                    lock (_sync)
                    {
                        if (ReferenceEquals(_current, pipe)) _current = null;
                    }
                    try { if (pipe != null) pipe.Dispose(); } catch { }
                }
            }
        }

        public void Dispose()
        {
            _disposed = true;
            lock (_sync)
            {
                try { if (_current != null) _current.Dispose(); } catch { }
                _current = null;
            }
        }
    }
}
