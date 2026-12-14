using System;
using System.Threading;
using System.Threading.Tasks;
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
                TaskScheduler.UnobservedTaskException += (s, e) =>
                {
                    Logger.Error(e.Exception);
                    e.SetObserved();
                };

                try
                {
                    using (var host = new TrayHost())
                    {
                        Application.Run(host);
                    }
                }
                catch (Exception ex)
                {
                    // Сбой при запуске не должен оставаться тишиной: без значка в трее пользователь не поймёт, что случилось.
                    Logger.Error(ex);
                    MessageBox.Show("YoYo не смогла запуститься.\r\n\r\n" + ex.Message +
                                    "\r\n\r\nПодробности записаны в файл:\r\n" + AppPaths.ErrorLog,
                        "YoYo", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }
    }
}
