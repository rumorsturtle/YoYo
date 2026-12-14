using System;
using System.IO;

namespace YoYo.Core
{
    /// <summary>Все пути, которые использует программа, в одном месте.</summary>
    internal static class AppPaths
    {
        public static readonly string DataDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "YoYo");

        public static readonly string SettingsFile = Path.Combine(DataDir, "settings.json");
        public static readonly string ErrorLog = Path.Combine(DataDir, "error.log");

        /// <summary>
        /// Сюда пользователь кладёт файл eng.traineddata (данные Tesseract, вариант best).
        /// Папка лежит в профиле пользователя, поэтому права администратора не нужны.
        /// </summary>
        public static readonly string TessdataDir = Path.Combine(DataDir, "tessdata");
    }
}
