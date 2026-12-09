using System;
using System.Threading;
using System.Threading.Tasks;

namespace YoYo.Translation.Providers
{
    /// <summary>Запасной адрес Google — на случай, если основной временно отказывает.</summary>
    internal sealed class GoogleLegacyProvider : ITranslationProvider
    {
        private const string BaseUrl = "https://clients5.google.com/translate_a/t?client=dict-chrome-ex&sl=" +
                                       TranslationDefaults.Source + "&tl=" + TranslationDefaults.Target;

        public string Name
        {
            get { return "Google (запасной)"; }
        }

        public async Task<string> TranslateAsync(string text, CancellationToken ct)
        {
            string json = await HttpGateway.GetStringAsync(BaseUrl + "&q=" + Uri.EscapeDataString(text), ct);
            return GoogleJson.ExtractText(json);
        }
    }
}
