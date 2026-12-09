using System;
using System.IO;

namespace YoYo.Core
{
    /// <summary>Журнал ошибок. Файл не растёт бесконечно: после 256 КБ старая часть переносится в .old.</summary>
    internal static class Logger
    {
        private const long MaxBytes = 256 * 1024;
        private static readonly object Gate = new object();

        public static void Error(Exception ex)
        {
            try
            {
                lock (Gate)
                {
                    Directory.CreateDirectory(AppPaths.DataDir);

                    var info = new FileInfo(AppPaths.ErrorLog);
                    if (info.Exists && info.Length > MaxBytes)
                        File.Move(AppPaths.ErrorLog, AppPaths.ErrorLog + ".old", true);

                    File.AppendAllText(AppPaths.ErrorLog,
                        DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "\r\n" +
                        (ex == null ? "(нет данных об ошибке)" : ex.ToString()) + "\r\n\r\n");
                }
            }
            catch
            {
                // Журнал не должен ронять программу.
            }
        }
    }
}
