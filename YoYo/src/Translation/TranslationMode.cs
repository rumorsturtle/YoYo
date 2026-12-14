using YoYo.Core;
using YoYo.Translation.Providers;

namespace YoYo.Translation
{
    /// <summary>
    /// Вариант выбора в меню «Перевод»: один сервис или «Авто» (несколько по очереди).
    /// Чтобы добавить сервис, нужно написать ITranslationProvider и добавить пункт в All.
    /// </summary>
    internal sealed class TranslationMode
    {
        // Экземпляры общие для всех режимов: так у каждого сервиса одно состояние (например, пауза после сбоя).
        private static readonly ITranslationProvider GoogleMain = new GoogleGtxProvider();
        private static readonly ITranslationProvider GoogleReserve = new GoogleLegacyProvider();
        private static readonly ITranslationProvider Yandex = new YandexProvider();
        private static readonly ITranslationProvider MyMemory = new MyMemoryProvider();

        /// <summary>Режимы в порядке показа в меню. «Авто» перебирает сервисы от лучшего качества к худшему.</summary>
        public static readonly TranslationMode[] All =
        {
            new TranslationMode(ServiceIds.TranslateAuto, "Авто (Google → Яндекс → MyMemory)",
                GoogleMain, GoogleReserve, Yandex, MyMemory),
            new TranslationMode(ServiceIds.TranslateGoogle, "Google", GoogleMain, GoogleReserve),
            new TranslationMode(ServiceIds.TranslateYandex, "Яндекс (неофициальный адрес)", Yandex),
            new TranslationMode(ServiceIds.TranslateMyMemory, "MyMemory (слабее качество)", MyMemory)
        };

        internal TranslationMode(string id, string name, params ITranslationProvider[] providers)
        {
            Id = id;
            Name = name;
            Providers = providers;
        }

        public string Id { get; private set; }

        /// <summary>Название для меню.</summary>
        public string Name { get; private set; }

        /// <summary>Сервисы, которые пробуются по очереди. У одиночного режима сервис один (у Google ещё и запасной адрес).</summary>
        public ITranslationProvider[] Providers { get; private set; }

        public bool IsAuto
        {
            get { return Id == ServiceIds.TranslateAuto; }
        }

        /// <summary>Режим по идентификатору; для неизвестного — «Авто».</summary>
        public static TranslationMode Find(string id)
        {
            foreach (TranslationMode mode in All)
            {
                if (mode.Id == id) return mode;
            }
            return All[0];
        }
    }
}
