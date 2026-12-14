using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using YoYo.Core;
using YoYo.Ocr.Tesseract;

namespace YoYo.Ocr
{
    /// <summary>
    /// Распознавание через отдельно установленный Tesseract (работает без интернета, обычно точнее на мелком и пёстром тексте).
    /// YoYo лишь запускает tesseract.exe: библиотеки Tesseract в программу не встроены.
    /// </summary>
    internal sealed class TesseractOcrEngine : IOcrEngine
    {
        private readonly Func<string> getConfiguredFolder;

        public TesseractOcrEngine(Func<string> getConfiguredFolder)
        {
            this.getConfiguredFolder = getConfiguredFolder;
        }

        public string Id
        {
            get { return ServiceIds.OcrTesseract; }
        }

        public string Name
        {
            get { return "Tesseract (ставится отдельно)"; }
        }

        public int MaxImageDimension
        {
            get { return 10000; }
        }

        public void WarmUp()
        {
            // Запуск Tesseract — отдельный процесс, прогревать нечего.
        }

        public async Task<List<TextLine>> RecognizeAsync(Bitmap prepared, CancellationToken ct)
        {
            TesseractInstall install = TesseractLocator.Find(getConfiguredFolder());
            if (install.ExePath == null)
                throw new OcrException("Tesseract не найден.\r\n\r\nУстановите его и укажите папку: значок YoYo в трее → " +
                    "«Распознавание» → Tesseract (программа подскажет, что скачать).\r\n" +
                    "Или выберите встроенный движок: «Распознавание» → Windows OCR.");
            if (install.DataDir == null)
                throw new OcrException("Не найден файл " + TesseractLocator.DataFileName + " (данные Tesseract).\r\n\r\n" +
                    "Положите его в папку:\r\n" + AppPaths.TessdataDir + "\r\n\r\n" +
                    "Скачать (вариант best): https://github.com/tesseract-ocr/tessdata_best — файл " + TesseractLocator.DataFileName + ".\r\n" +
                    "Подробнее: значок YoYo в трее → «Распознавание» → Tesseract.");

            string imagePath = Path.Combine(Path.GetTempPath(), "YoYo_" + Guid.NewGuid().ToString("N") + ".png");
            try
            {
                prepared.Save(imagePath, ImageFormat.Png);
                ct.ThrowIfCancellationRequested();

                string tsv = await TesseractRunner.RunAsync(install, imagePath, ct);
                return TsvParser.Parse(tsv);
            }
            finally
            {
                TryDelete(imagePath);
            }
        }

        private static void TryDelete(string path)
        {
            try
            {
                File.Delete(path);
            }
            catch (Exception ex)
            {
                Logger.Warn("Не удалось удалить временный файл " + path + ": " + ex.Message);
            }
        }
    }
}
