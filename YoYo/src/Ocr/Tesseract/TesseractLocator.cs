using System;
using System.IO;
using YoYo.Core;

namespace YoYo.Ocr.Tesseract
{
    /// <summary>Поиск Tesseract на компьютере. Сам Tesseract в YoYo не входит: пользователь ставит его отдельно.</summary>
    internal static class TesseractLocator
    {
        public const string DataFileName = "eng.traineddata";

        public static readonly string ExeName = OperatingSystem.IsWindows() ? "tesseract.exe" : "tesseract";

        /// <summary>Папка tesseract рядом с YoYo.exe: можно положить туда программу целиком, и она будет «своей».</summary>
        public static string OwnFolder
        {
            get { return Path.Combine(AppContext.BaseDirectory, "tesseract"); }
        }

        /// <summary>
        /// Ищет Tesseract: сначала в папке из настроек, затем рядом с YoYo, в стандартных папках установки и в PATH.
        /// Данные ищутся в таком порядке: %APPDATA%\YoYo\tessdata (туда кладётся вариант best), затем папки самого Tesseract.
        /// </summary>
        public static TesseractInstall Find(string configuredFolder)
        {
            string exe = FindExe(configuredFolder);
            string data = exe == null ? null : FindDataDir(Path.GetDirectoryName(exe));
            return new TesseractInstall(exe, data);
        }

        /// <summary>Проверяет только указанную папку (для окна настройки), без поиска в других местах.</summary>
        public static TesseractInstall Inspect(string folder)
        {
            string exe = ExeInFolder(folder);
            string data = exe == null ? null : FindDataDir(folder);
            return new TesseractInstall(exe, data);
        }

        private static string FindExe(string configuredFolder)
        {
            string found = ExeInFolder(configuredFolder);
            if (found != null) return found;

            found = ExeInFolder(OwnFolder);
            if (found != null) return found;

            string[] standard =
            {
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Tesseract-OCR"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Tesseract-OCR"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "Tesseract-OCR")
            };
            foreach (string folder in standard)
            {
                found = ExeInFolder(folder);
                if (found != null) return found;
            }

            string path = Environment.GetEnvironmentVariable("PATH");
            if (!string.IsNullOrEmpty(path))
            {
                foreach (string part in path.Split(Path.PathSeparator))
                {
                    found = ExeInFolder(part);
                    if (found != null) return found;
                }
            }
            return null;
        }

        private static string ExeInFolder(string folder)
        {
            if (string.IsNullOrWhiteSpace(folder)) return null;
            try
            {
                string candidate = Path.Combine(folder.Trim().Trim('"'), ExeName);
                return File.Exists(candidate) ? candidate : null;
            }
            catch (Exception)
            {
                return null;   // в пути недопустимые символы — для поиска это просто «не найдено»
            }
        }

        private static string FindDataDir(string exeFolder)
        {
            string[] candidates =
            {
                AppPaths.TessdataDir,
                Path.Combine(exeFolder, "tessdata_best"),
                Path.Combine(exeFolder, "tessdata"),
                exeFolder
            };

            foreach (string folder in candidates)
            {
                try
                {
                    if (File.Exists(Path.Combine(folder, DataFileName))) return folder;
                }
                catch (Exception)
                {
                    // недопустимый путь — пробуем следующий
                }
            }
            return null;
        }
    }
}
