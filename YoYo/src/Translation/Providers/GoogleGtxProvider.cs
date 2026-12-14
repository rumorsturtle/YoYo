using System;
using System.Threading;
using System.Threading.Tasks;

namespace YoYo.Translation.Providers
{
    /// <summary>Google Translate через неофициальный открытый адрес (ключ не нужен).</summary>
    internal sealed class GoogleGtxProvider : ITranslationProvider
    {
        public const string DefaultUrl = "https://translate.googleapis.com/translate_a/single?client=gtx&sl=" +
                                         TranslationDefaults.Source + "&tl=" + TranslationDefaults.Target +
                                         "&dt=t&dj=1&ie=UTF-8&oe=UTF-8";

        private readonly string baseUrl;

        public GoogleGtxProvider(string baseUrl = DefaultUrl)
        {
            this.baseUrl = baseUrl;
        }

        public string Name
        {
            get { return "Google"; }
        }

        public async Task<string> TranslateAsync(string text, CancellationToken ct)
        {
            string encoded = Uri.EscapeDataString(text);

            // Короткий текст — обычным запросом, длинный — через POST, чтобы не упереться в лимит длины ссылки.
            string json = encoded.Length <= 1500
                ? await HttpGateway.GetStringAsync(baseUrl + "&q=" + encoded, ct)
                : await HttpGateway.PostFormAsync(baseUrl, "q", text, ct);

            return GoogleJson.ExtractText(json);
        }
    }
}
