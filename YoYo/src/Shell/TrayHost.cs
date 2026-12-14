using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using YoYo.Core;
using YoYo.Hotkeys;
using YoYo.Ocr;
using YoYo.Ocr.Tesseract;
using YoYo.Translation;
using YoYo.UI;

namespace YoYo.Shell
{
    /// <summary>
    /// «Оболочка» программы: значок в трее, меню, горячая клавиша, пауза и выход.
    /// Саму работу (снимок, распознавание, перевод) выполняет TranslateWorkflow.
    /// </summary>
    internal sealed class TrayHost : ApplicationContext
    {
        private readonly AppSettings settings;
        private readonly HotkeyListener hotkeys;
        private readonly TranslateWorkflow workflow;
        private readonly Icon icon;
        private readonly NotifyIcon tray;
        private readonly ContextMenuStrip menu;
        private readonly List<ToolStripMenuItem> hotkeyItems = new List<ToolStripMenuItem>();
        private ToolStripMenuItem pauseItem;
        private Font supportFont;   // жирный шрифт пункта «Поддержать автора»; освобождается при выходе

        private static readonly string DefaultTrayText = AppInfo.Name + " " + AppInfo.Version + " — переводчик с экрана";

        private bool paused;
        private bool cleanedUp;

        public TrayHost()
        {
            settings = AppSettings.Load();
            workflow = new TranslateWorkflow(settings, text => Notify(text, ToolTipIcon.Warning));

            hotkeys = new HotkeyListener();
            hotkeys.Pressed += OnHotkeyPressed;

            icon = TrayIcons.Create();
            menu = BuildMenu();
            tray = new NotifyIcon();
            tray.Icon = icon;
            tray.Text = DefaultTrayText;
            tray.ContextMenuStrip = menu;
            tray.MouseDoubleClick += (s, e) => { if (e.Button == MouseButtons.Left) TogglePause(); };
            tray.Visible = true;

            RegisterCurrentHotkey(false);
            Notify("Нажмите " + settings.Hotkey + ", чтобы выделить и перевести текст", ToolTipIcon.Info);
        }

        // ---------- Горячая клавиша ----------

        private void OnHotkeyPressed()
        {
            if (!paused) workflow.Trigger();
        }

        /// <summary>Занимает текущую клавишу из настроек. На паузе ничего не делает.</summary>
        private bool RegisterCurrentHotkey(bool quiet)
        {
            if (paused) return true;
            if (hotkeys.Register(settings.Hotkey))
            {
                SetTrayText(DefaultTrayText);
                return true;
            }

            // Всплывающую подсказку Windows может скрыть, поэтому причину пишем и в подпись значка.
            SetTrayText(AppInfo.Name + ": клавиша занята, выберите другую");
            if (!quiet)
                Notify("Не удалось занять клавишу " + settings.Hotkey + ": возможно, её уже использует другая программа. " +
                       "Выберите другую в меню значка («Кнопка»).", ToolTipIcon.Warning);
            return false;
        }

        /// <summary>Пробует назначить клавишу; при неудаче возвращает прежнюю.</summary>
        private bool TryApplyHotkey(HotkeySpec spec)
        {
            HotkeySpec previous = settings.Hotkey;
            settings.Hotkey = spec;

            if (RegisterCurrentHotkey(true))
            {
                settings.Save();
                return true;
            }

            settings.Hotkey = previous;
            RegisterCurrentHotkey(true);
            return false;
        }

        private void OnPresetHotkeyClicked(HotkeySpec spec)
        {
            if (!TryApplyHotkey(spec))
                Notify("Клавиша " + spec + " занята другой программой. Оставлена прежняя.", ToolTipIcon.Warning);
            UpdateHotkeyMenu();
        }

        private void OnCustomHotkeyClicked()
        {
            hotkeys.Unregister();   // пока окно ждёт нажатие, текущая клавиша не должна срабатывать

            HotkeySpec chosen = null;
            try
            {
                using (var dialog = new HotkeyCaptureDialog())
                {
                    if (dialog.ShowDialog() == DialogResult.OK) chosen = dialog.Result;
                }
            }
            catch (Exception ex)
            {
                Logger.Error(ex);
            }

            if (chosen == null)
            {
                RegisterCurrentHotkey(false);
            }
            else if (!TryApplyHotkey(chosen))
            {
                Notify("Сочетание " + chosen + " занято другой программой или системой. Оставлено прежнее.", ToolTipIcon.Warning);
            }
            UpdateHotkeyMenu();
        }

        // ---------- Меню ----------

