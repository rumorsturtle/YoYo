using System;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using YoYo.Hotkeys;

namespace YoYo.Core
{
    /// <summary>Настройки пользователя. Хранятся в %APPDATA%\YoYo\settings.json.</summary>
    internal sealed class AppSettings
    {
        public static readonly int[] FontSizes = { 8, 9, 10, 11, 12, 14, 16, 18, 20, 22, 24 };

        private static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions { WriteIndented = true };

        public HotkeySpec Hotkey { get; set; } = HotkeySpec.Presets[0];
        public int FontSize { get; set; } = 12;
        public int SchemeIndex { get; set; }
        public bool ShowOriginal { get; set; }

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

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(AppPaths.DataDir);
                File.WriteAllText(AppPaths.SettingsFile, JsonSerializer.Serialize(this, JsonOptions), new UTF8Encoding(false));
            }
            catch (Exception ex)
            {
                Logger.Error(ex);
            }
        }

        /// <summary>Приводит значения к допустимым, если файл правили вручную.</summary>
        private void Sanitize()
        {
            if (Hotkey == null || !Hotkey.IsValid) Hotkey = HotkeySpec.Presets[0];
            if (Array.IndexOf(FontSizes, FontSize) < 0) FontSize = 12;
            if (SchemeIndex < 0 || SchemeIndex >= ColorScheme.All.Length) SchemeIndex = 0;
        }
    }
}
