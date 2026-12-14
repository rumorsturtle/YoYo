namespace YoYo.Ocr.Tesseract
{
    /// <summary>Что найдено на компьютере: программа tesseract.exe и папка с данными eng.traineddata.</summary>
    internal sealed class TesseractInstall
    {
        public TesseractInstall(string exePath, string dataDir)
        {
            ExePath = exePath;
            DataDir = dataDir;
        }

        /// <summary>Полный путь к tesseract.exe или null, если не найден.</summary>
        public string ExePath { get; private set; }

        /// <summary>Папка, где лежит eng.traineddata, или null, если файла нет.</summary>
        public string DataDir { get; private set; }

        public bool IsReady
        {
            get { return ExePath != null && DataDir != null; }
        }
    }
}
