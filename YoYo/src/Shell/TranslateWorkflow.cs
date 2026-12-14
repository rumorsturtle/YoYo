using System;
using System.Collections.Generic;
using System.Drawing;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using YoYo.Capture;
using YoYo.Core;
using YoYo.Ocr;
using YoYo.Translation;
using YoYo.UI;

namespace YoYo.Shell
{
    /// <summary>
    /// Весь сценарий работы: снимок экрана → выделение области → распознавание → перевод → окно с результатом.
    /// Не знает ни про значок в трее, ни про горячие клавиши — их обслуживает TrayHost.
    /// Какой движок распознавания и какой сервис перевода использовать, берётся из настроек при каждом запуске.
    /// </summary>
    internal sealed class TranslateWorkflow : IDisposable
    {
        private readonly AppSettings settings;
        private readonly Action<string> showWarning;
        private readonly OcrEngineRegistry ocrEngines;
        private readonly OcrPipeline ocr = new OcrPipeline();
        private readonly TranslationService translator = new TranslationService();

        private SelectionOverlay overlay;
        private Bitmap shot;                 // снимок экрана; живёт только пока открыто окно выделения
        private Rectangle shotBounds;
        private Rectangle? lastRegion;       // последняя выбранная область (координаты экрана)
        private ResultWindow resultWindow;
        private CancellationTokenSource jobCancellation;

        public TranslateWorkflow(AppSettings settings, Action<string> showWarning)
        {
            this.settings = settings;
            this.showWarning = showWarning;
            ocrEngines = new OcrEngineRegistry(() => settings.TesseractDir);
        }

        /// <summary>Доступные движки распознавания (для меню).</summary>
        public IReadOnlyList<IOcrEngine> OcrEngines
        {
            get { return ocrEngines.All; }
        }

        /// <summary>Реакция на горячую клавишу: начать выделение или (если оно уже идёт) повторить последнюю область.</summary>
        public void Trigger()
        {
            if (overlay != null && !overlay.IsDisposed)
            {
                if (lastRegion.HasValue)
                {
                    Rectangle r = lastRegion.Value;
                    overlay.AcceptRegion(new Rectangle(r.X - shotBounds.X, r.Y - shotBounds.Y, r.Width, r.Height));
                }
                return;
            }
            BeginSelection();
        }

        /// <summary>Закрывает все окна и отменяет текущую работу (пауза, выход).</summary>
        public void Abort()
        {
            CancelJob();
            if (overlay != null && !overlay.IsDisposed) overlay.Close();
            CloseResult();
            ReleaseShot();
        }

        public void Dispose()
        {
            Abort();
        }

        // ---------- Выделение области ----------

        private void BeginSelection()
        {
            CancelJob();
            CloseResult();
            ReleaseShot();

            Bitmap grabbed = null;
            Rectangle bounds = Rectangle.Empty;
            try
            {
                grabbed = ScreenGrabber.CaptureVirtualScreen(out bounds);
            }
            catch (Exception ex)
            {
                Logger.Error(ex);
                ShowNotice("Не удалось сделать снимок экрана.\r\n\r\n" + ex.Message +
                           "\r\n\r\nСнимок невозможен, например, на экране блокировки или поверх окна с повышенными правами. " +
                           "Закройте такое окно и попробуйте ещё раз.");
                return;
            }

            shot = grabbed;
            shotBounds = bounds;

            // Пока пользователь обводит текст, движок распознавания успевает подготовиться.
            try
            {
                ocrEngines.Get(settings.OcrEngineId).WarmUp();
            }
            catch (Exception ex)
            {
                Logger.Error(ex);
            }

            var form = new SelectionOverlay(grabbed, bounds);
            overlay = form;
            form.Finished += region => OnSelectionFinished(form, region);
            form.Show();
        }

        private void OnSelectionFinished(SelectionOverlay form, Rectangle? region)
        {
            if (ReferenceEquals(overlay, form)) overlay = null;

            Bitmap crop = null;
            Rectangle screenArea = Rectangle.Empty;

            if (region.HasValue && shot != null)
            {
                Rectangle r = Rectangle.Intersect(region.Value, new Rectangle(0, 0, shot.Width, shot.Height));
                if (r.Width >= 4 && r.Height >= 4)
                {
                    try
                    {
                        crop = ScreenGrabber.Crop(shot, r);
                        screenArea = new Rectangle(r.X + shotBounds.X, r.Y + shotBounds.Y, r.Width, r.Height);
                        lastRegion = screenArea;
                    }
                    catch (Exception ex)
                    {
                        Logger.Error(ex);
                    }
                }
            }

            ReleaseShot();   // большой снимок экрана больше не нужен

            if (crop != null)
            {
                var ignored = RunJobAsync(crop, screenArea);   // все ошибки внутри перехвачены
            }
        }

        // ---------- Распознавание и перевод ----------

