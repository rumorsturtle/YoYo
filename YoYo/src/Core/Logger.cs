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
            Write("ERROR", ex == null ? "(нет данных об ошибке)" : ex.ToString());
        }

        /// <summary>Короткая запись о сбое, который не остановил работу (например, сервис перевода не ответил).</summary>
        public static void Warn(string message)
        {
            Write("WARN", message ?? "");
        }

        private static void Write(string level, string text)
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
                        DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " " + level + "\r\n" + text + "\r\n\r\n");
                }
            }
            catch
            {
                // Журнал не должен ронять программу.
            }
        }
    }
}
