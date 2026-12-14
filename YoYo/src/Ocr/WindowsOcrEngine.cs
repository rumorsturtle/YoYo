using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Windows.Globalization;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using YoYo.Core;

namespace YoYo.Ocr
{
    /// <summary>Распознавание английского текста встроенным в Windows механизмом OCR (работает без интернета).</summary>
    internal sealed class WindowsOcrEngine : IOcrEngine
    {
        private readonly object engineGate = new object();
        private OcrEngine engine;   // создаётся при первом использовании

        public string Id
        {
            get { return ServiceIds.OcrWindows; }
        }

        public string Name
        {
            get { return "Windows OCR (встроенный)"; }
        }

        public int MaxImageDimension
        {
            get { return (int)OcrEngine.MaxImageDimension; }
        }

        public void WarmUp()
        {
            if (engine != null) return;
            Task.Run(() =>
            {
                try
                {
                    GetEngine();
                }
                catch (Exception)
                {
                    // Причину покажет настоящее распознавание: здесь сообщать некому.
                }
            });
        }

        public async Task<List<TextLine>> RecognizeAsync(Bitmap prepared, CancellationToken ct)
        {
            OcrEngine eng = GetEngine();

            using (var memory = new MemoryStream())
            {
                prepared.Save(memory, ImageFormat.Png);
                memory.Position = 0;
                ct.ThrowIfCancellationRequested();

                using (var stream = memory.AsRandomAccessStream())
                {
                    BitmapDecoder decoder = await BitmapDecoder.CreateAsync(stream).AsTask(ct);
                    using (SoftwareBitmap bitmap = await decoder
                        .GetSoftwareBitmapAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied).AsTask(ct))
                    {
                        OcrResult result = await eng.RecognizeAsync(bitmap).AsTask(ct);
                        return ToLines(result);
                    }
                }
            }
        }

        private OcrEngine GetEngine()
        {
            lock (engineGate)
            {
                if (engine != null) return engine;

                foreach (string tag in new[] { "en-US", "en-GB", "en" })
                {
                    try
                    {
                        var language = new Language(tag);
                        if (!OcrEngine.IsLanguageSupported(language)) continue;

                        OcrEngine created = OcrEngine.TryCreateFromLanguage(language);
                        if (created != null)
                        {
                            engine = created;
                            return engine;
                        }
                    }
                    catch (Exception ex)
                    {
                        Logger.Error(ex);
                    }
                }
            }

            throw new OcrException(
                "В Windows не установлен английский язык для распознавания текста (OCR).\r\n\r\n" +
                "Установите его: Параметры → Время и язык → Язык и регион → Добавить язык → English (United States) " +
                "(в списке компонентов должно быть «Оптическое распознавание символов»).\r\n\r\n" +
                "Или в PowerShell от имени администратора:\r\n" +
                "Add-WindowsCapability -Online -Name \"Language.OCR~~~en-US~~~~0.0.1.0\"\r\n\r\n" +
                "Либо выберите другой движок: значок YoYo в трее → «Распознавание» → Tesseract.");
        }

        private static List<TextLine> ToLines(OcrResult result)
        {
            var lines = new List<TextLine>();
            foreach (OcrLine line in result.Lines)
            {
                string text = (line.Text ?? "").Trim();
                if (text.Length == 0) continue;

                double left = double.MaxValue, top = double.MaxValue;
                double right = double.MinValue, bottom = double.MinValue;
                bool hasWords = false;

                foreach (OcrWord word in line.Words)
                {
                    var box = word.BoundingRect;
                    hasWords = true;
                    left = Math.Min(left, box.X);
                    top = Math.Min(top, box.Y);
                    right = Math.Max(right, box.X + box.Width);
                    bottom = Math.Max(bottom, box.Y + box.Height);
                }

                if (hasWords) lines.Add(new TextLine(text, left, right, top, bottom));
            }
            return lines;
        }
    }
}
