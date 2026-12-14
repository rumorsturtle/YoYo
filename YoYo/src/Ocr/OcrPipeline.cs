using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace YoYo.Ocr
{
    /// <summary>
    /// Общий для всех движков порядок работы: подготовить картинку → распознать → склеить абзацы.
    /// Всё выполняется в фоновом потоке: пока окно перевода открыто, в системе работает перехват мыши
    /// (OutsideClickHook), и если поток интерфейса занят, мышь по всей Windows начинает тормозить.
    /// </summary>
    internal sealed class OcrPipeline
    {
        private const int MinReliableLetters = 3;

        // Одновременно распознаётся только одна картинка: новое выделение ждёт, пока прежнее прервётся.
        private readonly SemaphoreSlim gate = new SemaphoreSlim(1, 1);

        /// <summary>Возвращает абзацы распознанного текста (пустой список — текст не найден). Картинку не освобождает.</summary>
        public Task<List<string>> RecognizeAsync(IOcrEngine engine, Bitmap source, CancellationToken ct)
        {
            return Task.Run(() => RunAsync(engine, source, ct), ct);
        }

        private async Task<List<string>> RunAsync(IOcrEngine engine, Bitmap source, CancellationToken ct)
        {
            await gate.WaitAsync(ct);
            try
            {
                int scale = ImagePreprocessor.ChooseScale(source.Width, source.Height, engine.MaxImageDimension);
                if (scale < 1)
                    throw new OcrException("Выделенная область слишком большая. Выделите область поменьше.");

                // Обычно хватает одного прохода: негатив сразу берём для светлого текста на тёмном фоне.
                bool invertFirst = ImagePreprocessor.IsDarkBackground(source);
                List<string> best = await RecognizeVariantAsync(engine, source, scale, invertFirst, ct);
                int bestScore = CountLetters(best);

                // Результат подозрительно пуст — пробуем противоположный вариант.
                if (bestScore < MinReliableLetters)
                {
                    List<string> alternative = await RecognizeVariantAsync(engine, source, scale, !invertFirst, ct);
                    if (CountLetters(alternative) > bestScore) best = alternative;
                }
                return best;
            }
            finally
            {
                gate.Release();
            }
        }

        private static async Task<List<string>> RecognizeVariantAsync(
            IOcrEngine engine, Bitmap source, int scale, bool invert, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            using (Bitmap prepared = ImagePreprocessor.Prepare(source, scale, invert))
            {
                List<TextLine> lines = await engine.RecognizeAsync(prepared, ct);
                return ParagraphBuilder.Build(lines);
            }
        }

        private static int CountLetters(List<string> paragraphs)
        {
            return paragraphs.Sum(p => p.Count(char.IsLetter));
        }
    }
}