        private ContextMenuStrip BuildMenu()
        {
            var result = new ContextMenuStrip();
            result.Items.Add(BuildHotkeyMenu());
            result.Items.Add(BuildOcrMenu());
            result.Items.Add(BuildTranslatorMenu());
            result.Items.Add(BuildFontMenu());
            result.Items.Add(BuildSchemeMenu());

            var showOriginal = new ToolStripMenuItem("Показывать оригинал");
            showOriginal.Checked = settings.ShowOriginal;
            showOriginal.CheckOnClick = true;
            showOriginal.CheckedChanged += (s, e) =>
            {
                settings.ShowOriginal = showOriginal.Checked;
                settings.Save();
            };
            result.Items.Add(showOriginal);

            result.Items.Add(new ToolStripSeparator());

            var supportItem = new ToolStripMenuItem("Поддержать автора");
            supportFont = new Font(supportItem.Font, FontStyle.Bold);
            supportItem.Font = supportFont;
            supportItem.Click += (s, e) => OpenSupportPage();
            result.Items.Add(supportItem);

            result.Items.Add(new ToolStripSeparator());

            pauseItem = new ToolStripMenuItem("Пауза");
            pauseItem.Click += (s, e) => TogglePause();
            result.Items.Add(pauseItem);

            var exitItem = new ToolStripMenuItem("Выход");
            exitItem.Click += (s, e) => ExitApplication();
            result.Items.Add(exitItem);

            return result;
        }

        private ToolStripMenuItem BuildHotkeyMenu()
        {
            var root = new ToolStripMenuItem("Кнопка");

            foreach (HotkeySpec preset in HotkeySpec.Presets)
            {
                HotkeySpec spec = preset;
                var item = new ToolStripMenuItem(spec.ToString());
                item.Click += (s, e) => OnPresetHotkeyClicked(spec);
                hotkeyItems.Add(item);
                root.DropDownItems.Add(item);
            }

            var custom = new ToolStripMenuItem();
            custom.Click += (s, e) => OnCustomHotkeyClicked();
            hotkeyItems.Add(custom);   // последний элемент списка — «своя клавиша»
            root.DropDownItems.Add(custom);

            UpdateHotkeyMenu();
            return root;
        }

        private void UpdateHotkeyMenu()
        {
            bool isPreset = false;
            for (int i = 0; i < HotkeySpec.Presets.Length; i++)
            {
                bool selected = HotkeySpec.Presets[i].Equals(settings.Hotkey);
                hotkeyItems[i].Checked = selected;
                isPreset |= selected;
            }

            ToolStripMenuItem custom = hotkeyItems[hotkeyItems.Count - 1];
            custom.Checked = !isPreset;
            custom.Text = isPreset
                ? "своя клавиша или сочетание…"
                : "своя: " + settings.Hotkey + " (изменить…)";
        }

        private ToolStripMenuItem BuildOcrMenu()
        {
            var engines = workflow.OcrEngines;
            var names = new string[engines.Count];
            int selected = 0;
            for (int i = 0; i < names.Length; i++)
            {
                names[i] = engines[i].Name;
                if (engines[i].Id == settings.OcrEngineId) selected = i;
            }

            return BuildRadioMenu("Распознавание", names,
                () => selected,
                index =>
                {
                    IOcrEngine engine = workflow.OcrEngines[index];

                    // Tesseract ставится отдельно: если его нет, спрашиваем путь. Отказ оставляет прежний движок.
                    if (engine.Id == ServiceIds.OcrTesseract && !EnsureTesseractReady()) return false;

                    selected = index;
                    settings.OcrEngineId = engine.Id;
                    return true;
                });
        }

        private ToolStripMenuItem BuildTranslatorMenu()
        {
            var names = new string[TranslationMode.All.Length];
            int selected = 0;
            for (int i = 0; i < names.Length; i++)
            {
                names[i] = TranslationMode.All[i].Name;
                if (TranslationMode.All[i].Id == settings.TranslatorId) selected = i;
            }

            return BuildRadioMenu("Перевод", names,
                () => selected,
                index =>
                {
                    selected = index;
                    settings.TranslatorId = TranslationMode.All[index].Id;
                    return true;
                });
        }

