using System;

namespace YoYo.Core
{
    /// <summary>
    /// Неизменные идентификаторы движков распознавания и сервисов перевода.
    /// Именно они хранятся в settings.json, поэтому менять их нельзя: пользовательские настройки перестанут читаться.
    /// </summary>
    internal static class ServiceIds
    {
        public const string OcrWindows = "windows";
        public const string OcrTesseract = "tesseract";

        public const string TranslateAuto = "auto";
        public const string TranslateGoogle = "google";
        public const string TranslateYandex = "yandex";
        public const string TranslateMyMemory = "mymemory";

        public static readonly string[] AllOcr = { OcrWindows, OcrTesseract };
        public static readonly string[] AllTranslators = { TranslateAuto, TranslateGoogle, TranslateYandex, TranslateMyMemory };

        public static bool IsKnownOcr(string id)
        {
            return Array.IndexOf(AllOcr, id) >= 0;
        }

        public static bool IsKnownTranslator(string id)
        {
            return Array.IndexOf(AllTranslators, id) >= 0;
        }
    }
}