        private async Task RunJobAsync(Bitmap crop, Rectangle screenArea)
        {
            ResultWindow window = null;
            try
            {
                CloseResult();
                CancelJob();

                var cancellation = new CancellationTokenSource();   // без таймеров и дескрипторов — Dispose не требуется
                jobCancellation = cancellation;
                CancellationToken token = cancellation.Token;

                // Выбор пользователя запоминается на время этого перевода: смена в меню подействует на следующий.
                IOcrEngine engine = ocrEngines.Get(settings.OcrEngineId);
                TranslationMode mode = TranslationMode.Find(settings.TranslatorId);

                window = new ResultWindow(settings);
                resultWindow = window;
                ResultWindow created = window;
                window.FormClosed += (s, e) =>
                {
                    if (ReferenceEquals(resultWindow, created))
                    {
                        resultWindow = null;
                        cancellation.Cancel();   // окно закрыли — работу над ним можно прекращать
                    }
                };

                window.PlaceNear(screenArea);
                window.SetText("Распознаю текст…");
                window.Show();   // окно открывается всегда, что бы дальше ни случилось

                List<string> paragraphs = await ocr.RecognizeAsync(engine, crop, token);
                token.ThrowIfCancellationRequested();

                if (paragraphs.Count == 0)
                {
                    SetText(window, "Текст не распознан.\r\n\r\nВыделите область точнее, оставив небольшие поля вокруг текста. " +
                                    "Хуже всего распознаётся текст на пёстром фоне, курсив и рукописные шрифты.\r\n\r\n" +
                                    "Если не получается, попробуйте другой движок: значок YoYo в трее → «Распознавание».");
                    return;
                }

                SetText(window, "Перевожу…\r\n\r\n" + string.Join("\r\n\r\n", paragraphs));

                TranslationResult result = await translator.TranslateAsync(paragraphs, mode, token);
                token.ThrowIfCancellationRequested();

                SetText(window, ComposeText(paragraphs, result, mode));
            }
            catch (OperationCanceledException)
            {
                // Пользователь закрыл окно или начал новое выделение — это не ошибка.
            }
            catch (OcrException ex)
            {
                ReportFailure(window, ex.Message);
            }
            catch (Exception ex)
            {
                Logger.Error(ex);
                ReportFailure(window, "Ошибка: " + ex.Message + "\r\n\r\n(подробности в файле " + AppPaths.ErrorLog + ")");
            }
            finally
            {
                crop.Dispose();
            }
        }

        private string ComposeText(List<string> paragraphs, TranslationResult result, TranslationMode mode)
        {
            var text = new StringBuilder();

            if (result.AnySuccess)
            {
                text.Append(result.Text);
            }
            else
            {
                text.Append(mode.IsAuto
                    ? "Не удалось перевести: ни один сервис не ответил. Ниже — распознанный текст.\r\n\r\n"
                    : "Не удалось перевести: сервис «" + mode.Name + "» не ответил. Ниже — распознанный текст.\r\n\r\n");
                text.Append(string.Join("\r\n\r\n", paragraphs));
            }

            if (result.FailedChunks > 0 || !result.AnySuccess)
            {
                text.Append("\r\n\r\nВнимание, часть текста не переведена. Причины: ");
                text.Append(string.Join("; ", result.Errors));
                text.Append(". Проверьте интернет, файрвол/антивирус и попробуйте ещё раз");
                text.Append(mode.IsAuto
                    ? "."
                    : " либо выберите другой сервис: значок YoYo в трее → «Перевод».");
            }
            else if (settings.ShowOriginal)
            {
                text.Append("\r\n\r\n────────\r\n");
                text.Append(string.Join("\r\n\r\n", paragraphs));
            }
            return text.ToString();
        }

        // ---------- Вспомогательное ----------

        /// <summary>
        /// Показывает причину сбоя в окне перевода; если окно не успело создаться — открывает окно-сообщение.
        /// Если пользователь окно уже закрыл, молчим: открывать новое поверх его следующих действий нельзя.
        /// </summary>
        private void ReportFailure(ResultWindow window, string message)
        {
            if (window == null)
                ShowNotice(message);
            else if (!window.IsDisposed)
                window.SetText(message);
        }

        /// <summary>Окно с сообщением рядом с курсором. Надёжнее всплывающей подсказки в трее: её Windows может скрыть.</summary>
        private void ShowNotice(string text)
        {
            try
            {
                CloseResult();

                var window = new ResultWindow(settings);
                resultWindow = window;
                window.FormClosed += (s, e) =>
                {
                    if (ReferenceEquals(resultWindow, window)) resultWindow = null;
                };

                Point cursor = Cursor.Position;
                window.PlaceNear(new Rectangle(cursor.X, cursor.Y, 1, 1));
                window.SetText(text);
                window.Show();
            }
            catch (Exception ex)
            {
                Logger.Error(ex);
                showWarning(text);
            }
        }

        private static void SetText(ResultWindow window, string text)
        {
            if (window != null && !window.IsDisposed) window.SetText(text);
        }

        private void CancelJob()
        {
            CancellationTokenSource current = jobCancellation;
            jobCancellation = null;
            if (current != null) current.Cancel();
        }

        private void CloseResult()
        {
            ResultWindow current = resultWindow;
            resultWindow = null;
            if (current != null && !current.IsDisposed) current.Close();
        }

        private void ReleaseShot()
        {
            if (shot == null) return;
            shot.Dispose();
            shot = null;
        }
    }
}
