using System;
using System.IO;
using System.Net;
using System.Net.Cache;
using System.Security.Cryptography;
using System.Threading;

namespace DownloadHelper
{
    internal static class UpdateInstaller
    {
        public const int TransferTimeoutMilliseconds = 30000;

        public static string GetUpdatesDirectory()
        {
            return Path.Combine(AppPaths.DataDirectory, "updates");
        }

        public static string GetInstallerPath(UpdateInfo update)
        {
            if (update == null) throw new ArgumentNullException("update");
            return Path.Combine(GetUpdatesDirectory(), update.InstallerName);
        }

        public static string DownloadInstaller(UpdateInfo update, string directory, Action<long, long> progress,
            CancellationToken cancellationToken)
        {
            if (update == null) throw new ArgumentNullException("update");
            if (string.IsNullOrWhiteSpace(directory)) throw new ArgumentNullException("directory");
            if (string.IsNullOrWhiteSpace(update.InstallerName) ||
                !string.Equals(update.InstallerName, Path.GetFileName(update.InstallerName), StringComparison.Ordinal) ||
                !update.InstallerName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidDataException("Некорректное имя установщика обновления.");
            }
            Uri uri;
            if (!Uri.TryCreate(update.InstallerUrl, UriKind.Absolute, out uri) ||
                !UpdateChecker.IsAllowedDownloadUri(uri))
            {
                throw new InvalidDataException("Ссылка на обновление не разрешена.");
            }
            if (update.Size <= 0 || string.IsNullOrWhiteSpace(update.Sha256))
            {
                throw new InvalidDataException("В манифесте обновления не указаны размер или контрольная сумма.");
            }

            Directory.CreateDirectory(directory);
            var destination = Path.Combine(directory, update.InstallerName);
            var part = destination + ".part";
            try
            {
                if (File.Exists(part)) File.Delete(part);
                ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
                var request = (HttpWebRequest)WebRequest.Create(uri);
                request.Method = "GET";
                request.Timeout = TransferTimeoutMilliseconds;
                request.ReadWriteTimeout = TransferTimeoutMilliseconds;
                request.AllowAutoRedirect = false;
                request.Accept = "application/octet-stream";
                request.Referer = UpdateChecker.SiteUrl;
                request.UserAgent = "DownloadHelper/" + AppInfo.Version;
                request.CachePolicy = new RequestCachePolicy(RequestCacheLevel.NoCacheNoStore);
                using (cancellationToken.Register(delegate
                {
                    try
                    {
                        request.Abort();
                    }
                    catch
                    {
                    }
                }))
                {
                    try
                    {
                        using (var response = (HttpWebResponse)request.GetResponse())
                        {
                            if (response.StatusCode != HttpStatusCode.OK)
                            {
                                throw new InvalidDataException("Сервер вернул код " + (int)response.StatusCode +
                                                               " при загрузке обновления.");
                            }
                            if (response.ContentLength >= 0 && response.ContentLength != update.Size)
                            {
                                throw new InvalidDataException("Размер файла на сервере не совпадает с манифестом.");
                            }
                            using (var stream = response.GetResponseStream())
                            {
                                if (stream == null)
                                {
                                    throw new InvalidDataException("Сервер не прислал файл обновления.");
                                }
                                using (var file = new FileStream(part, FileMode.Create, FileAccess.Write, FileShare.None))
                                using (var sha = SHA256.Create())
                                {
                                    var buffer = new byte[81920];
                                    long total = 0;
                                    if (progress != null) progress(0, update.Size);
                                    while (true)
                                    {
                                        cancellationToken.ThrowIfCancellationRequested();
                                        var read = stream.Read(buffer, 0, buffer.Length);
                                        if (read <= 0) break;
                                        total += read;
                                        if (total > update.Size)
                                        {
                                            throw new InvalidDataException("Скачиваемый файл больше, чем указано в манифесте.");
                                        }
                                        file.Write(buffer, 0, read);
                                        sha.TransformBlock(buffer, 0, read, buffer, 0);
                                        if (progress != null) progress(total, update.Size);
                                    }
                                    sha.TransformFinalBlock(new byte[0], 0, 0);
                                    if (total != update.Size)
                                    {
                                        throw new InvalidDataException("Размер скачанного файла не совпадает с манифестом.");
                                    }
                                    var actualHash = ToHex(sha.Hash);
                                    if (!string.Equals(actualHash, update.Sha256, StringComparison.OrdinalIgnoreCase))
                                    {
                                        throw new InvalidDataException("Контрольная сумма скачанного файла не совпадает с манифестом.");
                                    }
                                    file.Flush(true);
                                }
                            }
                        }
                    }
                    catch (WebException)
                    {
                        if (cancellationToken.IsCancellationRequested)
                        {
                            throw new OperationCanceledException(cancellationToken);
                        }
                        throw;
                    }
                }
                cancellationToken.ThrowIfCancellationRequested();
                if (File.Exists(destination)) File.Delete(destination);
                File.Move(part, destination);
                return destination;
            }
            catch (IOException)
            {
                try { if (File.Exists(part)) File.Delete(part); } catch { }
                throw;
            }
            catch (WebException)
            {
                try { if (File.Exists(part)) File.Delete(part); } catch { }
                throw;
            }
            catch (InvalidDataException)
            {
                try { if (File.Exists(part)) File.Delete(part); } catch { }
                throw;
            }
            catch (OperationCanceledException)
            {
                try { if (File.Exists(part)) File.Delete(part); } catch { }
                throw;
            }
        }

        public static bool VerifyDownloadedFile(string path, long expectedSize, string expectedSha256)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(path) || !File.Exists(path) || expectedSize <= 0 ||
                    string.IsNullOrWhiteSpace(expectedSha256))
                {
                    return false;
                }
                var info = new FileInfo(path);
                if (info.Length != expectedSize) return false;
                using (var sha = SHA256.Create())
                using (var stream = File.OpenRead(path))
                {
                    return string.Equals(ToHex(sha.ComputeHash(stream)), expectedSha256.Trim(),
                        StringComparison.OrdinalIgnoreCase);
                }
            }
            catch
            {
                return false;
            }
        }

        private static string ToHex(byte[] bytes)
        {
            if (bytes == null) return string.Empty;
            var chars = new char[bytes.Length * 2];
            const string digits = "0123456789abcdef";
            for (var i = 0; i < bytes.Length; i++)
            {
                chars[i * 2] = digits[bytes[i] >> 4];
                chars[i * 2 + 1] = digits[bytes[i] & 15];
            }
            return new string(chars);
        }
    }
}
