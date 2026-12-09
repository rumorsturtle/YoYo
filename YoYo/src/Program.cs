using System;
using System.Threading;
using System.Windows.Forms;
using YoYo.Core;
using YoYo.Shell;

namespace YoYo
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            // Режим DPI нужно задать до создания любых окон.
            Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            bool isFirstInstance;
            using (var singleInstance = new Mutex(true, "Local\\YoYo.ScreenTranslator", out isFirstInstance))
            {
                if (!isFirstInstance)
                {
                    MessageBox.Show("YoYo уже запущена. Значок программы находится в области уведомлений.",
                        "YoYo", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
                Application.ThreadException += (s, e) => Logger.Error(e.Exception);
                AppDomain.CurrentDomain.UnhandledException += (s, e) => Logger.Error(e.ExceptionObject as Exception);

                using (var host = new TrayHost())
                {
                    Application.Run(host);
                }
            }
        }
    }
}
