using System;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using YoYo.Hotkeys;
using YoYo.Interop;

namespace YoYo.Core
{
    /// <summary>Настройки пользователя. Хранятся в %APPDATA%\YoYo\settings.json.</summary>
    internal sealed class AppSettings
    {
        public static readonly int[] FontSizes = { 8, 9, 10, 11, 12, 14, 16, 18, 20, 22, 24 };

        private const uint AllowedModifiers = Win32.MOD_ALT | Win32.MOD_CONTROL | Win32.MOD_SHIFT;
        private static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions { WriteIndented = true };

        public HotkeySpec Hotkey { get; set; } = HotkeySpec.Presets[0];
        public int FontSize { get; set; } = 12;
        public int SchemeIndex { get; set; }
        public bool ShowOriginal { get; set; }

        /// <summary>Движок распознавания текста (см. ServiceIds.AllOcr).</summary>
        public string OcrEngineId { get; set; } = ServiceIds.OcrWindows;

        /// <summary>Сервис перевода или «Авто» (см. ServiceIds.AllTranslators).</summary>
        public string TranslatorId { get; set; } = ServiceIds.TranslateAuto;

        /// <summary>Папка с tesseract.exe, если пользователь указал её сам.</summary>
        public string TesseractDir { get; set; } = "";

        [JsonIgnore]
        public ColorScheme Scheme
        {
            get { return ColorScheme.All[SchemeIndex]; }
        }

        public static AppSettings Load()
        {
            AppSettings settings = null;
            try
            {
                if (File.Exists(AppPaths.SettingsFile))
                {
                    string json = File.ReadAllText(AppPaths.SettingsFile, Encoding.UTF8);
                    settings = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions);
                }
            }
            catch (Exception ex)
            {
                Logger.Error(ex);   // повреждённый файл не должен мешать запуску
            }

            if (settings == null) settings = new AppSettings();
            settings.Sanitize();
            return settings;
        }

        /// <summary>Сохраняет через временный файл: если питание или программа оборвутся посреди записи, прежний файл останется целым.</summary>
        public void Save()
        {
            try
            {
                Directory.CreateDirectory(AppPaths.DataDir);
                string temp = AppPaths.SettingsFile + ".tmp";
                File.WriteAllText(temp, JsonSerializer.Serialize(this, JsonOptions), new UTF8Encoding(false));

                if (File.Exists(AppPaths.SettingsFile))
                    File.Replace(temp, AppPaths.SettingsFile, null);
                else
                    File.Move(temp, AppPaths.SettingsFile);
            }
            catch (Exception ex)
            {
                Logger.Error(ex);
            }
        }

        /// <summary>Приводит значения к допустимым, если файл правили вручную.</summary>
        private void Sanitize()
        {
            if (Hotkey == null || !Hotkey.IsValid || Hotkey.Vk > 254)
            {
                Hotkey = HotkeySpec.Presets[0];
            }
            else if ((Hotkey.Modifiers & ~AllowedModifiers) != 0)
            {
                Hotkey = new HotkeySpec(Hotkey.Modifiers & AllowedModifiers, Hotkey.Vk);
            }

            if (Array.IndexOf(FontSizes, FontSize) < 0) FontSize = 12;
            if (SchemeIndex < 0 || SchemeIndex >= ColorScheme.All.Length) SchemeIndex = 0;
            if (!ServiceIds.IsKnownOcr(OcrEngineId)) OcrEngineId = ServiceIds.OcrWindows;
            if (!ServiceIds.IsKnownTranslator(TranslatorId)) TranslatorId = ServiceIds.TranslateAuto;
            if (TesseractDir == null) TesseractDir = "";
        }
    }
}
