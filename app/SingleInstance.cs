using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using System.Threading;

namespace DownloadHelper
{
    internal static class SingleInstance
    {
        private static Mutex _mutex;

        private static string BuildMutexName()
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
                return "Local\\DownloadHelper.SingleInstance." + sb;
            }
        }

        public static bool TryAcquire()
        {
            try
            {
                bool createdNew;
                _mutex = new Mutex(true, BuildMutexName(), out createdNew);
                if (!createdNew)
                {
                    _mutex.Dispose();
                    _mutex = null;
                    return false;
                }
                return true;
            }
            catch (UnauthorizedAccessException)
            {
                _mutex = null;
                return true;
            }
            catch (AbandonedMutexException)
            {
                return true;
            }
        }

        public static void Release()
        {
            var mutex = _mutex;
            _mutex = null;
            if (mutex == null) return;
            try { mutex.ReleaseMutex(); } catch { }
            try { mutex.Dispose(); } catch { }
        }

        public static void ActivateExisting()
        {
            try
            {
                var current = Process.GetCurrentProcess();
                foreach (var process in Process.GetProcessesByName(current.ProcessName))
                {
                    try
                    {
                        if (process.Id == current.Id) continue;
                        if (process.SessionId != current.SessionId) continue;
                        IntPtr handle = process.MainWindowHandle;
                        if (handle == IntPtr.Zero) continue;
                        NativeMethods.ShowWindow(handle, NativeMethods.SwRestore);
                        NativeMethods.SetForegroundWindow(handle);
                        return;
                    }
                    catch
                    {
                    }
                    finally
                    {
                        process.Dispose();
                    }
                }
            }
            catch
            {
            }
        }

        private static class NativeMethods
        {
            public const int SwRestore = 9;

            [DllImport("user32.dll")]
            public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

            [DllImport("user32.dll")]
            public static extern bool SetForegroundWindow(IntPtr hWnd);
        }
    }
}
