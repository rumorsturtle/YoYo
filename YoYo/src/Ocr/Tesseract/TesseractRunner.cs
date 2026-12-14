using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace YoYo.Ocr.Tesseract
{
    /// <summary>Запускает tesseract.exe для одной картинки и возвращает его ответ в формате TSV.</summary>
    internal static class TesseractRunner
    {
        public const int DefaultTimeoutSeconds = 40;

        public static async Task<string> RunAsync(TesseractInstall install, string imagePath, CancellationToken ct,
            int timeoutSeconds = DefaultTimeoutSeconds)
        {
            var psi = new ProcessStartInfo
            {
                FileName = install.ExePath,
                WorkingDirectory = Path.GetDirectoryName(install.ExePath),
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8
            };

            // Аргументы передаются списком — кавычки и пробелы в путях система расставляет сама.
            psi.ArgumentList.Add(imagePath);
            psi.ArgumentList.Add("stdout");               // ответ — в стандартный вывод, а не в файл
            psi.ArgumentList.Add("-l");
            psi.ArgumentList.Add("eng");
            psi.ArgumentList.Add("--tessdata-dir");
            psi.ArgumentList.Add(install.DataDir);
            psi.ArgumentList.Add("--oem");
            psi.ArgumentList.Add("1");                    // нейросетевой движок (данные best содержат только его)
            psi.ArgumentList.Add("--psm");
            psi.ArgumentList.Add("6");                    // один сплошной блок текста — для выделенной области самое надёжное
            psi.ArgumentList.Add("-c");
            psi.ArgumentList.Add("tessedit_create_tsv=1");   // слова с координатами; не требует папки configs
            psi.Environment["OMP_THREAD_LIMIT"] = "1";    // на небольшой картинке один поток быстрее нескольких

            Process process;
            try
            {
                process = Process.Start(psi);
            }
            catch (Exception ex) when (ex is Win32Exception || ex is InvalidOperationException)
            {
                throw new OcrException("Не удалось запустить Tesseract:\r\n" + install.ExePath + "\r\n\r\n" + ex.Message +
                    "\r\n\r\nВозможно, файл повреждён или заблокирован антивирусом. Переустановите Tesseract " +
                    "или выберите другой движок: значок YoYo в трее → «Распознавание».");
            }
            if (process == null)
                throw new OcrException("Не удалось запустить Tesseract: " + install.ExePath);

            using (process)
            using (CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(ct))
            {
                timeout.CancelAfter(TimeSpan.FromSeconds(timeoutSeconds));

                // Оба потока читаются одновременно, иначе заполненный буфер зависит программу навсегда.
                Task<string> outputTask = process.StandardOutput.ReadToEndAsync();
                Task<string> errorTask = process.StandardError.ReadToEndAsync();

                try
                {
                    await process.WaitForExitAsync(timeout.Token);
                }
                catch (OperationCanceledException)
                {
                    TryKill(process);
                    if (ct.IsCancellationRequested) throw;
                    throw new OcrException("Tesseract не ответил за " + timeoutSeconds + " секунд и был остановлен. " +
                        "Попробуйте выделить область поменьше или выберите другой движок: значок YoYo в трее → «Распознавание».");
                }

                string output = await outputTask;
                string errors = await errorTask;

                if (process.ExitCode != 0)
                    throw new OcrException("Tesseract завершился с ошибкой (код " + process.ExitCode + ").\r\n\r\n" +
                        Shorten(errors, 600));

                return output;
            }
        }

        private static void TryKill(Process process)
        {
            try
            {
                if (!process.HasExited) process.Kill(true);
            }
            catch (Exception)
            {
                // процесс уже завершился — ничего не нужно
            }
        }

        private static string Shorten(string text, int max)
        {
            text = (text ?? "").Trim();
            return text.Length <= max ? text : text.Substring(0, max) + "…";
        }
    }
}
