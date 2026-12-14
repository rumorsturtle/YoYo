using System;
using System.Threading;
using System.Threading.Tasks;

namespace YoYo.Translation.Providers
{
    /// <summary>Запасной адрес Google — на случай, если основной временно отказывает.</summary>
    internal sealed class GoogleLegacyProvider : ITranslationProvider
    {
        public const string DefaultUrl = "https://clients5.google.com/translate_a/t?client=dict-chrome-ex&sl=" +
                                         TranslationDefaults.Source + "&tl=" + TranslationDefaults.Target;

        private readonly string baseUrl;

        public GoogleLegacyProvider(string baseUrl = DefaultUrl)
        {
            this.baseUrl = baseUrl;
        }

        public string Name
        {
            get { return "Google (запасной адрес)"; }
        }

        public async Task<string> TranslateAsync(string text, CancellationToken ct)
        {
            string json = await HttpGateway.GetStringAsync(baseUrl + "&q=" + Uri.EscapeDataString(text), ct);
            return GoogleJson.ExtractText(json);
        }
    }
}
