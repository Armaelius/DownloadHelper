using System;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace DownloadHelper
{
    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            if (args != null && args.Length > 0 &&
                string.Equals(args[0], "--register-native-host", StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    NativeHostRegistration.Ensure();
                    return 0;
                }
                catch
                {
                    return 1;
                }
            }
            if (NativeHost.IsHostInvocation(args))
            {
                return NativeHost.Run(args);
            }
            if (!SingleInstance.TryAcquire())
            {
                SingleInstance.ActivateExisting();
                return 0;
            }
            try
            {
                try
                {
                    string extensionError;
                    ExtensionSetup.EnsureExtensionFiles(out extensionError);
                }
                catch
                {
                }
                try
                {
                    NativeHostRegistration.Ensure();
                }
                catch
                {
                }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
                Application.ThreadException += (sender, args) => ReportFatal(args.Exception);
                AppDomain.CurrentDomain.UnhandledException += (sender, args) => ReportFatal(args.ExceptionObject as Exception);

                try
                {
                    Application.Run(new MainForm());
                }
                catch (Exception ex)
                {
                    ReportFatal(ex);
                }
                return 0;
            }
            finally
            {
                SingleInstance.Release();
            }
        }

        private static void ReportFatal(Exception ex)
        {
            if (ex == null) return;
            try
            {
                AppPaths.EnsureDataDirectories();
                var path = Path.Combine(AppPaths.LogsDirectory,
                    "crash-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".log");
                File.WriteAllText(path, ex.ToString(), Encoding.UTF8);
            }
            catch
            {
            }

            try
            {
                MessageBox.Show(
                    "Непредвиденная ошибка: " + ex.Message +
                    "\n\nПодробности записаны в журнал приложения.",
                    "Download Helper", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            catch
            {
            }
        }
    }
}