        /// <summary>
        /// Проверяет, что Tesseract найден и его данные на месте. Если нет — открывает окно с пояснением,
        /// что скачать, и просит указать папку. Возвращает false, если пользователь отказался.
        /// </summary>
        private bool EnsureTesseractReady()
        {
            TesseractInstall found = TesseractLocator.Find(settings.TesseractDir);
            if (found.IsReady) return true;

            hotkeys.Unregister();   // пока открыто окно, горячая клавиша не должна запускать выделение
            try
            {
                string initial = found.ExePath != null ? Path.GetDirectoryName(found.ExePath) : settings.TesseractDir;
                using (var dialog = new TesseractSetupDialog(initial))
                {
                    if (dialog.ShowDialog() != DialogResult.OK) return false;

                    settings.TesseractDir = dialog.SelectedFolder;
                    settings.Save();
                    return true;
                }
            }
            catch (Exception ex)
            {
                Logger.Error(ex);
                Notify("Не удалось открыть окно настройки Tesseract: " + ex.Message, ToolTipIcon.Warning);
                return false;
            }
            finally
            {
                RegisterCurrentHotkey(true);
            }
        }

        private ToolStripMenuItem BuildFontMenu()
        {
            var names = new string[AppSettings.FontSizes.Length];
            for (int i = 0; i < names.Length; i++)
            {
                int size = AppSettings.FontSizes[i];
                names[i] = size + (size == 22 || size == 24 ? " пункта" : " пунктов");
            }

            return BuildRadioMenu("Шрифт", names,
                () => Array.IndexOf(AppSettings.FontSizes, settings.FontSize),
                index =>
                {
                    settings.FontSize = AppSettings.FontSizes[index];
                    return true;
                });
        }

        private ToolStripMenuItem BuildSchemeMenu()
        {
            var names = new string[ColorScheme.All.Length];
            for (int i = 0; i < names.Length; i++) names[i] = ColorScheme.All[i].Name;

            return BuildRadioMenu("Цвет", names,
                () => settings.SchemeIndex,
                index =>
                {
                    settings.SchemeIndex = index;
                    return true;
                });
        }

        /// <summary>Подменю с одним выбранным пунктом; после выбора настройки сохраняются. Если onSelect вернул false, выбор отменяется.</summary>
        private ToolStripMenuItem BuildRadioMenu(string title, string[] names, Func<int> getSelected, Func<int, bool> onSelect)
        {
            var root = new ToolStripMenuItem(title);
            var items = new List<ToolStripMenuItem>();
            int current = getSelected();

            for (int i = 0; i < names.Length; i++)
            {
                int index = i;
                var item = new ToolStripMenuItem(names[i]);
                item.Checked = index == current;
                item.Click += (s, e) =>
                {
                    if (!onSelect(index)) return;

                    settings.Save();
                    for (int k = 0; k < items.Count; k++) items[k].Checked = k == index;
                };
                items.Add(item);
                root.DropDownItems.Add(item);
            }
            return root;
        }

        // ---------- Пауза, выход, уведомления ----------

        /// <summary>Подпись значка в трее (Windows принимает не больше 63 символов).</summary>
        private void SetTrayText(string text)
        {
            if (cleanedUp || tray == null) return;
            tray.Text = text.Length > 63 ? text.Substring(0, 63) : text;
        }

        private void TogglePause()
        {
            paused = !paused;
            pauseItem.Checked = paused;

            if (paused)
            {
                hotkeys.Unregister();
                workflow.Abort();
                Notify("Пауза. Двойной клик по значку — продолжить.", ToolTipIcon.Info);
            }
            else
            {
                RegisterCurrentHotkey(false);
                Notify("Работает. Нажмите " + settings.Hotkey + ".", ToolTipIcon.Info);
            }
        }

        private void OpenSupportPage()
        {
            if (!ExternalLinks.TryOpen(AppInfo.SupportUrl))
                Notify("Не удалось открыть браузер. Ссылка: " + AppInfo.SupportUrl, ToolTipIcon.Warning);
        }

        private void ExitApplication()
        {
            CleanUp();
            ExitThread();
        }

        private void Notify(string text, ToolTipIcon kind)
        {
            if (cleanedUp) return;
            try
            {
                tray.ShowBalloonTip(4000, "YoYo", text, kind);
            }
            catch (Exception ex)
            {
                Logger.Error(ex);
            }
        }

        /// <summary>Освобождает всё, чем владеет программа. Безопасно вызывать повторно.</summary>
        private void CleanUp()
        {
            if (cleanedUp) return;
            cleanedUp = true;

            workflow.Dispose();
            hotkeys.Dispose();
            tray.Visible = false;
            tray.Dispose();
            menu.Dispose();
            if (supportFont != null) supportFont.Dispose();
            icon.Dispose();
            settings.Save();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) CleanUp();
            base.Dispose(disposing);
        }
    }
}
