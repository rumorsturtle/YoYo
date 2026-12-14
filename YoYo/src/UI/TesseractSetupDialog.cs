using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using YoYo.Core;
using YoYo.Ocr.Tesseract;

namespace YoYo.UI
{
    /// <summary>
    /// Окно, которое открывается, когда пользователь выбрал Tesseract, а программа его не нашла:
    /// говорит, что и откуда скачать, и просит указать папку с tesseract.exe.
    /// </summary>
    internal sealed class TesseractSetupDialog : Form
    {
        private const string TesseractUrl = "https://github.com/UB-Mannheim/tesseract/wiki";
        private const string DataUrl = "https://github.com/tesseract-ocr/tessdata_best/raw/main/eng.traineddata";

        private readonly TextBox pathBox;
        private readonly Label statusLabel;

        /// <summary>Папка с tesseract.exe; имеет смысл, если окно закрыто с результатом OK.</summary>
        public string SelectedFolder { get; private set; }

        public TesseractSetupDialog(string initialFolder)
        {
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            Text = "Tesseract — YoYo";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterScreen;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            TopMost = true;
            ClientSize = new Size(540, 395);

            var info = new Label();
            info.SetBounds(15, 12, 510, 50);
            info.Text = "Tesseract — бесплатная программа распознавания текста. В YoYo она не входит, её нужно установить отдельно. " +
                        "Работает без интернета.";

            var step1 = new LinkLabel();
            step1.SetBounds(15, 68, 510, 20);
            step1.Text = "1. Скачать Tesseract для Windows (установщик от UB Mannheim)";
            step1.LinkClicked += (s, e) => OpenLink(TesseractUrl);

            var step1Hint = new Label();
            step1Hint.SetBounds(32, 90, 493, 34);
            step1Hint.Text = "Либо одной командой в PowerShell:  winget install UB-Mannheim.TesseractOCR";

            var step2 = new LinkLabel();
            step2.SetBounds(15, 128, 510, 20);
            step2.Text = "2. Скачать данные: файл eng.traineddata (вариант best, около 15 МБ)";
            step2.LinkClicked += (s, e) => OpenLink(DataUrl);

            var step2Hint = new Label();
            step2Hint.SetBounds(32, 150, 493, 50);
            step2Hint.Text = "Положите скачанный файл в папку:\r\n" + AppPaths.TessdataDir;

            var openFolder = new Button();
            openFolder.SetBounds(32, 204, 200, 28);
            openFolder.Text = "Открыть эту папку";
            openFolder.Click += (s, e) => OpenDataFolder();

            var pathLabel = new Label();
            pathLabel.SetBounds(15, 245, 510, 20);
            pathLabel.Text = "3. Папка, где лежит tesseract.exe (обычно C:\\Program Files\\Tesseract-OCR):";

            pathBox = new TextBox();
            pathBox.SetBounds(15, 268, 410, 24);
            pathBox.Text = initialFolder ?? "";

            var browse = new Button();
            browse.SetBounds(435, 266, 90, 28);
            browse.Text = "Обзор…";
            browse.Click += (s, e) => Browse();

            statusLabel = new Label();
            statusLabel.SetBounds(15, 302, 510, 50);

            var ok = new Button();
            ok.SetBounds(250, 358, 170, 30);
            ok.Text = "Проверить и сохранить";
            ok.Click += (s, e) => Confirm();

            var cancel = new Button();
            cancel.SetBounds(430, 358, 95, 30);
            cancel.Text = "Отмена";
            cancel.DialogResult = DialogResult.Cancel;

            AcceptButton = ok;
            CancelButton = cancel;

            Controls.Add(info);
            Controls.Add(step1);
            Controls.Add(step1Hint);
            Controls.Add(step2);
            Controls.Add(step2Hint);
            Controls.Add(openFolder);
            Controls.Add(pathLabel);
            Controls.Add(pathBox);
            Controls.Add(browse);
            Controls.Add(statusLabel);
            Controls.Add(ok);
            Controls.Add(cancel);
        }

        private void OpenLink(string url)
        {
            if (!ExternalLinks.TryOpen(url))
                ShowStatus("Не удалось открыть браузер. Адрес: " + url, true);
        }

        private void OpenDataFolder()
        {
            try
            {
                Directory.CreateDirectory(AppPaths.TessdataDir);
            }
            catch (Exception ex)
            {
                Logger.Error(ex);
                ShowStatus("Не удалось создать папку " + AppPaths.TessdataDir + ": " + ex.Message, true);
                return;
            }

            if (!ExternalLinks.TryOpen(AppPaths.TessdataDir))
                ShowStatus("Не удалось открыть папку. Откройте её вручную: " + AppPaths.TessdataDir, true);
        }

        private void Browse()
        {
            using (var dialog = new FolderBrowserDialog())
            {
                dialog.Description = "Выберите папку, где лежит tesseract.exe";
                dialog.UseDescriptionForTitle = true;
                if (Directory.Exists(pathBox.Text)) dialog.SelectedPath = pathBox.Text;

                if (dialog.ShowDialog(this) == DialogResult.OK) pathBox.Text = dialog.SelectedPath;
            }
        }

        private void Confirm()
        {
            string folder = (pathBox.Text ?? "").Trim().Trim('"');

            // Если указан сам файл tesseract.exe, берём его папку.
            if (File.Exists(folder) && string.Equals(Path.GetFileName(folder), TesseractLocator.ExeName, StringComparison.OrdinalIgnoreCase))
                folder = Path.GetDirectoryName(folder);

            TesseractInstall install = TesseractLocator.Inspect(folder);
            if (install.ExePath == null)
            {
                ShowStatus("В этой папке нет " + TesseractLocator.ExeName + ". Проверьте путь или установите Tesseract (шаг 1).", true);
                return;
            }
            if (install.DataDir == null)
            {
                ShowStatus(TesseractLocator.ExeName + " найден, но нет файла " + TesseractLocator.DataFileName + ". " +
                           "Скачайте его (шаг 2) и положите в папку " + AppPaths.TessdataDir + ", затем нажмите кнопку ещё раз.", true);
                return;
            }

            pathBox.Text = folder;
            SelectedFolder = folder;
            DialogResult = DialogResult.OK;
        }

        private void ShowStatus(string text, bool problem)
        {
            statusLabel.ForeColor = problem ? Color.Firebrick : Color.DarkGreen;
            statusLabel.Text = text;
        }
    }
}
