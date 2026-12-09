using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Windows.Globalization;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using YoYo.Core;

namespace YoYo.Ocr
{
    internal sealed class OcrException : Exception
    {
        public OcrException(string message) : base(message)
        {
        }
    }

    /// <summary>Распознавание английского текста встроенным в Windows механизмом OCR.</summary>
    internal sealed class OcrRecognizer
    {
        private const int MinReliableLetters = 3;

        private OcrEngine engine;   // создаётся при первом использовании

        /// <summary>Возвращает абзацы распознанного текста (пустой список — текст не найден).</summary>
        public async Task<List<string>> RecognizeAsync(Bitmap source, CancellationToken ct)
        {
            OcrEngine eng = GetEngine();

            int scale = ImagePreprocessor.ChooseScale(source.Width, source.Height, (int)OcrEngine.MaxImageDimension);
            if (scale < 1)
                throw new OcrException("Выделенная область слишком большая. Выделите область поменьше.");

            // Обычно хватает одного прохода: негатив сразу берём для светлого текста на тёмном фоне.
            bool invertFirst = ImagePreprocessor.IsDarkBackground(source);
            List<string> best = await RecognizeVariantAsync(eng, source, scale, invertFirst, ct);
            int bestScore = CountLetters(best);

            // Результат подозрительно пуст — пробуем противоположный вариант.
            if (bestScore < MinReliableLetters)
            {
                ct.ThrowIfCancellationRequested();
                List<string> alternative = await RecognizeVariantAsync(eng, source, scale, !invertFirst, ct);
                if (CountLetters(alternative) > bestScore) best = alternative;
            }
            return best;
        }

        private OcrEngine GetEngine()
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

            throw new OcrException(
                "В Windows не установлен английский язык для распознавания текста (OCR).\r\n\r\n" +
                "Установите его: Параметры → Время и язык → Язык и регион → Добавить язык → English (United States) " +
                "(в списке компонентов должно быть «Оптическое распознавание символов»).\r\n\r\n" +
                "Или в PowerShell от имени администратора:\r\n" +
                "Add-WindowsCapability -Online -Name \"Language.OCR~~~en-US~~~~0.0.1.0\"");
        }

        private static async Task<List<string>> RecognizeVariantAsync(
            OcrEngine eng, Bitmap source, int scale, bool invert, CancellationToken ct)
        {
            using (Bitmap prepared = ImagePreprocessor.Prepare(source, scale, invert))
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
                        return ParagraphBuilder.Build(ToLines(result));
                    }
                }
            }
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

        private static int CountLetters(List<string> paragraphs)
        {
            return paragraphs.Sum(p => p.Count(char.IsLetter));
        }
    }
}
